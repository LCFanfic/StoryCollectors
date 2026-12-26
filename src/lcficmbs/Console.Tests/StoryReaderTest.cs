// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System.Text;
using LCFanfic.StoryCollectors.lcficmbs.StoryParser;
using LCFanfic.StoryCollectors.lcficmbs.StoryParser.Tests;

namespace LCFanfic.StoryCollectors.lcficmbs.Console.Tests;

public class StoryReaderTest
{
  private const string c_topics = "https://www.lcficmbs.com/ubb/ubbthreads.php/topics/";

  private readonly FakeBoard _board = new();
  private readonly StringWriter _log = new();

  [Fact]
  public async Task CompletedStory_SumsItsParts_AndIsDatedByTheLast ()
  {
    Story(100, new FakePost(100, Body: "one two", Date: "12/24/22"));
    Story(200, new FakePost(200, Body: "three", Date: "01/02/23"));

    var story = await Read(Topic(StoryStatus.Complete, "Author", 100, 200));

    var metadata = story.Metadata;
    (metadata.Key, metadata.ThreadNumber, metadata.PartCount).Should().Be(("mbs5", 5, 2));
    (metadata.WordCount, metadata.LengthInBytes).Should().Be((3, 12));
    metadata.CompletionDate.Should().Be(new DateOnly(2023, 1, 2));
    metadata.TocUrl.Should().Be(new Uri(c_topics + "5"));
    metadata.MarkdownFile.Should().Be("mbs5 - Title.md");
    story.Markdown.Should().Contain("## Part 1\n\none two\n\n## Part 2\n\nthree\n");
  }

  [Theory]
  [InlineData(StoryStatus.InProgress)]
  [InlineData(StoryStatus.Unknown)]
  public async Task UnfinishedStory_WithByline_IsNotRead_AndHasNoSizes (StoryStatus status)
  {
    var story = await Read(Topic(status, "Darth Michael", 100, 200));

    _board.Requests.Should().BeEmpty();
    var metadata = story.Metadata;
    (metadata.PartCount, metadata.CompletionDate, metadata.WordCount, metadata.LengthInBytes, metadata.MarkdownFile)
        .Should().Be((2, null, null, null, null));
    story.Markdown.Should().BeNull();
    _log.ToString().Contains($"status unknown for 'Title'. {TocJsonParser.StatusHelp}").Should().Be(status == StoryStatus.Unknown);
  }

  [Theory]
  [InlineData("Summary: from the story.", "from the story.")]
  [InlineData("no label", "from the TOC.")]
  public async Task Summary_ComesFromTheParts_ElseFromTheTocPost (string body, string summary)
  {
    Story(100, new FakePost(100, Body: body));

    var story = await Read(Topic(StoryStatus.Complete, "Author", "Summary: from the TOC.", 100));

    story.Metadata.Summary.Should().Be(summary);
  }

  [Fact]
  public async Task Summary_OfTheFirstPartHavingOne_Wins ()
  {
    Story(100, new FakePost(100));
    Story(200, new FakePost(200, Body: "Summary: second."));
    Story(300, new FakePost(300, Body: "Summary: third."));

    (await Read(Topic(StoryStatus.Complete, "Author", 100, 200, 300))).Metadata.Summary.Should().Be("second.");
  }

  [Theory]
  [InlineData(2)]
  [InlineData(3)]
  public async Task AllThreeFanficForums_AreStories (int forum)
  {
    _board.Page(c_topics + "100", ThreadHtml.Page(100, [new FakePost(100)], forum: forum));

    (await Read(Topic(StoryStatus.Complete, "Author", 100))).Metadata.PartCount.Should().Be(1);
  }

  [Theory]
  [InlineData("FDK: Title")]
  [InlineData("comments: Title")]
  [InlineData("Feedback for Title")]
  [InlineData("Re: FDK: Title")]
  public async Task NoneOfTheLinksLeadingToAStory_Fails (string title)
  {
    _board.Page(c_topics + "100", ThreadHtml.Page(100, [new FakePost(100)], title: title));

    var read = () => Read(Topic(StoryStatus.Complete, "Author", 100));

    await read.Should().ThrowAsync<InvalidDataException>().WithMessage("*None of the story links*");
    _log.ToString().Should().Contain("skipped comment page");
  }

  [Fact]
  public async Task FailingPage_FailsTheWholeStory ()
  {
    Story(100, new FakePost(100));

    var read = () => Read(Topic(StoryStatus.Complete, "Author", 100, 200));

    await read.Should().ThrowAsync<BoardException>();
  }

