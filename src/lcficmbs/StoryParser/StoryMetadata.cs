// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

namespace LCFanfic.StoryCollectors.lcficmbs.StoryParser;

/// <summary>One story of the JSON export. The date, sizes and file are only set for completed stories.</summary>
public record StoryMetadata(
    string Key,
    int ThreadNumber,
    Uri TocUrl,
    string Title,
    string? Author,
    IReadOnlyList<string> AuthorSlugs,
    StoryStatus Status,
    int PartCount,
    DateOnly? CompletionDate,
    int? LengthInBytes,
    int? WordCount,
    string? Summary,
    string? MarkdownFile);
