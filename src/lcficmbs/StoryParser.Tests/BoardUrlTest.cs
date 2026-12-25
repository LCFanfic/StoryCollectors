// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

namespace LCFanfic.StoryCollectors.lcficmbs.StoryParser.Tests;

public class BoardUrlTest
{
  [Theory]
  [InlineData("http://www.lcficmbs.com/a", "https://www.lcficmbs.com/a")]
  [InlineData("https://lcficmbs.com/a", "https://www.lcficmbs.com/a")]
  [InlineData("HTTP://WWW.LCFICMBS.COM/A", "https://www.lcficmbs.com/A")]
  [InlineData("http://LcficMbs.com/a", "https://www.lcficmbs.com/a")]
  [InlineData("http://www.lcficmbs.com:8080/a", "https://www.lcficmbs.com/a")]
  [InlineData("http://lcficmbs.com/ubb/ultimatebb.php?ubb=get_topic;f=3;t=000767", "https://www.lcficmbs.com/ubb/ultimatebb.php?ubb=get_topic;f=3;t=000767")]
  [InlineData("http://lcficmbs.com/topics/1/a-title?x=1&y=2#Post3", "https://www.lcficmbs.com/topics/1/a-title?x=1&y=2#Post3")]
  public void BoardUrl_IsRewrittenToHttpsOnWww (string url, string expected)
  {
    BoardUrl.TryNormalize(new Uri(url), out var normalized).Should().BeTrue();

    normalized.AbsoluteUri.Should().Be(expected);
  }

  [Theory]
  [InlineData("https://example.org/a")]
  [InlineData("https://www.lcficmbs.com.example.org/a")]
  [InlineData("https://lcficmbs.com.example.org/a")]
  [InlineData("https://notlcficmbs.com/a")]
  [InlineData("https://sub.lcficmbs.com/a")]
  [InlineData("https://www.lcficmbs.com@example.org/a")]
  [InlineData("http://http://www.lcficmbs.com/a")]
  [InlineData("ftp://www.lcficmbs.com/a")]
  [InlineData("mailto:someone@lcficmbs.com")]
  [InlineData("file:///www.lcficmbs.com/a")]
  public void OtherHostOrScheme_IsRefused (string url)
  {
    BoardUrl.TryNormalize(new Uri(url), out _).Should().BeFalse();
  }

  [Fact]
  public void RelativeUrl_IsRefused ()
  {
    BoardUrl.TryNormalize(new Uri("/ubb/ubbthreads.php/topics/1", UriKind.Relative), out _).Should().BeFalse();
  }
}
