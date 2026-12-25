// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System.Net;
using System.Text.RegularExpressions;
using LCFanfic.StoryCollectors.lcficmbs.StoryParser;

namespace LCFanfic.StoryCollectors.lcficmbs.Console;

public class BoardException(string message) : Exception(message);

/// <param name="Url">The url the page was found at, with the fragment of the requested url.</param>
public record BoardPage(Uri Url, string Content);

/// <summary>
/// The only way to the message board. Every request carries the whitelist header, so redirects are followed
/// here and no request leaves for another host.
/// </summary>
public class BoardClient : IPageLoader, IDisposable
{
  public const string WhitelistHeader = "x-whitelist-request";
  public const string HumanCookieName = "humans_21909";
  public const string HumanCookieValue = "1";

  private const int c_maxRedirects = 10;
  private const int c_maxMetaRefreshes = 4;
  private const int c_maxRetries = 3;

  private static readonly TimeSpan s_requestDelay = TimeSpan.FromMilliseconds(500);

  private static readonly Regex s_metaRefreshRegex = new(
      @"<meta\s+http-equiv\s*=\s*[""']refresh[""']\s+content\s*=\s*[""'][^""']*?url=(?<url>[^""']+)[""']",
      RegexOptions.IgnoreCase | RegexOptions.Compiled);

  private readonly HttpClient _httpClient;
  private readonly CookieContainer _cookies;
  private readonly string _whitelistKey;
  private readonly Func<TimeSpan, Task> _delay;
  private bool _hasSentRequest;

  public static BoardClient Create (string whitelistKey, CookieContainer cookies)
  {
    return new BoardClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }, whitelistKey, cookies, Task.Delay);
  }

  /// <param name="handler">Must neither follow redirects nor handle cookies.</param>
  public BoardClient (HttpMessageHandler handler, string whitelistKey, CookieContainer cookies, Func<TimeSpan, Task> delay)
  {
    _httpClient = new HttpClient(handler);
    _whitelistKey = whitelistKey;
    _cookies = cookies;
    _delay = delay;
  }

  /// <summary>Gets a file without looking into its content.</summary>
  public Task<BoardPage> GetAsync (Uri url) => SendAsync(url);

  /// <summary>Gets a page of the board and follows "This Page Has Moved" pages.</summary>
  public async Task<string> GetPageAsync (Uri url)
  {
    var page = await SendAsync(url);
    for (var hop = 0;; hop++)
    {
      var moved = s_metaRefreshRegex.Match(page.Content);
      if (!moved.Success || page.Content.Contains("class=\"post_inner\""))
        return page.Content;

      if (hop == c_maxMetaRefreshes)
        throw new BoardException($"Too many moved pages: {url}");

      page = await SendAsync(Resolve(page.Url, WebUtility.HtmlDecode(moved.Groups["url"].Value)));
    }
  }

  public void Dispose () => _httpClient.Dispose();

  private async Task<BoardPage> SendAsync (Uri url)
  {
    var current = Normalize(url);
    for (var redirect = 0; redirect <= c_maxRedirects; redirect++)
    {
      using var response = await SendWithRetryAsync(current);
      var status = (int)response.StatusCode;
      if (status is 301 or 302 or 303 or 307 or 308 && response.Headers.Location != null)
      {
        current = Resolve(current, response.Headers.Location.OriginalString);
        continue;
      }

      if (!response.IsSuccessStatusCode)
        throw new BoardException($"Status {status} for {current}");

      return new BoardPage(current, await response.Content.ReadAsStringAsync());
    }

    throw new BoardException($"Too many redirects: {url}");
  }

  private async Task<HttpResponseMessage> SendWithRetryAsync (Uri url)
  {
    for (var attempt = 0;; attempt++)
    {
      if (_hasSentRequest)
        await _delay(s_requestDelay);
      _hasSentRequest = true;

      HttpResponseMessage? response = null;
      try
      {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation(WhitelistHeader, _whitelistKey);
        request.Headers.TryAddWithoutValidation("Cookie", GetCookieHeader(url));
        response = await _httpClient.SendAsync(request);
      }
      catch (TaskCanceledException e) when (e.InnerException is TimeoutException)
      {
        if (attempt == c_maxRetries)
          throw new BoardException($"Timeout for {url}");
      }
      catch (HttpRequestException e)
      {
        throw new BoardException($"{e.Message} ({url})");
      }

      if (response != null)
      {
        StoreCookies(url, response);
        var isTransient = response.StatusCode == HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500;
        if (!isTransient || attempt == c_maxRetries)
          return response;

        response.Dispose();
      }

      await _delay(TimeSpan.FromSeconds(1 << attempt));
    }
  }

  /// <summary>
  /// The board refuses a request holding the human cookie twice, and both the board and the login set it too.
  /// </summary>
  private string GetCookieHeader (Uri url)
  {
    return string.Join(
        "; ",
        _cookies.GetCookies(url)
            .Where(cookie => cookie.Name != HumanCookieName)
            .Select(cookie => cookie.ToString())
            .Prepend($"{HumanCookieName}={HumanCookieValue}"));
  }

  private void StoreCookies (Uri url, HttpResponseMessage response)
  {
    if (!response.Headers.TryGetValues("Set-Cookie", out var values))
      return;

    foreach (var value in values)
    {
      try
      {
        _cookies.SetCookies(url, value);
      }
      catch (CookieException)
      {
        // a cookie the container cannot read is not needed to read the board
      }
    }
  }

  private static Uri Resolve (Uri current, string location)
  {
    if (!Uri.TryCreate(current, location, out var target))
      throw new BoardException($"Malformed redirect from {current}");

    if (target.Fragment.Length == 0 && current.Fragment.Length > 0)
      target = new UriBuilder(target) { Fragment = current.Fragment.TrimStart('#') }.Uri;

    return Normalize(target);
  }

  private static Uri Normalize (Uri url)
  {
    return BoardUrl.TryNormalize(url, out var normalized)
        ? normalized
        : throw new BoardException($"Refusing to request another host than {BoardUrl.Host}: {url}");
  }
}
