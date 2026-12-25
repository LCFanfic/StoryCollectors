// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System;
using System.Text;

namespace LCFanfic.StoryCollectors.ArchiveOfOurOwn.StoryParser.Tests;

public class WorksListingParserTest
{
  private readonly WorksListingParser _worksListingParser;

  public WorksListingParserTest ()
  {
    _worksListingParser = new WorksListingParser(new Uri ("https://archiveofourown.org/collections/2024_Kerth_Award_Eligible_Stories/works/"), 2024);
  }

  [Fact]
  public void GivenTestData_FindsMatchingEntries ()
  {
    using var testData = Resources.GetAo3Listing();

    var page = _worksListingParser.GetPage(testData);
    page.HasNextPage.Should().BeFalse();
    var tocEntries = page.Stories;
    tocEntries
        .Should()
        .ContainEquivalentOf(
            new StoryMetadata(
                Url: new Uri("https://archiveofourown.org/works/57670891"),
                Title: "Interview with a Spaceman",
                Author: "CalliopeWayne",
                CompletionDate: new DateTime(2024, 7, 26),
                Rating: Rating.NotRated,
                LengthInBytes: 20919,
                WordCount: 3670,
                Summary: "Lois is preparing for a date with her best friend and second guessing her choice to go out with the bumbling idiot when Superman drops by for an interview.",
                Authors: ["CalliopeWayne"],
                Status: StoryStatus.Complete,
                PartCount: 1,
                CollectionYear: 2024));
    tocEntries
        .Should()
        .ContainEquivalentOf(
            new StoryMetadata(
                Url: new Uri("https://archiveofourown.org/works/61568836"),
                Title: "Snapshot",
                Author: "90sfangirl79",
                CompletionDate: new DateTime(2024,12, 23),
                Rating: Rating.GeneralAudience,
                LengthInBytes: 5740,
                WordCount: 1007,
                Summary: "It’s Christmas in Metropolis…but which Metropolis?",
                Authors: ["90sfangirl79"],
                Status: StoryStatus.Complete,
                PartCount: 1,
                CollectionYear: 2024));
    tocEntries.Should().HaveCount(8);
  }

  [Fact]
  public void GivenTestData_WhenEntryIsNotRated_ThenReturnsWithRatingNotRated ()
  {
    using var testData = GetTestDataForRating("rating-notrated");

    var storyEntries = _worksListingParser.GetPage(testData).Stories;
    storyEntries
        .Should()
        .Satisfy(storyMetadata => storyMetadata.Rating == Rating.NotRated);
  }

  [Fact]
  public void GivenTestData_WhenEntryIsGeneralAudience_ThenReturnsWithRatingGeneralAudience ()
  {
    using var testData = GetTestDataForRating("rating-general-audience");

    var storyEntries = _worksListingParser.GetPage(testData).Stories;
    storyEntries
        .Should()
        .Satisfy(storyMetadata => storyMetadata.Rating == Rating.GeneralAudience);
  }

  [Fact]
  public void GivenTestData_WhenEntryIsTeen_ThenReturnsWithRatingTeen ()
  {
    using var testData = GetTestDataForRating("rating-teen");

    var storyEntries = _worksListingParser.GetPage(testData).Stories;
    storyEntries
        .Should()
        .Satisfy(storyMetadata => storyMetadata.Rating == Rating.Teen);
  }

  [Fact]
  public void GivenTestData_WhenEntryIsMature_ThenReturnsWithRatingMature ()
  {
    using var testData = GetTestDataForRating("rating-mature");

    var storyEntries = _worksListingParser.GetPage(testData).Stories;
    storyEntries
        .Should()
        .Satisfy(storyMetadata => storyMetadata.Rating == Rating.Mature);
  }

  [Fact]
  public void GivenTestData_WhenEntryIsExplicit_ThenReturnsWithRatingExplicit ()
  {
    using var testData = GetTestDataForRating("rating-explicit");

    var storyEntries = _worksListingParser.GetPage(testData).Stories;
    storyEntries
        .Should()
        .Satisfy(storyMetadata => storyMetadata.Rating == Rating.Explicit);
  }

  private Stream GetTestDataForRating (string rating)
  {
    return ListingHtml.Page(ListingHtml.Work(rating: rating));
  }
}
