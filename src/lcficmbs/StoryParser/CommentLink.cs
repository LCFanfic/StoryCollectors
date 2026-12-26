// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

namespace LCFanfic.StoryCollectors.lcficmbs.StoryParser;

public static class CommentLink
{
  private static readonly string[] s_commentWords = ["Comments", "FDK", "Feedback"];

  /// <summary>
  /// A label (or page title) that starts or ends with a feedback word names a comment thread,
  /// except for "... and Comments" or "... & Comments", which holds the story too.
  /// </summary>
  public static bool IsCommentLabel (string label)
  {
    var trimmed = label.Trim();
    return s_commentWords.Any(
        word => trimmed.StartsWith(word, StringComparison.OrdinalIgnoreCase)
                || (trimmed.EndsWith(word, StringComparison.OrdinalIgnoreCase)
                    && !trimmed.EndsWith(" and " + word, StringComparison.OrdinalIgnoreCase)
                    && !trimmed.EndsWith(" & " + word, StringComparison.OrdinalIgnoreCase)));
  }
}
