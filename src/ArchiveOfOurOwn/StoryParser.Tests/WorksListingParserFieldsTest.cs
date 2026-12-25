// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System;

namespace LCFanfic.StoryCollectors.ArchiveOfOurOwn.StoryParser.Tests;

public class WorksListingParserFieldsTest
{
  private readonly WorksListingParser _worksListingParser =
      new(new Uri("https://archiveofourown.org/collections/2024_Kerth_Award_Eligible_Stories/works/"), 2024);

  [Fact]
  public void CoAuthors_AreAllListed ()
  {
    var story = Parse(
        ListingHtml.Work(
            byline: """
                <a rel="author" href="/users/A/pseuds/A">A</a>, <a rel="author" href="/users/B/pseuds/B">B</a>
                for <a href="/users/C/gifts">C</a>
                """));

    story.Authors.Should().Equal("A", "B");
    story.Author.Should().Be("A, B");
  }

  [Fact]
  public void PseudOfUser_KeepsBothNames ()
  {
    var story = Parse(ListingHtml.Work(byline: """<a rel="author" href="/users/user/pseuds/pseud">pseud (user)</a>"""));

    story.Authors.Should().Equal("pseud (user)");
    story.Author.Should().Be("pseud (user)");
  }

  [Fact]
  public void AnonymousWork_HasNoAuthors ()
  {
    var story = Parse(ListingHtml.Work(byline: "Anonymous"));

    story.Authors.Should().BeEmpty();
    story.Author.Should().Be("Anonymous");
  }

  [Theory]
  [InlineData("complete-yes", StoryStatus.Complete)]
  [InlineData("complete-no", StoryStatus.InProgress)]
  public void Status_IsReadFromIcon (string icon, StoryStatus expected)
  {
    Parse(ListingHtml.Work(complete: icon)).Status.Should().Be(expected);
  }

  [Theory]
  [InlineData("1/1", 1)]
  [InlineData("""<a href="/works/1/chapters/2">3</a>/3""", 3)]
  [InlineData("""<a href="/works/1/chapters/2">5</a>/?""", 5)]
  [InlineData("5/?", 5)]
  public void PartCount_IsNumberOfPostedChapters (string chapters, int expected)
  {
    Parse(ListingHtml.Work(chapters: chapters)).PartCount.Should().Be(expected);
  }

  [Fact]
  public void CollectionYear_IsSet ()
  {
    Parse(ListingHtml.Work()).CollectionYear.Should().Be(2024);
  }

  [Fact]
  public void HtmlEntities_AreDecoded ()
  {
    var story = Parse(
        ListingHtml.Work(
            title: "Lois &amp; Clark&#39;s &quot;Day&quot;",
            byline: """<a rel="author" href="/users/x/pseuds/x">D&#39;Arcy</a>""",
            summary: "<p>&lt;3 &amp; more&hellip;</p>"));

    story.Title.Should().Be("Lois & Clark's \"Day\"");
    story.Author.Should().Be("D'Arcy");
    story.Authors.Should().Equal("D'Arcy");
    story.Summary.Should().Be("<3 & more…");
  }

  [Fact]
  public void Summary_ContainsAllParagraphsSeparatedByBlankLine ()
  {
    var story = Parse(ListingHtml.Work(summary: "\n  <p>First <em>one</em>.</p>\n  <p>&nbsp;</p>\n  <p>Second<br />\nline.</p>\n"));

    story.Summary.Should().Be("First one.\n\nSecond\nline.");
  }

  [Theory]
  [InlineData("<blockquote>\n<p>One.</p><p>Two.</p></blockquote>", "One.\n\nTwo.")]
  [InlineData("<p>Intro:</p>\n<ul>\n  <li>a</li>\n  <li>b</li>\n</ul>", "Intro:\n\na\nb")]
  [InlineData("<ol><li>a</li><li>b</li></ol>", "a\nb")]
  [InlineData("<p>a<br><br>b\nc</p>", "a\n\nb c")]
  public void Summary_SeparatesNestedBlocksAndListItems (string html, string expected)
  {
    Parse(ListingHtml.Work(summary: html)).Summary.Should().Be(expected);
  }

  [Fact]
  public void UnrevealedWork_IsSkipped ()
  {
    using var html = ListingHtml.Page(ListingHtml.UnrevealedWork + ListingHtml.Work());

    var page = _worksListingParser.GetPage(html);

    page.Stories.Should().ContainSingle();
    page.UnrevealedWorks.Should().Equal("work_999");
  }

  [Theory]
  [InlineData(null)]
  [InlineData("")]
  [InlineData("<p> </p>")]
  public void Summary_WhenWorkHasNone_IsNull (string? summary)
  {
    Parse(ListingHtml.Work(summary: summary)).Summary.Should().BeNull();
  }

  [Theory]
  [InlineData(ListingHtml.NextLink, true)]
  [InlineData(ListingHtml.OldNextLink, true)]
  [InlineData(ListingHtml.DisabledNextLink, false)]
  [InlineData("", false)]
  public void HasNextPage_FollowsNextLink (string pagination, bool expected)
  {
    using var html = ListingHtml.Page(ListingHtml.Work(), pagination);

    _worksListingParser.GetPage(html).HasNextPage.Should().Be(expected);
  }

  [Fact]
  public void PageWithoutWorks_Throws ()
  {
    using var html = ListingHtml.Page("");

    var parse = () => _worksListingParser.GetPage(html);

    parse.Should().Throw<InvalidDataException>();
  }

  [Fact]
  public void WorkWithoutStatus_Throws ()
  {
    var parse = () => Parse(ListingHtml.Work(complete: "unknown"));

    parse.Should().Throw<InvalidDataException>();
  }

  private StoryMetadata Parse (string work)
  {
    using var html = ListingHtml.Page(work);
    return _worksListingParser.GetPage(html).Stories.Single();
  }
}
