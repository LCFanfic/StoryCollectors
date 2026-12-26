// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System.Net;

namespace LCFanfic.StoryCollectors.lcficmbs.Console.Tests;

public class BoardClientTest
{
  private const string c_board = "https://www.lcficmbs.com";

  private readonly FakeBoard _board = new();

  [Fact]
  public async Task Get_SendsWhitelistHeaderAndCookie ()
  {
    _board.Page(c_board + "/data", "content");

    var page = await _board.CreateClient().GetAsync(new Uri(c_board + "/data"));

    page.Content.Should().Be("content");
    _board.Requests.Should().ContainSingle().Which.Should().Be(new SentRequest(new Uri(c_board + "/data"), "test-key", "humans_21909=1"));
  }

  [Theory]
  [InlineData("http://www.lcficmbs.com/a")]
  [InlineData("http://lcficmbs.com/a")]
  public async Task Get_UpgradesToHttpsOnWww (string url)
  {
    _board.Page(c_board + "/a", "content");

    var page = await _board.CreateClient().GetAsync(new Uri(url));

    page.Url.Should().Be(new Uri(c_board + "/a"));
    _board.Requests.Single().Url.Should().Be(new Uri(c_board + "/a"));
  }

  [Theory]
  [InlineData("https://example.org/a")]
  [InlineData("https://www.lcficmbs.com.example.org/a")]
  [InlineData("https://sub.lcficmbs.com/a")]
  public async Task Get_ForeignHost_SendsNothing (string url)
  {
    var get = () => _board.CreateClient().GetAsync(new Uri(url));

    await get.Should().ThrowAsync<BoardException>();
    _board.Requests.Should().BeEmpty();
  }

  [Fact]
  public async Task Get_RedirectToForeignHost_DoesNotSendTheHeaderThere ()
  {
    _board.Redirect(c_board + "/a", "https://example.org/b");

    var get = () => _board.CreateClient().GetAsync(new Uri(c_board + "/a"));

    (await get.Should().ThrowAsync<BoardException>()).Which.Message.Should().NotContain("test-key");
    _board.Requests.Should().ContainSingle().Which.Url.Host.Should().Be("www.lcficmbs.com");
  }

  [Fact]
  public async Task Get_FollowsRedirects_AndKeepsTheFragment ()
  {
    _board.Redirect(c_board + "/a", "http://lcficmbs.com/b");
    _board.Redirect(c_board + "/b", "/c");
    _board.Page(c_board + "/c", "content");

    var page = await _board.CreateClient().GetAsync(new Uri(c_board + "/a#Post5"));

    page.Url.Should().Be(new Uri(c_board + "/c#Post5"));
    _board.Requests.Should().HaveCount(3).And.OnlyContain(r => r.WhitelistKey == "test-key");
  }

  [Fact]
  public async Task Get_PrefersTheFragmentOfTheNewLocation ()
  {
    _board.Redirect(c_board + "/a", "/b#Post7");
    _board.Page(c_board + "/b", "content");

    var page = await _board.CreateClient().GetAsync(new Uri(c_board + "/a#Post5"));

    page.Url.Fragment.Should().Be("#Post7");
  }

  [Fact]
  public async Task Get_GivesUpAfterTenRedirects ()
  {
    _board.Redirect(c_board + "/a", "/a");

    var get = () => _board.CreateClient().GetAsync(new Uri(c_board + "/a"));

    await get.Should().ThrowAsync<BoardException>();
    _board.Requests.Should().HaveCount(11);
  }

  [Fact]
  public async Task GetPage_FollowsMovedPage ()
  {
    _board.Page(c_board + "/old", "<meta http-equiv=\"refresh\" content=\"0; url=http://www.lcficmbs.com/new?a=1&amp;b=2\">");
    _board.Page(c_board + "/new?a=1&b=2", "<div class=\"post_inner\">");

    var page = await _board.CreateClient().GetPageAsync(new Uri(c_board + "/old#Post3"));

    _board.Requests[^1].Url.GetLeftPart(UriPartial.Query).Should().Be(c_board + "/new?a=1&b=2");
    page.Should().Contain("post_inner");
  }

  [Fact]
  public async Task GetPage_WithPosts_IgnoresRefresh ()
  {
    _board.Page(c_board + "/a", "<meta http-equiv=\"refresh\" content=\"0; url=/b\"><div class=\"post_inner\">");

    await _board.CreateClient().GetPageAsync(new Uri(c_board + "/a"));

    _board.Requests.Should().ContainSingle();
  }

  [Fact]
  public async Task GetPage_GivesUpAfterFourMovedPages ()
  {
    _board.Page(c_board + "/a", "<meta http-equiv=\"refresh\" content=\"0; url=/a\">");

    var get = () => _board.CreateClient().GetPageAsync(new Uri(c_board + "/a"));

    await get.Should().ThrowAsync<BoardException>();
    _board.Requests.Should().HaveCount(5);
  }

