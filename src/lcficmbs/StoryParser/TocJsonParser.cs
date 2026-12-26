// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace LCFanfic.StoryCollectors.lcficmbs.StoryParser;

public class TocJsonParser
{
  /// <summary>What a subject needs for a known status, for messages.</summary>
  public const string StatusHelp =
      "Complete needs '(Complete)' or '1/1' in the title, or 'Complete' as its last word. In progress needs '(WIP)', '(Incomplete)' or '(In Progress)', always in brackets.";

  private const string c_complete = @"\bcompleted?\b";

  private static readonly Regex s_seriesRegex = new(
      @"^series(\s+toc|\s*:)|[\(\[]\s*series(\s+toc)?\s*[\)\]]",
      RegexOptions.IgnoreCase | RegexOptions.Compiled);

  /// <summary>
  /// A tag like "(Complete)" anywhere, the plain word at the end of the subject, or "1/1", the only part of a story, with or without brackets.
  /// </summary>
  private static readonly Regex s_completeRegex = new(
      $@"{GetTagPattern(c_complete)}|\s{c_complete}[\s!.]*$|[\(\[]\s*1/1\s*[\)\]]|,?\s1/1(?=\s|$)",
      RegexOptions.IgnoreCase | RegexOptions.Compiled);

  private static readonly Regex s_inProgressRegex = new(
      GetTagPattern(@"wip|incomplete|in\s+progress"),
      RegexOptions.IgnoreCase | RegexOptions.Compiled);

  private static readonly Regex s_completeLabelRegex = new(c_complete, RegexOptions.IgnoreCase | RegexOptions.Compiled);

  private static readonly Regex s_titleAuthorRegex = new(@"^(?<title>.*)\sby\s(?<author>.*)$", RegexOptions.Compiled);

  private static readonly Regex s_capitalByRegex = new(@"^(?<title>.*)\sBy\s(?<author>.*)$", RegexOptions.Compiled);

