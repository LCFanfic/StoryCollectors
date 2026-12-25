// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System.Net;

namespace LCFanfic.StoryCollectors.lcficmbs.Console.Tests;

public record SentRequest(Uri Url, string? WhitelistKey, string? Cookie);

/// <summary>A board answering from a table of urls (without fragment).</summary>
public class FakeBoard : HttpMessageHandler
{
  private readonly Dictionary<string, Queue<Func<HttpResponseMessage>>> _responses = new(StringComparer.Ordinal);

  public List<SentRequest> Requests { get; } = new();

  public List<TimeSpan> Delays { get; } = new();

  public BoardClient CreateClient (string key = "test-key", CookieContainer? cookies = null)
  {
    return new BoardClient(this, key, cookies ?? new CookieContainer(), delay =>
    {
      Delays.Add(delay);
      return Task.CompletedTask;
    });
  }

  public void Page (string url, string content) => Add(url, () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(content) });

  public void PageSettingCookie (string url, string content, string setCookie)
  {
    Add(url, () =>
    {
      var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(content) };
      response.Headers.TryAddWithoutValidation("Set-Cookie", setCookie);
      return response;
    });
  }

  public void Timeout (string url) => Add(url, () => throw new TaskCanceledException("timeout", new TimeoutException()));

  public void Fail (string url, Exception exception) => Add(url, () => throw exception);

  public void Status (string url, HttpStatusCode status) => Add(url, () => new HttpResponseMessage(status));

  public void Redirect (string url, string location)
  {
    Add(url, () =>
    {
      var response = new HttpResponseMessage(HttpStatusCode.MovedPermanently);
      response.Headers.TryAddWithoutValidation("Location", location);
      return response;
    });
  }

  protected override Task<HttpResponseMessage> SendAsync (HttpRequestMessage request, CancellationToken cancellationToken)
  {
    var url = request.RequestUri!;
    Requests.Add(new SentRequest(url, GetHeader(request, BoardClient.WhitelistHeader), GetHeader(request, "Cookie")));

    var key = url.GetLeftPart(UriPartial.Query);
    if (!_responses.TryGetValue(key, out var responses))
      return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));

    // the last response for a url repeats
    return Task.FromResult((responses.Count > 1 ? responses.Dequeue() : responses.Peek())());
  }

  private void Add (string url, Func<HttpResponseMessage> response)
  {
    if (!_responses.TryGetValue(url, out var responses))
      _responses.Add(url, responses = new Queue<Func<HttpResponseMessage>>());

    responses.Enqueue(response);
  }

  private static string? GetHeader (HttpRequestMessage request, string name)
  {
    return request.Headers.TryGetValues(name, out var values) ? string.Join(";", values) : null;
  }
}
