// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace LCFanfic.StoryCollectors.lcficmbs.StoryParser;

/// <param name="Posts">The html of the posts of the part.</param>
public record MarkdownPart(string Label, IReadOnlyList<string> Posts);

public static class StoryMarkdownWriter
{
  public static string GetFileName (int threadNumber, string title)
  {
    var name = Regex.Replace(title, @"[\\/:*?""<>|\x00-\x1f]", " ");
    name = Regex.Replace(name, @"\s+", " ").Trim().TrimEnd('.', ' ');
    return $"mbs{threadNumber} - {name}.md";
  }

  /// <param name="names">The authors in order; an unknown one is written with its raw name.</param>
  public static string Write (
      string title,
      IReadOnlyList<BylineName> names,
      DateOnly completionDate,
      string? summary,
      IReadOnlyList<MarkdownPart> parts)
  {
    // the address stays as it is: escaped angle brackets would not make a mail link
    var byline = string.Join(
        ", ",
        names.Select(n => HtmlToMarkdownConverter.Protect(n.Author?.Name ?? n.Name) + (n.Author?.Email is { } email ? $" <{email}>" : "")));

    var result = new StringBuilder()
        .Append(HtmlToMarkdownConverter.Protect(title)).Append("\n\n")
        .Append("By ").Append(byline).Append("\n\n")
        .Append("Rated: \n\n")
        .Append("Submitted: ").Append(completionDate.ToString("MMMM yyyy", CultureInfo.InvariantCulture)).Append("\n\n")
        .Append("Summary:");

    if (!string.IsNullOrEmpty(summary))
      result.Append(' ').Append(HtmlToMarkdownConverter.Protect(summary));
    result.Append("\n\n");

    for (var i = 0; i < parts.Count; i++)
    {
      if (parts.Count > 1)
      {
        var label = string.IsNullOrWhiteSpace(parts[i].Label) ? $"Part {i + 1}" : parts[i].Label.Trim();
        result.Append("## ").Append(HtmlToMarkdownConverter.Protect(label)).Append("\n\n");
      }

      foreach (var post in parts[i].Posts)
        result.Append(HtmlToMarkdownConverter.Convert(post)).Append("\n\n");
    }

    return result.ToString().TrimEnd('\n') + "\n";
  }
}
