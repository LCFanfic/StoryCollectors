// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System;
using LCFanfic.StoryCollectors.ArchiveOfOurOwn.StoryParser;

namespace LCFanfic.StoryCollectors.ArchiveOfOurOwn.Console;

public class StoryReader
{
  private readonly TextWriter _logOutput;
  private readonly HttpClient _httpClient;


  public StoryReader (TextWriter logOutput, HttpClient httpClient)
  {
    _logOutput = logOutput;
    _httpClient = httpClient;
  }

  /// <summary>Reads all pages of the collection. Any page that cannot be read throws, so that no partial export is written.</summary>
  public IReadOnlyList<StoryMetadata> ReadStoriesFromCollection (int collectionYear)
  {
    var baseUrl = $"https://archiveofourown.org/collections/{collectionYear}_Kerth_Award_Eligible_Stories/works/";
    var worksListingParser = new WorksListingParser(new Uri(baseUrl), collectionYear);

    var stories = new List<StoryMetadata>();
    var page = 0;
    WorksListingPage listing;
    do
    {
      var url = new Uri(baseUrl + "?page=" + ++page);
      _logOutput.WriteLine(url);

      using var html = _httpClient.GetStreamAsync(url).GetAwaiter().GetResult();
      listing = worksListingParser.GetPage(html);

      foreach (var story in listing.Stories)
        _logOutput.WriteLine(story.Title + " by " + story.Author);
      foreach (var work in listing.UnrevealedWorks)
        _logOutput.WriteLine("Skipped unrevealed work: " + work);
      stories.AddRange(listing.Stories);
    } while (listing.HasNextPage);

    return stories;
  }
}
