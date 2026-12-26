// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

namespace LCFanfic.StoryCollectors.lcficmbs.StoryParser.Tests;

public class DroppedLinkTest
{
  [Theory]
  [InlineData("Part 1")]
  [InlineData("part1")]
  [InlineData("PARTS 1-3")]
  [InlineData("Chapter 12")]
  [InlineData("Part 3 of 5")]
  [InlineData("Part One")]
  [InlineData("Part Twelve")]
  [InlineData("Part Thirteen")]
  [InlineData("Part Fourteen")]
  [InlineData("Part Nineteen")]
  [InlineData("Part Twenty")]
  [InlineData("Chapter Twenty-Seven")]
  [InlineData("Part Forty")]
  [InlineData("Part Sixty")]
  public void LabelWithPartOrChapterAndANumber_IsAChapter (string label)
  {
    DroppedLink.IsChapterLabel(label).Should().BeTrue();
    new DroppedLink("x", label).IsChapter.Should().BeTrue();
  }

  [Theory]
  [InlineData("Party 1")]
  [InlineData("Part")]
  [InlineData("Part X")]
  [InlineData("Part of the Series")]
  [InlineData("Participants 2")]
  [InlineData("Chapters of my life")]
  [InlineData("Archive Version")]
  [InlineData("The Best Part 2")]
  [InlineData("Story 2")]
  [InlineData("")]
  public void OtherLabel_IsNotAChapter (string label)
  {
    DroppedLink.IsChapterLabel(label).Should().BeFalse();
    new DroppedLink("x", label).IsChapter.Should().BeFalse();
  }
}
