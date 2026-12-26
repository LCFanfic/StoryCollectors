// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using HtmlAgilityPack;

namespace LCFanfic.StoryCollectors.lcficmbs.StoryParser;

/// <param name="Date">Date and time as shown on the page.</param>
public record ThreadPost(int Id, string Subject, string User, string Date, string Html);

/// <param name="Posts">The posts of the story part.</param>
/// <param name="Notes">Findings a person should look at.</param>
public record StoryThread(Forum Forum, IReadOnlyList<ThreadPost> Posts, IReadOnlyList<string> Notes);

public class StoryPartParser
{
  private const int c_minimumStoryLength = 1000;

  private static readonly Regex s_postIdRegex = new(@"(?:/topics/|\bNumber[/=]|#Post)(?<id>[1-9]\d*)", RegexOptions.RightToLeft | RegexOptions.Compiled);

  /// <summary>The current page in the list of pages, with the link to the next one.</summary>
  private static readonly Regex s_pageRegex = new(
      @"<td class=""page-cur[^>]*>(?<number>\d+)</td>(\s*<td class=""page-n[^>]*location\.href='(?<next>[^']+)')?",
      RegexOptions.Compiled);

  private static readonly Regex s_tagRegex = new(@"<[^>]+>", RegexOptions.Compiled);
  private static readonly Regex s_whitespaceRegex = new(@"\s+", RegexOptions.Compiled);
  private static readonly Regex s_breakRegex = new(@"<br\s*/?>", RegexOptions.IgnoreCase | RegexOptions.Compiled);

  private static readonly Regex s_bbCodeRegex = new(
      @"\[url=[^\]]*\]|\[/?(b|i|u|s|size|color|font|url|quote|spoiler|center)(=[^\]]*)?\]",
      RegexOptions.IgnoreCase | RegexOptions.Compiled);

  private readonly IPageLoader _pageLoader;

  public StoryPartParser (IPageLoader pageLoader)
  {
    _pageLoader = pageLoader;
  }

  /// <summary>The number of the post a link points to. Links of the old board software have none.</summary>
  public static int? GetPostId (Uri url)
  {
    var match = s_postIdRegex.Match(url.AbsoluteUri);
    return match.Success ? int.Parse(match.Groups["id"].Value, CultureInfo.InvariantCulture) : null;
  }

  /// <summary>
  /// From the first post of a thread: that post and every directly following one of the same author, also on the next pages.
  /// From any other post: only that post.
  /// The notes name short posts taken, and text of the author which was not taken.
  /// </summary>
  /// <param name="otherParts">Posts other links of the story point to. The story part ends before them.</param>
  public async Task<StoryThread> ReadThreadAsync (Uri url, IReadOnlySet<int> otherParts)
  {
    // the board answers the number of any post with the page holding that post
    var id = GetPostId(url);
    var html = await _pageLoader.GetPageAsync(id == null ? url : GetBoardUrl($"/ubb/ubbthreads.php/topics/{id}"));
    var document = Load(html);
    var posts = GetPosts(document);
    var start = id == null ? 0 : Array.FindIndex(posts, post => post.Id == id);
    if (start < 0 || posts.Length == 0)
      throw new InvalidDataException($"Post not found: {url}");

    var first = posts[start];
    var story = new List<ThreadPost> { first };
    var notes = new List<string>();
    var isThreadStart = start == 0 && IsFirstPage(html);
    var isRunOver = !isThreadStart;

    await foreach (var post in ReadFollowingPostsAsync(posts[(start + 1)..], html))
    {
      var isSameAuthor = first.User.Length > 0 && post.User.Equals(first.User, StringComparison.OrdinalIgnoreCase) && !otherParts.Contains(post.Id);
      var isShort = GetPlainTextLength(post.Html) < c_minimumStoryLength;

      isRunOver |= !isSameAuthor;
      if (!isRunOver)
      {
        story.Add(post);
        if (isShort)
          notes.Add($"Short post {post.Id} may be a note rather than story.");
      }
      else if (isSameAuthor && !isShort)
        notes.Add($"Post {post.Id} by the same author was not taken and may be missed story text.");

      if (!isThreadStart)
        break;
    }

    return new StoryThread(GetForum(document.DocumentNode.SelectNodes(".//td[@id='breadcrumbs']//a")), story, notes);
  }

  private async IAsyncEnumerable<ThreadPost> ReadFollowingPostsAsync (ThreadPost[] posts, string html)
  {
    while (true)
    {
      foreach (var post in posts)
        yield return post;

      var next = s_pageRegex.Match(html).Groups["next"];
      if (!next.Success)
        yield break;

      html = await _pageLoader.GetPageAsync(GetBoardUrl(next.Value));
      posts = GetPosts(Load(html));
      if (posts.Length == 0 || IsFirstPage(html))
        throw new InvalidDataException($"Page not found: {next.Value}");
    }
  }

  /// <summary>Metadata of all posts of one part.</summary>
  public StoryPartMetadata GetStoryPartMetadata (StoryThread thread)
  {
    var posts = thread.Posts;
    var texts = posts.Select(post => GetText(post.Html)).ToArray();

    return new StoryPartMetadata(
        Title: posts[0].Subject,
        Author: posts[0].User,
        CompletionDate: DateTime.ParseExact(posts[^1].Date, "MM/dd/yy hh:mm tt", CultureInfo.InvariantCulture),
        LengthInBytes: texts.Sum(text => text.Length),
        WordCount: texts.Sum(GetWordCount),
        Forum: thread.Forum,
        Summary: GetSummary(string.Join("\n", texts)) is { } summary ? WebUtility.HtmlDecode(summary).Trim() : null);
  }

