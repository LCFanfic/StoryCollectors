// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

namespace LCFanfic.StoryCollectors.lcficmbs.StoryParser.Tests;

public class HtmlToMarkdownConverterTest
{
  [Theory]
  [InlineData("\\", "\\\\")]
  [InlineData("*", "\\*")]
  [InlineData("_", "\\_")]
  [InlineData("<", "\\<")]
  [InlineData(">", "\\>")]
  [InlineData("[", "\\[")]
  [InlineData("]", "\\]")]
  [InlineData("`", "\\`")]
  [InlineData("\\*", "\\\\\\*")]
  [InlineData("a - b # c.", "a - b # c.")]
  public void Protect_EscapesWhatMarkdownWouldRead (string text, string expected)
  {
    HtmlToMarkdownConverter.Protect(text).Should().Be(expected);
  }

  [Theory]
  // emphasis
  [InlineData("<em>a</em>", "*a*")]
  [InlineData("<i>a</i>", "*a*")]
  [InlineData("<EM>a</EM>", "*a*")]
  [InlineData("<strong>a</strong>", "**a**")]
  [InlineData("<b>a</b>", "**a**")]
  [InlineData("<strong><em>a</em></strong>", "***a***")]
  [InlineData("x<em> a </em>y", "x *a* y")]
  [InlineData("<em></em>a<b> </b>b", "a b")]
  [InlineData("<em>a</em><em>b</em>", "*ab*")]
  [InlineData("<b>a</b><b>b</b>", "**ab**")]
  [InlineData("a</em>b</b>c", "abc")]
  [InlineData("<em><strong>a<br><br>b</strong></em>", "***a***\n\n***b***")]
  // breaks and blocks
  [InlineData("a<br>b", "a  \nb")]
  [InlineData("a<br />b", "a  \nb")]
  [InlineData("a<br><br>b", "a\n\nb")]
  [InlineData("a<br><br><br>b", "a\n\nb")]
  [InlineData("a <br>b", "a  \nb")]
  [InlineData("<p>a</p><p>b</p>", "a\n\nb")]
  [InlineData("<div>a</div>b", "a\n\nb")]
  [InlineData("a<blockquote>b</blockquote>c", "a\n\nb\n\nc")]
  [InlineData("<tr>a</tr><tr>b</tr>", "a\n\nb")]
  [InlineData("a<hr>b", "a\n\n---\n\nb")]
  [InlineData("a<ul><li>b</li><li>c</li></ul>", "a  \n- b  \n- c")]
  // links
  [InlineData("<a href=\"http://x.org/\">t</a>", "[t](http://x.org/)")]
  [InlineData("<a href='http://x.org/?a=1&amp;b=2'>t</a>", "[t](http://x.org/?a=1&b=2)")]
  [InlineData("<a href=\"http://x.org/a b)\">t</a>", "[t](http://x.org/a%20b%29)")]
  [InlineData("<a href=\"#Post1\">t</a>", "t")]
  [InlineData("<a href=\"JavaScript:void(0)\">t</a>", "t")]
  [InlineData("<a href=\"\">t</a>", "t")]
  [InlineData("<a name=\"x\">t</a>", "t")]
  [InlineData("t</a>", "t")]
  // text
  [InlineData("&quot;a&quot; &amp; &#39;b&#39;", "\"a\" & 'b'")]
  [InlineData("a\r\n   b", "a b")]
  [InlineData("*a* &lt;x@y.org&gt;", "\\*a\\* \\<x@y.org\\>")]
  [InlineData("1 < 2", "1 \\< 2")]
  // markup without a meaning
  [InlineData("<span style=\"font-style: italic\">a</span>", "a")]
  [InlineData("a<img src=\"x.gif\" alt=\"lol\">b", "ab")]
  [InlineData("a<!-- note -->b", "ab")]
  [InlineData("  <br> a <br> ", "a")]
  [InlineData("", "")]
  public void Convert_Html (string html, string markdown)
  {
    HtmlToMarkdownConverter.Convert(html).Should().Be(markdown);
  }
}
