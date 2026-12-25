// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System.Text.RegularExpressions;

namespace LCFanfic.StoryCollectors.lcficmbs.StoryParser;

/// <summary>One post of a TOC topic. Without a recorded edit, <paramref name="LastEdited" /> is <see langword="null" />.</summary>
public record TocPost(int ForumId, int TopicId, int PostId, string Subject, string Body, DateTimeOffset? Posted, DateTimeOffset? LastEdited);

/// <summary>The content of <c>toc-entries.json</c>.</summary>
public record TocFile(DateTimeOffset Timestamp, IReadOnlyList<TocPost> Posts);

public record StoryLink(Uri Url, string Label);

/// <summary>A link which is not a comment link but cannot be followed: malformed or to another host.</summary>
public record DroppedLink(string Target, string Label)
{
  private static readonly Regex s_chapterRegex = new(
      @"^(parts?|chapter)\s*(\d|(one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|(thir|four|fif|six|seven|eigh|nine)teen|(twen|thir|for|fif|six|seven|eigh|nine)ty)\b)",
      RegexOptions.IgnoreCase | RegexOptions.Compiled);

  /// <summary>Whether the label names a chapter of the story.</summary>
  public bool IsChapter => IsChapterLabel(Label);

  public static bool IsChapterLabel (string label) => s_chapterRegex.IsMatch(label);
}

/// <summary>A subject split at a capital " By ", which may as well belong to the title.</summary>
public record CapitalByline(string Title, string Author);

/// <summary>A TOC topic describing one story. <paramref name="Author" /> is <see langword="null" /> without a byline.</summary>
public record TocTopic(
    int TopicId,
    int ThreadNumber,
    string Title,
    string? Author,
    StoryStatus Status,
    IReadOnlyList<StoryLink> Links,
    IReadOnlyList<DroppedLink> DroppedLinks,
    IReadOnlyList<TocPost> Posts)
{
  /// <summary>Only set without a byline; whether it is one depends on the authors.</summary>
  public CapitalByline? CapitalByline { get; init; }

  public Uri TocUrl => new($"https://{BoardUrl.Host}/ubb/ubbthreads.php/topics/{ThreadNumber}");
}