  /// <summary>The summary labelled in a TOC post (BBCode).</summary>
  public string? GetTocSummary (string body)
  {
    var text = s_breakRegex.Replace(body, "\n");
    text = s_bbCodeRegex.Replace(text, "");
    text = WebUtility.HtmlDecode(s_tagRegex.Replace(text, ""));
    return GetSummary(text) is { Length: > 0 } summary ? summary.Trim() : null;
  }

  public static int GetPlainTextLength (string html)
  {
    return s_whitespaceRegex.Replace(WebUtility.HtmlDecode(s_tagRegex.Replace(html, " ")), " ").Trim().Length;
  }

  private static Uri GetBoardUrl (string path) => new($"https://{BoardUrl.Host}{path}");

  /// <summary>A thread of one page has no list of pages.</summary>
  private static bool IsFirstPage (string html) => s_pageRegex.Match(html).Groups["number"].Value is "" or "1";

  private static HtmlDocument Load (string html)
  {
    var document = new HtmlDocument();
    document.LoadHtml(html);
    return document;
  }

  private static ThreadPost[] GetPosts (HtmlDocument document)
  {
    var anchors = document.DocumentNode.SelectNodes("//a[starts-with(@id,'Post')]");
    return anchors?.Select(GetPost).ToArray() ?? [];
  }

  private static ThreadPost GetPost (HtmlNode anchor)
  {
    HtmlNode Find (HtmlNode node, string xpath) => node.SelectSingleNode(xpath) ?? throw new InvalidDataException($"{anchor.Id}: '{xpath}' not found.");

    var post = Find(anchor, "./following-sibling::table[1]");
    var subjectBlock = Find(post, ".//td[@class='subjecttable']");
    var date = Find(subjectBlock, ".//span[@class='date']").InnerText.Trim();
    var time = Find(subjectBlock, ".//span[@class='time']").InnerText.Trim();

    return new ThreadPost(
        int.Parse(anchor.Id!["Post".Length..], CultureInfo.InvariantCulture),
        WebUtility.HtmlDecode(Find(subjectBlock, ".//div[@class='truncate bold']").GetAttributeValue("title", "")).Trim(),
        WebUtility.HtmlDecode(post.SelectSingleNode(".//div[@class='bold author-name fwrap dblock']//span")?.InnerText ?? "").Trim(),
        $"{date} {time}",
        Find(post, ".//div[starts-with(@id,'body')]").InnerHtml);
  }

  private static string GetText (string html)
  {
    var document = Load(html);
    var breaks = document.DocumentNode.SelectNodes("//br");
    if (breaks != null)
    {
      foreach (var node in breaks)
        node.ParentNode!.ReplaceChild(document.CreateTextNode("\n"), node);
    }

    return document.DocumentNode.InnerText;
  }

  private static Forum GetForum (HtmlNodeCollection? breadcrumbs)
  {
    var hrefs = breadcrumbs?.Select(a => a.GetAttributeValue("href", "")).ToArray() ?? [];

    if (hrefs.Contains("/ubb/ubbthreads.php/forums/1/1/lois-clark-fanfic", StringComparer.OrdinalIgnoreCase))
      return Forum.Fanfic;
    else if (hrefs.Contains("/ubb/ubbthreads.php/forums/2/1/lois-clark-nfanfic", StringComparer.OrdinalIgnoreCase))
      return Forum.NFanfic;
    else if (hrefs.Contains("/ubb/ubbthreads.php/forums/3/1/fanfic-challenge", StringComparer.OrdinalIgnoreCase))
      return Forum.FanficChallenge;
    else
      return Forum.Other;
  }

  private static int GetWordCount (string story)
  {
    var wordCount = 0;
    var lastChar = ' ';

    foreach (var currentChar in story)
    {
      if (Char.IsWhiteSpace(lastChar) && !Char.IsWhiteSpace(currentChar))
        wordCount++;

      lastChar = currentChar;
    }

    return wordCount;
  }

  private static string? GetSummary (string story)
  {
    var nonEmptyLinesBeforeSummary = 0;
    const int maxNonEmptyLinesBeforeSummary = 20;
    var storyLinesEnumerator = story.AsSpan().EnumerateLines();
    while (storyLinesEnumerator.MoveNext())
    {
      var line = storyLinesEnumerator.Current.Trim();

      if (line.StartsWith("Summary:") || line.SequenceEqual("Summary"))
      {
        var remainingLine = line.Slice("Summary".Length).TrimStart(new[] { ' ', ':' }).TrimEnd();
        if (remainingLine.Length > 0)
          return remainingLine.ToString();

        while (storyLinesEnumerator.MoveNext() && storyLinesEnumerator.Current.Trim().IsEmpty)
        {
          // skip whitespace and blank lines
        }

        var nextLine = storyLinesEnumerator.Current.Trim();
        return nextLine.ToString();
      }
      else if (!line.Trim().IsEmpty)
      {
        nonEmptyLinesBeforeSummary++;
        if (nonEmptyLinesBeforeSummary == maxNonEmptyLinesBeforeSummary)
          return null;
      }
    }

    return null;
  }
}