  [Theory]
  [InlineData(HttpStatusCode.TooManyRequests)]
  [InlineData(HttpStatusCode.ServiceUnavailable)]
  public async Task Get_RetriesTransientStatus_WithIncreasingDelay (HttpStatusCode status)
  {
    _board.Status(c_board + "/a", status);

    var get = () => _board.CreateClient().GetAsync(new Uri(c_board + "/a"));

    await get.Should().ThrowAsync<BoardException>();
    _board.Requests.Should().HaveCount(4);
    _board.Delays.Where(d => d >= TimeSpan.FromSeconds(1)).Should().Equal(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4));
  }

  [Fact]
  public async Task Get_RetriesTimeouts_ThenFails ()
  {
    _board.Timeout(c_board + "/a");

    var get = () => _board.CreateClient().GetAsync(new Uri(c_board + "/a"));

    await get.Should().ThrowAsync<BoardException>();
    _board.Requests.Should().HaveCount(4);
  }

  [Fact]
  public async Task Get_AfterATimeout_Succeeds ()
  {
    _board.Timeout(c_board + "/a");
    _board.Page(c_board + "/a", "content");

    (await _board.CreateClient().GetAsync(new Uri(c_board + "/a"))).Content.Should().Be("content");
  }

  [Fact]
  public async Task Get_DoesNotRetryOtherStatuses ()
  {
    _board.Status(c_board + "/a", HttpStatusCode.Unauthorized);

    var get = () => _board.CreateClient().GetAsync(new Uri(c_board + "/a"));

    await get.Should().ThrowAsync<BoardException>();
    _board.Requests.Should().ContainSingle();
  }

  [Fact]
  public async Task Get_WaitsBetweenRequests ()
  {
    _board.Page(c_board + "/a", "content");
    var client = _board.CreateClient();

    await client.GetAsync(new Uri(c_board + "/a"));
    await client.GetAsync(new Uri(c_board + "/a"));

    _board.Delays.Should().Equal(TimeSpan.FromMilliseconds(500));
  }

  [Fact]
  public async Task Get_AfterTheBoardSetsTheHumanCookie_SendsItOnce ()
  {
    _board.PageSettingCookie(c_board + "/a", "content", "humans_21909=1; HttpOnly; Path=/; Max-Age=34560000");
    var client = _board.CreateClient();

    await client.GetAsync(new Uri(c_board + "/a"));
    await client.GetAsync(new Uri(c_board + "/a"));

    _board.Requests[1].Cookie.Should().Be("humans_21909=1");
  }

  [Theory]
  [InlineData("www.lcficmbs.com")]
  [InlineData(".lcficmbs.com")]
  public async Task Get_WithTheHumanCookieAmongTheLoginCookies_SendsItOnce (string domain)
  {
    var cookies = new CookieContainer();
    cookies.Add(new Cookie("humans_21909", "1", "/", domain));
    cookies.Add(new Cookie("session", "s1", "/", "www.lcficmbs.com"));
    _board.Page(c_board + "/a", "content");

    await _board.CreateClient(cookies: cookies).GetAsync(new Uri(c_board + "/a"));

    _board.Requests.Single().Cookie.Should().Be("humans_21909=1; session=s1");
  }

  [Fact]
  public async Task Get_SendsLoginCookiesToo ()
  {
    var cookies = new CookieContainer();
    cookies.Add(new Cookie("session", "s1", "/", "www.lcficmbs.com"));
    _board.Page(c_board + "/a", "content");

    await _board.CreateClient(cookies: cookies).GetAsync(new Uri(c_board + "/a"));

    _board.Requests.Single().Cookie.Should().Contain("session=s1").And.Contain("humans_21909=1");
  }

  [Fact]
  public async Task Create_GivesAClient_WhichRefusesForeignHosts ()
  {
    // nothing is sent: the host is refused first
    using var client = BoardClient.Create("test-key", new CookieContainer());

    var get = () => client.GetAsync(new Uri("https://example.org/a"));

    await get.Should().ThrowAsync<BoardException>().WithMessage("*Refusing*");
  }

  [Fact]
  public async Task Get_NetworkError_FailsWithoutRetry_AndWithoutTheKey ()
  {
    _board.Fail(c_board + "/a", new HttpRequestException("connection refused"));

    var get = () => _board.CreateClient().GetAsync(new Uri(c_board + "/a"));

    (await get.Should().ThrowAsync<BoardException>()).Which.Message.Should().Contain("connection refused").And.NotContain("test-key");
    _board.Requests.Should().ContainSingle();
  }

  [Fact]
  public async Task Get_UnreadableCookieOfTheBoard_IsIgnored ()
  {
    _board.PageSettingCookie(c_board + "/a", "content", "a=1; Domain=example.org");

    (await _board.CreateClient().GetAsync(new Uri(c_board + "/a"))).Content.Should().Be("content");
  }

  [Fact]
  public async Task Get_CookieOfTheBoard_IsSentWithTheNextRequest ()
  {
    _board.PageSettingCookie(c_board + "/a", "content", "session=s1; Path=/");
    var client = _board.CreateClient();

    await client.GetAsync(new Uri(c_board + "/a"));
    await client.GetAsync(new Uri(c_board + "/a"));

    _board.Requests[1].Cookie.Should().Be("humans_21909=1; session=s1");
  }

  [Fact]
  public async Task GetPage_MovedPageWithAMalformedTarget_Fails ()
  {
    _board.Page(c_board + "/a", "<meta http-equiv=\"refresh\" content=\"0; url=https://www.lcficmbs.com:99999999/b\">");

    var get = () => _board.CreateClient().GetPageAsync(new Uri(c_board + "/a"));

    await get.Should().ThrowAsync<BoardException>().WithMessage("Malformed redirect*");
    _board.Requests.Should().ContainSingle();
  }
}
