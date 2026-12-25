// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System;
using System.Net;
using System.Text.Json;
using LCFanfic.StoryCollectors.ArchiveOfOurOwn.Console;

namespace LCFanfic.StoryCollectors.ArchiveOfOurOwn.StoryParser.Tests;

public sealed class ProgramTest : IDisposable
{
  private readonly string _outputPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
  private readonly List<string> _requests = [];

  public void Dispose ()
  {
    File.Delete(_outputPath);
  }

  [Fact]
  public void Run_ReadsPagesUntilThereIsNoNextLink ()
  {
    var exitCode = Run(
        [_outputPath, "2023"],
        new DateTime(2026, 6, 1),
        Ok(ListingHtml.Document(ListingHtml.Work(id: 1, collectionYear: 2023), ListingHtml.NextLink)),
        Ok(ListingHtml.Document(ListingHtml.Work(id: 2, collectionYear: 2023, complete: "complete-no"), ListingHtml.DisabledNextLink)));

    exitCode.Should().Be(0);
    _requests.Should().Equal(
        "https://archiveofourown.org/collections/2023_Kerth_Award_Eligible_Stories/works/?page=1",
        "https://archiveofourown.org/collections/2023_Kerth_Award_Eligible_Stories/works/?page=2");

    using var json = JsonDocument.Parse(File.ReadAllBytes(_outputPath));
    json.RootElement.GetArrayLength().Should().Be(2);
    var story = json.RootElement[1];
    story.EnumerateObject().Select(property => property.Name).Should().Equal(
        "Url", "Rating", "Title", "Author", "CompletionDate", "LengthInBytes", "WordCount", "Summary",
        "Authors", "Status", "PartCount", "CollectionYear");
    story.GetProperty("Authors")[0].GetString().Should().Be("TheUser");
    story.GetProperty("Status").GetString().Should().Be("InProgress");
    story.GetProperty("PartCount").GetInt32().Should().Be(1);
    story.GetProperty("CollectionYear").GetInt32().Should().Be(2023);
  }

  [Fact]
  public void Run_SkipsAndNamesUnrevealedWorks_AlsoOnAPageHoldingNoOtherWork ()
  {
    var log = new StringWriter();

    var exitCode = Run(
        [_outputPath, "2024"],
        new DateTime(2026, 6, 1),
        log,
        Ok(ListingHtml.Document(ListingHtml.UnrevealedWork, ListingHtml.NextLink)),
        Ok(ListingHtml.Document(ListingHtml.Work())));

    exitCode.Should().Be(0);
    log.ToString().Should().Contain("Skipped unrevealed work: work_999");
    using var json = JsonDocument.Parse(File.ReadAllBytes(_outputPath));
    json.RootElement.GetArrayLength().Should().Be(1);
  }

  [Theory]
  [InlineData(4, 2025)]
  [InlineData(5, 2026)]
  public void Run_WithoutYearArgument_UsesPreviousYearUntilApril (int month, int expectedYear)
  {
    Run([_outputPath], new DateTime(2026, month, 30), Ok(ListingHtml.Document(ListingHtml.Work(collectionYear: expectedYear))));

    _requests.Should().ContainSingle().Which.Should().Contain($"/{expectedYear}_Kerth_");
  }

  [Theory]
  [InlineData(HttpStatusCode.ServiceUnavailable, "")]
  [InlineData(HttpStatusCode.OK, "<html><body>Retry later</body></html>")]
  public void Run_WhenPageCannotBeRead_ReturnsOneAndWritesNoExport (HttpStatusCode statusCode, string content)
  {
    var exitCode = Run(
        [_outputPath, "2024"],
        new DateTime(2026, 6, 1),
        Ok(ListingHtml.Document(ListingHtml.Work(), ListingHtml.NextLink)),
        new HttpResponseMessage(statusCode) { Content = new StringContent(content) });

    exitCode.Should().Be(1);
    File.Exists(_outputPath).Should().BeFalse();
  }

  [Fact]
  public void Run_WithInvalidYear_ReturnsOneWithoutReading ()
  {
    var exitCode = Run([_outputPath, "last"], new DateTime(2026, 6, 1));

    exitCode.Should().Be(1);
    _requests.Should().BeEmpty();
    File.Exists(_outputPath).Should().BeFalse();
  }

  private int Run (string[] args, DateTime today, params HttpResponseMessage[] responses)
  {
    return Run(args, today, TextWriter.Null, responses);
  }

  private int Run (string[] args, DateTime today, TextWriter log, params HttpResponseMessage[] responses)
  {
    using var httpClient = new HttpClient(new FakeHandler(_requests, responses));
    return Program.Run(args, httpClient, today, log);
  }

  private static HttpResponseMessage Ok (string html)
  {
    return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(html) };
  }

  private class FakeHandler (List<string> requests, HttpResponseMessage[] responses) : HttpMessageHandler
  {
    protected override Task<HttpResponseMessage> SendAsync (HttpRequestMessage request, CancellationToken cancellationToken)
    {
      requests.Add(request.RequestUri!.ToString());
      return Task.FromResult(responses[requests.Count - 1]);
    }
  }
}