  [Fact]
  public async Task UnfinishedStory_WithoutByline_SkipsACommentPage_ForTheAuthor ()
  {
    _board.Page(c_topics + "100", ThreadHtml.Page(100, [new FakePost(100, "Reader")], title: "FDK: Title"));
    Story(200, new FakePost(200, "Writer"));
    Story(300, new FakePost(300, "Other"));

    var story = await Read(Topic(StoryStatus.InProgress, null, 100, 200, 300));

    (story.Metadata.Author, story.Metadata.PartCount).Should().Be(("Writer", 2));
    _board.Requests.Should().NotContain(r => r.Url.AbsoluteUri.Contains("300"));
  }

  [Fact]
  public async Task UnfinishedStory_WithoutBylineAndStoryPage_HasNoAuthor ()
  {
    var story = await Read(Topic(StoryStatus.InProgress, null));

    (story.Metadata.Author, story.Metadata.PartCount).Should().Be((null, 0));
    story.Metadata.AuthorSlugs.Should().BeEmpty();
    _log.ToString().Should().Contain("no story links").And.Contain("unknown author");
  }

  [Fact]
  public async Task SecondLinkToTheSamePost_IsNotExportedTwice ()
  {
    Story(100, new FakePost(100, Body: "once"));
    _board.Page(c_topics + "999", ThreadHtml.Page(100, [new FakePost(100, Body: "once")]));
    var topic = Topic(StoryStatus.Complete, "Author") with
                {
                    Links = [new StoryLink(new Uri(c_topics + "100"), "Part 1"), new StoryLink(new Uri(c_topics + "999#Post100"), "Again")]
                };

    var story = await Read(topic);

    story.Metadata.PartCount.Should().Be(1);
    story.Markdown.Should().EndWith("Summary:\n\nonce\n");
    _log.ToString().Should().Contain("second link to post 100");
  }

  [Fact]
  public async Task TocPostFallback_DoesNotTakeTheModeratorAsAuthor ()
  {
    _board.Page(c_topics + "5", ThreadHtml.Page(5, [new FakePost(5, "Writer", ThreadHtml.LongText)], forum: 6));

    var story = await Read(Topic(StoryStatus.Complete, null));

    (story.Metadata.Author, story.Metadata.PartCount).Should().Be((null, 0));
    story.Markdown.Should().Contain(ThreadHtml.LongText);
  }

  [Theory]
  [InlineData(999, 5, "No story links.")]
  [InlineData(1000, 6, "Post not found*")]
  public async Task TocPostFallback_NeedsTheTopicsOwnLongPost (int length, int postId, string message)
  {
    _board.Page(c_topics + "5", ThreadHtml.Page(5, [new FakePost(postId, Body: new string('x', length))], forum: 6));

    var read = () => Read(Topic(StoryStatus.Complete, "Author"));

    await read.Should().ThrowAsync<InvalidDataException>().WithMessage(message);
  }

  [Theory]
  [InlineData("Darth Michael", "Somebody", "michael", "Darth Michael")]
  [InlineData("Unknown", "Darth Michael", "michael", "Unknown")]
  [InlineData(null, "Darth Michael", "michael", "Darth Michael")]
  [InlineData(null, "Somebody", "", "Somebody")]
  [InlineData("Unknown and Other", "Darth Michael", "", "Unknown and Other")]
  [InlineData("Unknown and Other", "Somebody", "", "Unknown and Other")]
  [InlineData("Big", "big1987", "", "big1987")]
  public async Task Author_IsTheByline_AndTheUsernameHelpsForOnePersonOnly (string? byline, string username, string slugs, string author)
  {
    Story(100, new FakePost(100, username));

    var metadata = (await Read(Topic(StoryStatus.Complete, byline, 100))).Metadata;

    metadata.Author.Should().Be(author);
    string.Join(",", metadata.AuthorSlugs).Should().Be(slugs);
  }

  [Fact]
  public async Task NotesOfThePostSelection_AreLoggedWithTheStory ()
  {
    Story(100, new FakePost(100), new FakePost(101, Body: "bump"));

    await Read(Topic(StoryStatus.Complete, "Author", 100) with { Links = [new StoryLink(new Uri(c_topics + "100"), "Part 1")] });

    _log.ToString().Should().Contain("mbs5: Short post 101");
  }

  [Theory]
  [InlineData(StoryStatus.InProgress)]
  [InlineData(StoryStatus.Unknown)]
  public async Task UnfinishedStory_WithAnUnknownByline_UsesTheUsernameOfTheFirstPost (StoryStatus status)
  {
    Story(100, new FakePost(100, "Darth Michael"));

    var metadata = (await Read(Topic(status, "Nan", 100, 200))).Metadata;

    metadata.Author.Should().Be("Nan");
    metadata.AuthorSlugs.Should().Equal("michael");
    _board.Requests.Should().ContainSingle();
    _log.ToString().Should().Contain("mbs5: byline 'Nan' is unknown, using 'Darth Michael' of the first post.")
        .And.NotContain("unknown author");
  }

