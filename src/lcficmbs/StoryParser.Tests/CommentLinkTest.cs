// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

namespace LCFanfic.StoryCollectors.lcficmbs.StoryParser.Tests;

public class CommentLinkTest
{
  [Theory]
  [InlineData("Comments")]
  [InlineData("Comments on part 1")]
  [InlineData("Part 1 Comments")]
  [InlineData("cOMMENTS")]
  [InlineData("FDK")]
  [InlineData("fdk for part 1")]
  [InlineData("Part 1 Fdk")]
  [InlineData("Feedback")]
  [InlineData("FEEDBACK thread")]
  [InlineData("Story feedback")]
  [InlineData("  Comments  ")]
  public void LabelStartingOrEndingWithAFeedbackWord_IsACommentLink (string label)
  {
    CommentLink.IsCommentLabel(label).Should().BeTrue();
  }

  [Theory]
  [InlineData("Story and Comments")]
  [InlineData("Story and FDK")]
  [InlineData("Story & FDK")]
  [InlineData("Story AND feedback")]
  [InlineData("No Comments Yet")]
  [InlineData("The FDK Wars")]
  [InlineData("A feedback loop")]
  [InlineData("Part 1")]
  [InlineData("")]
  public void OtherLabel_IsNotACommentLink (string label)
  {
    CommentLink.IsCommentLabel(label).Should().BeFalse();
  }
}
