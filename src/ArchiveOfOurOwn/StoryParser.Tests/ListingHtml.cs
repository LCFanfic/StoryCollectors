// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System;
using System.Text;

namespace LCFanfic.StoryCollectors.ArchiveOfOurOwn.StoryParser.Tests;

/// <summary>Hand-made listing pages following the markup of AO3.</summary>
public static class ListingHtml
{
  public const string NextLink =
      """<ol class="pagination actions pagy"><li class="next"><a href="/collections/x/works?page=2">Next</a></li></ol>""";

  public const string DisabledNextLink =
      """<ol class="pagination actions pagy"><li class="next"><span class="disabled">Next</span></li></ol>""";

  public const string OldNextLink =
      """<ol class="pagination actions"><li class="next" title="next"><a rel="next" href="/collections/x/works?page=2">Next</a></li></ol>""";

  public const string UnrevealedWork =
      """<li id="work_999" class="mystery work blurb group" role="article"><div class="header module"><h4 class="heading">Mystery Work</h4></div></li>""";

  public static string Work (
      int id = 123456,
      int collectionYear = 2024,
      string title = "The Title",
      string byline = """<a rel="author" href="/users/TheUser/pseuds/TheUser">TheUser</a>""",
      string rating = "rating-teen",
      string complete = "complete-yes",
      string chapters = "1/1",
      string? summary = "<p>The Summary</p>")
  {
    var summaryBlock = summary == null ? "" : $"""<blockquote class="userstuff summary">{summary}</blockquote>""";
    return $"""
        <li id="work_{id}" class="work blurb group" role="article">
          <div class="header module">
            <h4 class="heading">
              <a href="/collections/{collectionYear}_Kerth_Award_Eligible_Stories/works/{id}">{title}</a>
              by
              {byline}
            </h4>
            <ul class="required-tags">
              <li><a><span class="{rating} rating"></span></a></li>
              <li><a><span class="{complete} iswip"></span></a></li>
            </ul>
            <p class="datetime">17 Jun 2024</p>
          </div>
          {summaryBlock}
          <dl class="stats">
            <dt class="words">Words:</dt>
            <dd class="words">1,007</dd>
            <dt class="chapters">Chapters:</dt>
            <dd class="chapters">{chapters}</dd>
          </dl>
        </li>
        """;
  }

  public static string Document (string works, string pagination = "")
  {
    return $"""<html><body><ol class="work index group">{works}</ol>{pagination}</body></html>""";
  }

  public static Stream Page (string works, string pagination = "")
  {
    return new MemoryStream(Encoding.UTF8.GetBytes(Document(works, pagination)));
  }
}
