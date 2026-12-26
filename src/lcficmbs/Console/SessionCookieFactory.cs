// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System.Net;
using LCFanfic.StoryCollectors.lcficmbs.StoryParser;
using Microsoft.Playwright;
using Cookie = System.Net.Cookie;

namespace LCFanfic.StoryCollectors.lcficmbs.Console;

public class SessionCookieFactory
{
  public async Task AddSessionCookiesAsync (CookieContainer cookies, string username, string password, string whitelistKey)
  {
    foreach (var cookie in await GetCookiesFromBrowserLogin(username, password, whitelistKey))
      cookies.Add(ConvertBrowserCookie(cookie));
  }

  private static async Task<IReadOnlyList<BrowserContextCookiesResult>> GetCookiesFromBrowserLogin (
      string username,
      string password,
      string whitelistKey)
  {
    using var playwright = await Playwright.CreateAsync();
    await using var browser = await playwright.Chromium.LaunchAsync(new() { Headless = true });
    await using var context = await browser.NewContextAsync();
    await context.AddCookiesAsync(
        [
            new Microsoft.Playwright.Cookie
            {
                Name = BoardClient.HumanCookieName,
                Value = BoardClient.HumanCookieValue,
                Domain = BoardUrl.Host,
                Path = "/",
                Secure = true
            }
        ]);
    await context.RouteAsync($"https://{BoardUrl.Host}/**", route => SendWithWhitelistHeader(route, whitelistKey));

    var loginPage = await context.NewPageAsync();
    await loginPage.GotoAsync($"https://{BoardUrl.Host}/ubb/ubbthreads.php/ubb/login");
    await loginPage.Locator("input[name=Loginname]").First.FillAsync(username);
    await loginPage.Locator("input[name=Loginpass]").First.FillAsync(password);
    await loginPage.ClickAsync("input[name=buttlogin]");
    await loginPage.WaitForLoadStateAsync(LoadState.NetworkIdle);

    return await context.CookiesAsync([$"https://{BoardUrl.Host}/"]);
  }

  /// <summary>
  /// Sends the request itself without following redirects: a header set on the browser's request would
  /// go along to wherever a redirect points.
  /// </summary>
  internal static async Task SendWithWhitelistHeader (IRoute route, string whitelistKey)
  {
    var headers = new Dictionary<string, string>(route.Request.Headers) { [BoardClient.WhitelistHeader] = whitelistKey };
    var response = await route.FetchAsync(new() { Headers = headers, MaxRedirects = 0 });

    // the browser does not route the target of a redirect, so turn a redirect of the board into a new navigation
    if (response.Status is 301 or 302 or 303
        && response.Headers.TryGetValue("location", out var location)
        && Uri.TryCreate(new Uri(route.Request.Url), location, out var target)
        && BoardUrl.TryNormalize(target, out var boardTarget))
    {
      var url = WebUtility.HtmlEncode(boardTarget.AbsoluteUri);
      await route.FulfillAsync(new() { Status = 200, ContentType = "text/html", Body = $"<meta http-equiv=\"refresh\" content=\"0; url={url}\">" });
    }
    else
      await route.FulfillAsync(new() { Response = response });
  }

  internal static Cookie ConvertBrowserCookie (BrowserContextCookiesResult cookie)
  {
    return new Cookie(name: cookie.Name, value: cookie.Value, path: cookie.Path, domain: cookie.Domain)
           {
               Expires = cookie.Expires < 0 ? DateTime.MinValue : DateTimeOffset.FromUnixTimeSeconds((long)cookie.Expires).UtcDateTime,
               HttpOnly = cookie.HttpOnly,
           };
  }
}
