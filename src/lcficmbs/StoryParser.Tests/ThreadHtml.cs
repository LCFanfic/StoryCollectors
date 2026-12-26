// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System.Text;

namespace LCFanfic.StoryCollectors.lcficmbs.StoryParser.Tests;

public record FakePost(int Id, string User = "Author", string Body = "text", string Date = "11/18/22");

public static class ThreadHtml
{
  public static readonly string LongText = new('x', 1000);

  public static string Page (int thread, IEnumerable<FakePost> posts, int number = 1, int count = 1, string title = "A Story", int forum = 1)
  {
    var forumName = forum switch { 1 => "lois-clark-fanfic", 2 => "lois-clark-nfanfic", 3 => "fanfic-challenge", _ => "lois-clark-fanfic-tocs" };
    var html = new StringBuilder()
        .Append($"<html><head><title>{title} - Lois & Clark Fanfic Message Boards</title>")
        .Append($"<meta property=\"og:url\" content=\"https://www.lcficmbs.com/ubb/ubbthreads.php/topics/{thread}\"></head><body>")
        .Append($"<table><tr><td id=\"breadcrumbs\"><a href=\"/ubb/ubbthreads.php/forums/{forum}/1/{forumName}\">Forum</a></td></tr></table>");

    if (count > 1)
    {
      html.Append($"<table><tr><td class=\"pages acvm nw \" >Page {number} of {count} </td>\n");
      if (number > 1)
        html.Append(GetPageLink(thread, number - 1));
      html.Append($"<td class=\"page-cur acvm\">{number}</td>\n");
      if (number < count)
        html.Append(GetPageLink(thread, number + 1));
      html.Append("</tr></table>");
    }

    foreach (var post in posts)
    {
      html.Append($"<a id=\"Post{post.Id}\"></a><table class=\"t_inner\"><tr><td class=\"subjecttable\">")
          .Append($"<div class=\"truncate bold\" title=\"{title}\"></div><span class=\"date\">{post.Date}</span> <span class=\"time\">09:59 PM</span></td></tr>")
          .Append($"<tr><td><div class=\"bold author-name fwrap dblock\"><a><span class='username'>{post.User}</span></a></div></td></tr>")
          .Append($"<tr><td class=\"post-content\"><div class=\"post_inner\">\n<div id=\"body{post.Id % 7}\">{post.Body}</div>\n")
          .Append("<div class=\"edited-wording\">Edited by someone</div></div><div class=\"signature\">My signature</div></td></tr></table>");
    }

    return html.Append("</body></html>").ToString();
  }

  private static string GetPageLink (int thread, int number)
  {
    return $"<td class=\"page-n acvm cp\" onclick=\"location.href='/ubb/ubbthreads.php/topics/{thread}/{number}'\" title=\"Go to page {number}\"><span>{number}</span></td>\n";
  }
}