  private static readonly Regex s_linkRegex = new(
      @"\[url=\s*[""']?(?<target>.*?)[""']?\s*\](?<label>.*?)\[/url\]",
      RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

  private static readonly Regex s_bbCodeRegex = new(
      @"\[/?(b|i|u|s|size|color|font|spoiler|quote|img|email|url|center|list)(=[^\]]*)?\]|\[\*\]",
      RegexOptions.IgnoreCase | RegexOptions.Compiled);

  private static readonly Regex s_tocPrefixRegex = new(@"^TOC\s*:\s*", RegexOptions.IgnoreCase | RegexOptions.Compiled);

  private static readonly Regex s_tocSuffixRegex = new(@"\bTOC$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

  // "Tic and Toc" and "TOC" are authors: only a TOC separated by a dash is a label
  private static readonly Regex s_authorTocSuffixRegex = new(@"\s+[-–]+\s*TOC$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

  private static readonly Regex s_whitespaceRegex = new(@"\s+", RegexOptions.Compiled);

  /// <exception cref="InvalidDataException">The file does not have the expected format.</exception>
  public TocFile Read (Stream json)
  {
    using var document = JsonDocument.Parse(json);
    var root = document.RootElement;

    var posts = GetRequired(root, "toc-entries")
        .EnumerateArray()
        .Select(ReadPost)
        .ToArray();

    return new TocFile(GetRequired(root, "timestamp").GetDateTimeOffset(), posts);
  }

  private static TocPost ReadPost (JsonElement entry, int index)
  {
    try
    {
      return new TocPost(
          ForumId: GetRequired(entry, "forum_id").GetInt32(),
          TopicId: GetRequired(entry, "topic_id").GetInt32(),
          PostId: GetRequired(entry, "post_id").GetInt32(),
          Subject: GetRequired(entry, "topic_subject").GetString() ?? "",
          Body: GetRequired(entry, "post_body").GetString() ?? "",
          Posted: GetRequired(entry, "posted_timestamp").Deserialize<DateTimeOffset?>(),
          LastEdited: GetRequired(entry, "last_edited_timestamp").Deserialize<DateTimeOffset?>());
    }
    catch (Exception e) when (e is InvalidDataException or InvalidOperationException or FormatException or JsonException)
    {
      var fields = entry.EnumerateObject().Where(field => field.Name != "post_body").Select(field => $"{field.Name}: {field.Value}");
      throw new InvalidDataException($"TOC entry at index {index} cannot be read ({string.Join(", ", fields)}): {e.Message}", e);
    }
  }

  /// <summary>The story topics of a forum. Series are not included.</summary>
  public TocTopic[] GetTopics (TocFile file, int forumId)
  {
    return file.Posts
        .Where(post => post.ForumId == forumId)
        .GroupBy(post => post.TopicId)
        .Select(group => ParseTopic(group.OrderBy(post => post.PostId).ToArray()))
        .OfType<TocTopic>()
        .ToArray();
  }

  private TocTopic? ParseTopic (TocPost[] posts)
  {
    var subject = CollapseWhitespace(WebUtility.HtmlDecode(posts[0].Subject));
    if (s_seriesRegex.IsMatch(subject))
      return null;

    var remaining = s_completeRegex.Replace(s_inProgressRegex.Replace(subject, " "), " ");
    remaining = TrimSeparators(CollapseWhitespace(remaining));
    var (title, author) = GetTitleAndAuthor(remaining, s_titleAuthorRegex);
    var capital = author == null ? GetTitleAndAuthor(remaining, s_capitalByRegex) : default;

    var (links, droppedLinks) = GetLinks(posts);
    var status = s_completeRegex.IsMatch(subject) ? StoryStatus.Complete
        : s_inProgressRegex.IsMatch(subject) ? StoryStatus.InProgress
        : links.Count == 1 && s_completeLabelRegex.IsMatch(links[0].Label) ? StoryStatus.Complete
        : StoryStatus.Unknown;

    return new TocTopic(posts[0].TopicId, posts[0].PostId, title, author, status, links, droppedLinks, posts)
           {
               CapitalByline = capital.Author == null ? null : new CapitalByline(capital.Title, capital.Author)
           };
  }

  private static (string Title, string? Author) GetTitleAndAuthor (string subject, Regex bylineRegex)
  {
    subject = s_tocPrefixRegex.Replace(subject, "");

    var match = bylineRegex.Match(subject);
    var title = match.Success ? match.Groups["title"].Value : subject;
    title = TrimSeparators(s_tocSuffixRegex.Replace(title, ""));

    if (!match.Success)
      return (title, null);

    return (title, TrimSeparators(s_authorTocSuffixRegex.Replace(match.Groups["author"].Value, "")));
  }

  private static (IReadOnlyList<StoryLink> Links, IReadOnlyList<DroppedLink> Dropped) GetLinks (TocPost[] posts)
  {
    var links = new List<StoryLink>();
    var dropped = new List<DroppedLink>();
    var targets = new HashSet<string>(StringComparer.Ordinal);

    foreach (Match match in posts.SelectMany(post => s_linkRegex.Matches(post.Body)))
    {
      var target = WebUtility.HtmlDecode(match.Groups["target"].Value).Trim();
      var label = CollapseWhitespace(WebUtility.HtmlDecode(s_bbCodeRegex.Replace(match.Groups["label"].Value, "")));

      if (CommentLink.IsCommentLabel(label))
        continue;

      if (Uri.TryCreate(target, UriKind.Absolute, out var url) && BoardUrl.TryNormalize(url, out var normalized))
      {
        if (targets.Add(normalized.AbsoluteUri))
          links.Add(new StoryLink(normalized, label));
      }
      else if (targets.Add(target))
        dropped.Add(new DroppedLink(target, label));
    }

    return (links, dropped);
  }

  /// <summary>One of the words at the start of a bracketed text, as in "(Complete Vignette)".</summary>
  private static string GetTagPattern (string words) => $@"[\(\[]\s*({words})\b[^\(\)\[\]]*[\)\]]+";

  private static string CollapseWhitespace (string value) => s_whitespaceRegex.Replace(value, " ").Trim();

  private static string TrimSeparators (string value) => value.Trim().TrimEnd(' ', '-', '–').TrimEnd();

  private static JsonElement GetRequired (JsonElement element, string name)
  {
    if (!element.TryGetProperty(name, out var value))
      throw new InvalidDataException($"The TOC field '{name}' is missing.");

    return value;
  }
}