  [Fact]
  public async Task CompletedStory_WithAnUnknownByline_NamesBothInTheLog ()
  {
    Story(100, new FakePost(100, "Darth Michael"));

    var story = await Read(Topic(StoryStatus.Complete, "Nan", 100));

    story.Markdown.Should().Contain("\nBy Michael\n");
    _log.ToString().Should().Contain("mbs5: byline 'Nan' is unknown, using 'Darth Michael' of the first post.");
  }

  [Theory]
  [InlineData(StoryStatus.InProgress)]
  [InlineData(StoryStatus.Complete)]
  public async Task UnknownByline_AndUnknownUsername_UsesTheUsername (StoryStatus status)
  {
    Story(100, new FakePost(100, "big1987"));

    var story = await Read(Topic(status, "Big", 100));

    story.Metadata.Author.Should().Be("big1987");
    story.Metadata.AuthorSlugs.Should().BeEmpty();
    if (status == StoryStatus.Complete)
      story.Markdown.Should().Contain("\nBy big1987\n");
    _log.ToString().Should().Contain("mbs5: byline 'Big' and username 'big1987' are unknown, using 'big1987'.")
        .And.NotContain("warning: unknown author");
  }

  [Fact]
  public async Task UnknownByline_EqualToTheUsername_GivesOnePlainWarning ()
  {
    Story(100, new FakePost(100, "Big"));

    (await Read(Topic(StoryStatus.InProgress, "big", 100))).Metadata.Author.Should().Be("Big");

    _log.ToString().Should().Contain("mbs5: warning: unknown author 'Big'.").And.NotContain("are unknown");
  }

  [Fact]
  public async Task UnknownByline_WithoutAReadableUsername_IsKept ()
  {
    Story(100, new FakePost(100, ""));

    var metadata = (await Read(Topic(StoryStatus.Complete, "Big", 100))).Metadata;

    metadata.Author.Should().Be("Big");
    _log.ToString().Should().Contain("unknown author 'Big'");
  }

  [Theory]
  [InlineData("Darth Michael")]
  [InlineData("Nan and Michael")]
  [InlineData("Nan and Other")]
  public async Task UnfinishedStory_WithAKnownByline_OrSeveralPeople_RequestsNoPage (string byline)
  {
    await Read(Topic(StoryStatus.InProgress, byline, 100));

    _board.Requests.Should().BeEmpty();
  }

  [Fact]
  public async Task UnfinishedStory_WithAByline_AndAnUnreadableFirstPart_IsStillExported ()
  {
    var metadata = (await Read(Topic(StoryStatus.InProgress, "Nan", 100, 200))).Metadata;

    (metadata.Author, metadata.PartCount).Should().Be(("Nan", 2));
    metadata.AuthorSlugs.Should().BeEmpty();
    _board.Requests.Should().ContainSingle();
    _log.ToString().Should().Contain("mbs5: the first part cannot be read").And.Contain("unknown author 'Nan'");
  }

  [Fact]
  public async Task UnfinishedStory_WithoutByline_AndAnUnreadableFirstPart_Fails ()
  {
    var read = () => Read(Topic(StoryStatus.InProgress, null, 100));

    await read.Should().ThrowAsync<BoardException>();
  }

  private static TocTopic Topic (StoryStatus status, string? author, params int[] posts) => Topic(status, author, "", posts);

  private static TocTopic Topic (StoryStatus status, string? author, string tocBody, params int[] posts)
  {
    var links = posts.Select((post, i) => new StoryLink(new Uri($"{c_topics}{post}#Post{post}"), $"Part {i + 1}")).ToArray();
    return new TocTopic(1, 5, "Title", author, status, links, [], [new TocPost(6, 1, 5, "Title", tocBody, null, null)]);
  }

  private void Story (int thread, params FakePost[] posts) => _board.Page(c_topics + thread, ThreadHtml.Page(thread, posts));

  private async Task<Story> Read (TocTopic topic)
  {
    var authors = new AuthorDirectory(
        new MemoryStream(Encoding.UTF8.GetBytes("""{ "michael": { "name": "Michael", "alias": ["Darth Michael"] } }""")));

    using var client = _board.CreateClient();
    return await new StoryReader(new StoryPartParser(client), authors, _log).ReadAsync(topic);
  }
}
