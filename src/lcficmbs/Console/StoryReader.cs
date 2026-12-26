// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System.Text.RegularExpressions;
using LCFanfic.StoryCollectors.lcficmbs.StoryParser;

namespace LCFanfic.StoryCollectors.lcficmbs.Console;

/// <param name="Markdown">The content of the markdown file, only for completed stories.</param>
internal record Story(StoryMetadata Metadata, string? Markdown);

internal class StoryReader
{
  private const int c_minimumStoryLength = 1000;

  private static readonly Regex s_commentSubjectRegex = new("^(Re: )?(FDK|Comments|Feedback)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

  private readonly StoryPartParser _parser;
  private readonly AuthorDirectory _authors;
  private readonly TextWriter _log;

  private record Part(string Label, StoryPartMetadata Metadata, IReadOnlyList<ThreadPost> Posts);

  public StoryReader (StoryPartParser parser, AuthorDirectory authors, TextWriter log)
  {
    _parser = parser;
    _authors = authors;
    _log = log;
  }

  /// <exception cref="Exception">The story could not be read completely.</exception>
  public async Task<Story> ReadAsync (TocTopic topic)
  {
    var key = $"mbs{topic.ThreadNumber}";
    foreach (var link in topic.DroppedLinks)
      _log.WriteLine($"{key}: skipped link '{link.Target}' ({link.Label}): malformed or another host.");

    if (topic.Links.Count == 0)
      _log.WriteLine($"{key}: no story links.");

    var isComplete = topic.Status == StoryStatus.Complete;
    var missingChapters = topic.DroppedLinks.Where(link => link.IsChapter).ToArray();
    if (isComplete && missingChapters.Length > 0)
      throw new InvalidDataException($"Missing chapters: {string.Join(", ", missingChapters.Select(l => $"{l.Label} ({l.Target})"))}");

    var parts = new List<Part>();
    var partCount = topic.Links.Count + missingChapters.Length;
    if (isComplete && topic.Links.Count == 0)
      parts.Add(await ReadTocPostAsync(topic));
    else if (isComplete)
    {
      parts = await ReadPartsAsync(key, topic.Links, isComplete);
      partCount = parts.Count;
      if (parts.Count == 0)
        throw new InvalidDataException("None of the story links leads to a story.");
    }

    string? username = null;
    Part? firstPart = parts.Count > 0 && topic.Links.Count > 0 ? parts[0] : null;
    var (title, byline) = (topic.Title, topic.Author);
    var capital = topic.CapitalByline;
    if (capital != null && _authors.Resolve(capital.Author) != null)
      (title, byline) = (capital.Title, capital.Author);

    if (!isComplete && NeedsUsername(byline))
    {
      // only the first story page is needed, for its author
      try
      {
        foreach (var link in topic.Links)
        {
          firstPart = (await ReadPartsAsync(key, [link], isComplete)).SingleOrDefault();
          if (firstPart != null)
            break;

          partCount--;
        }
      }
      catch (Exception e) when (byline != null)
      {
        // the byline names the author well enough to export an unfinished story
        _log.WriteLine($"{key}: the first part cannot be read: {e.Message}");
      }
    }

    // a capital "By" nobody is known by is a byline when the writer of the story has that name
    if (byline == null && capital != null && capital.Author.Equals(firstPart?.Metadata.Author, StringComparison.OrdinalIgnoreCase))
      (title, byline) = (capital.Title, capital.Author);

    // a TOC post is often written by a moderator, so only a story page names the author
    // and for a byline of several people their one user would drop the others
    var names = _authors.ResolveEach(byline);
    var rawAuthor = byline;
    var isReported = false;
    if (NeedsUsername(byline))
    {
      username = firstPart?.Metadata.Author is { Length: > 0 } name ? name : null;
      if (_authors.Resolve(username) is { } users)
      {
        names = users.Select(user => new BylineName(user.Name, user)).ToArray();
        if (byline != null)
          _log.WriteLine($"{key}: byline '{byline}' is unknown, using '{username}' of the first post.");
      }
      else if (username != null)
      {
        // the writer's name is more reliable than an unknown one in the TOC
        rawAuthor = username;
        names = [new BylineName(username, null)];
        if (byline != null && !byline.Equals(username, StringComparison.OrdinalIgnoreCase))
        {
          _log.WriteLine($"{key}: byline '{byline}' and username '{username}' are unknown, using '{username}'.");
          isReported = true;
        }
      }
    }

    rawAuthor ??= username;
    var unknown = names.Where(n => n.Author == null).Select(n => n.Name).ToArray();
    var authorSlugs = unknown.Length == 0 ? names.Select(n => n.Author!.Slug).ToArray() : [];
    if (authorSlugs.Length == 0 && !isReported)
      _log.WriteLine($"{key}: warning: unknown author '{string.Join("', '", unknown)}'.");

    if (topic.Status == StoryStatus.Unknown)
      _log.WriteLine($"{key}: status unknown for '{topic.Posts[0].Subject}'. {TocJsonParser.StatusHelp}");

    var summary = parts.Append(firstPart).Select(p => p?.Metadata.Summary).FirstOrDefault(s => !string.IsNullOrEmpty(s))
                  ?? topic.Posts.Select(p => _parser.GetTocSummary(p.Body)).FirstOrDefault(s => s != null);

    DateOnly? completionDate = isComplete ? DateOnly.FromDateTime(parts[^1].Metadata.CompletionDate) : null;
    var markdownFile = isComplete ? StoryMarkdownWriter.GetFileName(topic.ThreadNumber, title) : null;
    var markdown = isComplete
        ? StoryMarkdownWriter.Write(
            title,
            names,
            completionDate!.Value,
            summary,
            parts.Select(p => new MarkdownPart(p.Label, p.Posts.Select(post => post.Html).ToArray())).ToArray())
        : null;

    var metadata = new StoryMetadata(
        key,
        topic.ThreadNumber,
        topic.TocUrl,
        title,
        rawAuthor,
        authorSlugs,
        topic.Status,
        partCount,
        completionDate,
        isComplete ? parts.Sum(p => p.Metadata.LengthInBytes) : null,
        isComplete ? parts.Sum(p => p.Metadata.WordCount) : null,
        summary,
        markdownFile);

    return new Story(metadata, markdown);
  }

  /// <summary>Without a byline, or with one unknown person, the writer of the story tells the author.</summary>
  private bool NeedsUsername (string? byline)
  {
    return byline == null || (_authors.Resolve(byline) == null && !AuthorDirectory.NamesSeveralPeople(byline));
  }

  /// <summary>The story of a topic without story links is its own first post.</summary>
  private async Task<Part> ReadTocPostAsync (TocTopic topic)
  {
    var thread = await _parser.ReadThreadAsync(topic.TocUrl, new HashSet<int>());
    var post = thread with { Posts = [thread.Posts[0]] };
    if (StoryPartParser.GetPlainTextLength(post.Posts[0].Html) < c_minimumStoryLength)
      throw new InvalidDataException("No story links.");

    return new Part("", _parser.GetStoryPartMetadata(post), post.Posts);
  }

  /// <summary>The parts of the links which lead to a story.</summary>
  private async Task<List<Part>> ReadPartsAsync (string key, IReadOnlyList<StoryLink> links, bool isComplete)
  {
    var linkedPosts = links.Select(link => StoryPartParser.GetPostId(link.Url)).OfType<int>().ToHashSet();
    var parts = new List<Part>();
    foreach (var link in links)
    {
      _log.WriteLine($"{key}: reading {link.Url}");
      var thread = await _parser.ReadThreadAsync(link.Url, linkedPosts);

      if (s_commentSubjectRegex.IsMatch(thread.Posts[0].Subject))
        _log.WriteLine($"{key}: skipped comment page {link.Url}");
      else if (thread.Forum is not (Forum.Fanfic or Forum.NFanfic or Forum.FanficChallenge))
      {
        if (isComplete && DroppedLink.IsChapterLabel(link.Label))
          throw new InvalidDataException($"Missing chapters: {link.Label} is outside of the fanfic forums ({link.Url})");

        _log.WriteLine($"{key}: skipped page outside of the fanfic forums {link.Url}");
      }
      else if (parts.Any(part => part.Posts[0].Id == thread.Posts[0].Id))
        _log.WriteLine($"{key}: skipped second link to post {thread.Posts[0].Id}.");
      else
      {
        foreach (var note in thread.Notes)
          _log.WriteLine($"{key}: {note}");

        parts.Add(new Part(link.Label, _parser.GetStoryPartMetadata(thread), thread.Posts));
      }
    }

    return parts;
  }
}
