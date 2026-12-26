// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System.Net;
using System.Reflection;
using Microsoft.Playwright;

namespace LCFanfic.StoryCollectors.lcficmbs.Console.Tests;

public class SessionCookieFactoryTest
{
  private const string c_login = "https://www.lcficmbs.com/ubb/ubbthreads.php/ubb/login";

  /// <summary>Fakes a Playwright interface: <see cref="Handle" /> answers its members.</summary>
  public class Fake : DispatchProxy
  {
    public Func<MethodInfo, object?[], object?> Handle { get; set; } = null!;

    protected override object? Invoke (MethodInfo? method, object?[]? args) => Handle(method!, args ?? []);

    public static T Of<T> (Func<MethodInfo, object?[], object?> handle)
        where T : class
    {
      var fake = Create<T, Fake>();
      ((Fake)(object)fake).Handle = handle;
      return fake;
    }
  }

  private RouteFetchOptions? _fetch;
  private RouteFulfillOptions? _fulfill;
  private int _fetchCount;
  private IAPIResponse? _response;

  [Fact]
  public async Task Request_GetsTheWhitelistHeader_AndFollowsNoRedirect ()
  {
    await Send(200);

    _fetch!.Headers.Should().BeEquivalentTo(
        new Dictionary<string, string> { ["accept"] = "text/html", [BoardClient.WhitelistHeader] = "test-key" });
    _fetch.MaxRedirects.Should().Be(0);
    _fetchCount.Should().Be(1);
  }

  [Theory]
  [InlineData(200, null)]
  [InlineData(404, null)]
  [InlineData(302, "https://example.org/landing")]
  [InlineData(302, "https://www.lcficmbs.com.example.org/landing")]
  [InlineData(302, null)]
  [InlineData(307, "/ubb/next")]
  public async Task OtherResponses_ArePassedThroughUnchanged (int status, string? location)
  {
    await Send(status, location);

    _fulfill!.Response.Should().BeSameAs(_response);
    _fulfill.Body.Should().BeNull();
    _fetchCount.Should().Be(1, "the target of a redirect is never requested here");
  }

  [Theory]
  [InlineData(301)]
  [InlineData(302)]
  [InlineData(303)]
  public async Task RedirectOfTheBoard_BecomesARefreshPage_SoTheTargetIsRoutedAgain (int status)
  {
    await Send(status, "http://lcficmbs.com/ubb/next?a=1&b=\"2\"");

    (_fulfill!.Status, _fulfill.ContentType, _fulfill.Response).Should().Be((200, "text/html", null));
    _fulfill.Body.Should().Be(
        "<meta http-equiv=\"refresh\" content=\"0; url=https://www.lcficmbs.com/ubb/next?a=1&amp;b=%222%22\">");
    _fetchCount.Should().Be(1);
  }

  [Fact]
  public async Task RelativeRedirect_IsResolvedAgainstTheRequest ()
  {
    await Send(302, "cfrm");

    _fulfill!.Body.Should().Contain("url=https://www.lcficmbs.com/ubb/ubbthreads.php/ubb/cfrm\"");
  }

  [Fact]
  public void SessionCookie_DoesNotExpire ()
  {
    var cookie = Convert(expires: -1);

    (cookie.Name, cookie.Value, cookie.Domain, cookie.Path, cookie.HttpOnly).Should().Be(("session", "s1", "www.lcficmbs.com", "/ubb", true));
    (cookie.Expires, cookie.Expired).Should().Be((DateTime.MinValue, false));
  }

  [Fact]
  public void PersistentCookie_ExpiresAtItsUnixTime ()
  {
    // 2100-01-01T00:00:00Z
    var cookie = Convert(expires: 4102444800);

    cookie.Expires.ToUniversalTime().Should().Be(new DateTime(2100, 1, 1, 0, 0, 0, DateTimeKind.Utc));
    cookie.Expired.Should().BeFalse();
  }

  [Fact]
  public void ConvertedCookie_IsSentToTheBoard ()
  {
    var cookies = new CookieContainer();

    cookies.Add(Convert(expires: 4102444800));

    cookies.GetCookieHeader(new Uri("https://www.lcficmbs.com/ubb/x")).Should().Be("session=s1");
  }

  private static System.Net.Cookie Convert (float expires)
  {
    return SessionCookieFactory.ConvertBrowserCookie(
        new BrowserContextCookiesResult
        {
            Name = "session",
            Value = "s1",
            Domain = "www.lcficmbs.com",
            Path = "/ubb",
            Expires = expires,
            HttpOnly = true
        });
  }

  private async Task Send (int status, string? location = null)
  {
    var headers = location == null ? new Dictionary<string, string>() : new Dictionary<string, string> { ["location"] = location };
    _response = Fake.Of<IAPIResponse>((method, _) => method.Name switch
    {
        "get_Status" => status,
        "get_Headers" => headers,
        _ => throw new NotSupportedException(method.Name)
    });
    var request = Fake.Of<IRequest>((method, _) => method.Name switch
    {
        "get_Url" => c_login,
        "get_Headers" => new Dictionary<string, string> { ["accept"] = "text/html" },
        _ => throw new NotSupportedException(method.Name)
    });
    var route = Fake.Of<IRoute>((method, args) =>
    {
      switch (method.Name)
      {
        case "get_Request":
          return request;
        case nameof(IRoute.FetchAsync):
          _fetch = (RouteFetchOptions?)args[0];
          _fetchCount++;
          return Task.FromResult(_response);
        case nameof(IRoute.FulfillAsync):
          _fulfill = (RouteFulfillOptions?)args[0];
          return Task.CompletedTask;
        default:
          throw new NotSupportedException(method.Name);
      }
    });

    await SessionCookieFactory.SendWithWhitelistHeader(route, "test-key");
  }
}
