// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

namespace LCFanfic.StoryCollectors.lcficmbs.StoryParser.Tests;

public class TocTopicTest
{
  [Fact]
  public void TocUrl_PointsToTheThreadOfTheLowestPost ()
  {
    var topic = new TocTopic(28479, 171988, "Title", null, StoryStatus.Unknown, [], [], []);

    topic.TocUrl.Should().Be(new Uri("https://www.lcficmbs.com/ubb/ubbthreads.php/topics/171988"));
  }
}
