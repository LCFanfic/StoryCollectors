// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System.Text;
using System.Text.Json;

namespace LCFanfic.StoryCollectors.lcficmbs.StoryParser.Tests;

public class TocJsonParserTest
{
  private const string c_topics = "https://www.lcficmbs.com/ubb/ubbthreads.php/topics/";

  private readonly TocJsonParser _parser = new();

  [Theory]
  [InlineData("Story by A (Complete)", StoryStatus.Complete)]
  [InlineData("Story by A (cOmplete)", StoryStatus.Complete)]
  [InlineData("Story by A (Completed)", StoryStatus.Complete)]
  [InlineData("Story by A [Complete]", StoryStatus.Complete)]
  [InlineData("Story by A (Complete!)", StoryStatus.Complete)]
  [InlineData("Story by A (complete??)", StoryStatus.Complete)]
  [InlineData("Story by A (Complete Vignette)", StoryStatus.Complete)]
  [InlineData("Story by A (complete))", StoryStatus.Complete)]
  [InlineData("Story by A - Completed", StoryStatus.Complete)]
  [InlineData("Story Complete", StoryStatus.Complete)]
  [InlineData("Story 1/1 (Challenge #6)", StoryStatus.Complete)]
  [InlineData("Story by A (1/1)", StoryStatus.Complete)]
  [InlineData("Story by A (WIP)", StoryStatus.InProgress)]
  [InlineData("Story by A (WIP??)", StoryStatus.InProgress)]
  [InlineData("Story by A (Incomplete)", StoryStatus.InProgress)]
  [InlineData("Story by A [In progress]", StoryStatus.InProgress)]
  [InlineData("Story by A", StoryStatus.Unknown)]
  [InlineData("Story 1/10", StoryStatus.Unknown)]
  [InlineData("Story 01/1/2005", StoryStatus.Unknown)]
  [InlineData("Story WIP", StoryStatus.Unknown)]
  [InlineData("Incomplete Assignment", StoryStatus.Unknown)]
  [InlineData("Proof (series of vignettes)", StoryStatus.Unknown)]
  public void Status_IsReadFromSubject (string subject, StoryStatus expected)
  {
    Parse(subject, "").Status.Should().Be(expected);
  }

  [Theory]
  [InlineData("Story 1/1 (Challenge #6)", "Story (Challenge #6)", null)]
  [InlineData("Story (1/1) by A", "Story", "A")]
  [InlineData("Story, 1/1", "Story", null)]
  [InlineData("Story (Part 3 of a trilogy 1/1) by A (Complete)", "Story (Part 3 of a trilogy 1/1)", "A")]
  public void OnlyPart_IsNotPartOfTheTitle (string subject, string title, string? author)
  {
    var topic = Parse(subject, "");

    (topic.Title, topic.Author, topic.Status).Should().Be((title, author, StoryStatus.Complete));
  }

  [Theory]
  [InlineData("Complete Vignette", StoryStatus.Complete)]
  [InlineData("The complete story", StoryStatus.Complete)]
  [InlineData("Completed Story", StoryStatus.Complete)]
  [InlineData("Part 1", StoryStatus.Unknown)]
  [InlineData("Incomplete", StoryStatus.Unknown)]
  public void Status_WithoutTag_IsInferredFromTheOnlyStoryLink (string label, StoryStatus expected)
  {
    Parse("Story by A", $"[url={c_topics}1]{label}[/url] [url={c_topics}2]Comments[/url]").Status.Should().Be(expected);
  }

  [Fact]
  public void Status_WithoutTag_AndSeveralStoryLinks_IsUnknown ()
  {
    Parse("Story by A", $"[url={c_topics}1]Complete Story[/url] [url={c_topics}2]Part 2[/url]").Status.Should().Be(StoryStatus.Unknown);
  }

  [Fact]
  public void Status_SubjectTagWinsOverLinkLabel ()
  {
    Parse("Story by A (WIP)", $"[url={c_topics}1]Complete so far[/url]").Status.Should().Be(StoryStatus.InProgress);
  }

  [Theory]
  [InlineData("Story (Series)")]
  [InlineData("The Mission Series (series TOC) by cuidadora")]
  [InlineData("Series TOC: Wishes Series by SuperBek (Complete)")]
  [InlineData("Series: Story by A (Complete)")]
  public void Series_IsSkipped (string subject)
  {
    _parser.GetTopics(_parser.Read(CreateJson(new Post(subject, ""))), forumId: 6).Should().BeEmpty();
  }

  [Theory]
  [InlineData("New Year&#039;s Season 2 by Carrie Rene (Complete)", "New Year's Season 2", "Carrie Rene")]
  [InlineData("Lois &amp; Clark by A &amp; B", "Lois & Clark", "A & B")]
  [InlineData("Playing by Heart by AnnieM (Complete)", "Playing by Heart", "AnnieM")]
  [InlineData("TOC: On the Other Hand by CarolM", "On the Other Hand", "CarolM")]
  [InlineData("Trading Places TOC by Mr_d8a", "Trading Places", "Mr_d8a")]
  [InlineData("24 Hours by Wendy Richards - ToC", "24 Hours", "Wendy Richards")]
  [InlineData("First Venture -- TOC", "First Venture", null)]
  [InlineData("Cloud Nine by Tic and Toc", "Cloud Nine", "Tic and Toc")]
  [InlineData("Slow News Day - Complete", "Slow News Day", null)]
  [InlineData("Ficathon: Beyond Closed Doors (for Ksarasara)", "Ficathon: Beyond Closed Doors (for Ksarasara)", null)]
  [InlineData("Strangers In A Strange Land (Complete) (LST Sequel)", "Strangers In A Strange Land (LST Sequel)", null)]
  public void TitleAndAuthor_AreReadFromSubject (string subject, string title, string? author)
  {
    var topic = Parse(subject, "");

    (topic.Title, topic.Author).Should().Be((title, author));
  }

  [Theory]
  [InlineData("The Woods (Complete) By VirginiaR.", "The Woods By VirginiaR.", "The Woods", "VirginiaR.")]
  [InlineData("Volume 5  By KenJ (Complete)", "Volume 5 By KenJ", "Volume 5", "KenJ")]
  [InlineData("Dead By The Deadline (Complete)", "Dead By The Deadline", "Dead", "The Deadline")]
  public void CapitalBy_IsOnlyOffered_AndTheTitleStaysWhole (string subject, string title, string shortTitle, string author)
  {
    var topic = Parse(subject, "");

    (topic.Title, topic.Author, topic.Status).Should().Be((title, null, StoryStatus.Complete));
    topic.CapitalByline.Should().Be(new CapitalByline(shortTitle, author));
  }

  [Fact]
  public void CapitalBy_IsNotOffered_BesideALowerCaseByline ()
  {
    Parse("Stand By Me by Ann", "").CapitalByline.Should().BeNull();
  }

  [Theory]
  [InlineData("http://www.lcficmbs.com/ubb/ultimatebb.php?ubb=get_topic;f=3;t=000767", "https://www.lcficmbs.com/ubb/ultimatebb.php?ubb=get_topic;f=3;t=000767")]
  [InlineData("http://lcficmbs.com/ubb/ubbthreads.php/ubb/showflat/Number/12/", "https://www.lcficmbs.com/ubb/ubbthreads.php/ubb/showflat/Number/12/")]
  [InlineData("\"https://www.lcficmbs.com/ubb/ubbthreads.php/topics/1#Post2\"", "https://www.lcficmbs.com/ubb/ubbthreads.php/topics/1#Post2")]
  public void Links_AreNormalizedToHttpsAndWww (string target, string expected)
  {
    Parse("Story", $"[URL={target}]Part 1[/URL]").Links.Should().Equal(new StoryLink(new Uri(expected), "Part 1"));
  }

  [Theory]
  [InlineData("Comments")]
  [InlineData("comments for part")]
  [InlineData(" FDK ")]
  [InlineData("fdk for story")]
  [InlineData("Feedback")]
  [InlineData("feedback for vignette")]
  [InlineData("Story comments")]
  [InlineData("Story fdk")]
  [InlineData("Vignette feedback")]
  [InlineData("[b]Comments[/b]")]
  public void Links_ToCommentThreads_AreDropped (string label)
  {
    Parse("Story", $"[url={c_topics}1]{label}[/url]").Links.Should().BeEmpty();
  }

  [Theory]
  [InlineData("Part 12")]
  [InlineData("Some Text")]
  [InlineData("Some text and Comments")]
  [InlineData("Some text and comments for story")]
  [InlineData("Some text and Feedback")]
  [InlineData("Some text and FDK")]
  public void Links_ToStories_AreKept (string label)
  {
    Parse("Story", $"[url={c_topics}1]{label}[/url]").Links.Should().ContainSingle().Which.Label.Should().Be(label);
  }

  [Fact]
  public void Links_LabelsAreDecodedAndStrippedOfNestedTags ()
  {
    Parse("Story", $"[url={c_topics}1][b][i]Lois &amp; Clark[/i][/b][/url]").Links.Single().Label.Should().Be("Lois & Clark");
  }

  [Fact]
  public void Links_ToOtherHosts_Duplicates_AndMalformedTargets_AreNotKept ()
  {
    var topic = Parse(
        "Story",
        $"[url=http://www.zoomway.net/x]Part 0[/url][url={c_topics}1]Part 1[/url][url=http://lcficmbs.com/ubb/ubbthreads.php/topics/1]Again[/url]"
        + "[url=the URL of your story part]Part 2[/url]");

    topic.Links.Should().ContainSingle().Which.Label.Should().Be("Part 1");
    topic.DroppedLinks.Select(l => l.Target).Should().Equal("http://www.zoomway.net/x", "the URL of your story part");
  }

  [Theory]
  [InlineData("Part 3", true)]
  [InlineData("parts 1-3", true)]
  [InlineData("CHAPTER 8", true)]
  [InlineData("Part  Three", true)]
  [InlineData("Part Twenty-One", true)]
  [InlineData("Archive Version", false)]
  [InlineData("Part of the Series", false)]
  [InlineData("Another Story", false)]
  public void DroppedLink_LabelledAsChapter_IsAMissingChapter (string label, bool isMissingChapter)
  {
    var topic = Parse("Story", $"[url=http://http://www.lcficmbs.com/ubb/ubbthreads.php/topics/1]{label}[/url]");

    topic.DroppedLinks.Single().IsChapter.Should().Be(isMissingChapter);
  }

  [Fact]
  public void DroppedCommentLink_IsNotReported ()
  {
    Parse("Story", "[url=http://www.zoomway.net/x]Part 1 Comments[/url] [url=nonsense]FDK[/url]").DroppedLinks.Should().BeEmpty();
  }

  [Fact]
  public void Topic_WithSeveralPosts_IsKeyedByLowestPostId_AndCollectsLinksInPostOrder ()
  {
    var json = CreateJson(
        new Post("Story", $"[url={c_topics}2]Part 2[/url]", PostId: 20),
        new Post("Story", $"[url={c_topics}1]Part 1[/url]", PostId: 10));

    var topic = _parser.GetTopics(_parser.Read(json), forumId: 6).Single();

    topic.ThreadNumber.Should().Be(10);
    topic.Links.Select(l => l.Label).Should().Equal("Part 1", "Part 2");
  }

  [Fact]
  public void Topics_OfAnotherForum_AreNotReturned ()
  {
    _parser.GetTopics(_parser.Read(CreateJson(new Post("Story", "", ForumId: 7))), forumId: 6).Should().BeEmpty();
  }

  [Fact]
  public void EditTime_WithoutARecordedEdit_IsNull ()
  {
    var file = _parser.Read(CreateJson(new Post("Story", "", Edited: null)));

    file.Posts.Single().LastEdited.Should().BeNull();
  }

  [Theory]
  [InlineData("posted_timetamp", "last_edited_timestamp")]
  [InlineData("posted_timestamp", "last_edited_timetamp")]
  public void Read_WithOldFieldSpelling_Throws (string posted, string edited)
  {
    var json = $$"""
        {"timestamp":"2026-12-25T08:40:02Z","toc-entries":[{"forum_id":6,"topic_id":1,"post_id":1,"topic_subject":"s","post_body":"b",
        "{{posted}}":"2026-01-01T00:00:00Z","{{edited}}":null}]}
        """;

    var read = () => _parser.Read(new MemoryStream(Encoding.UTF8.GetBytes(json)));

    read.Should().Throw<InvalidDataException>();
  }

  [Fact]
  public void SampleExport_IsParsed ()
  {
    using var json = Resources.GetTocEntriesSample();

    var topics = _parser.GetTopics(_parser.Read(json), forumId: 6);

    topics.Select(t => (t.ThreadNumber, t.Title, t.Author, t.Status, t.Links.Count)).Should().Equal(
        (10, "Lorem Ipsum", "Author_One", StoryStatus.Complete, 1),
        (20, "Dolor Sit Amet", "Author Two", StoryStatus.Complete, 3),
        (30, "Consectetur & Elit", "Author Three", StoryStatus.InProgress, 2));
  }

  private record Post(string Subject, string Body, int PostId = 1, int ForumId = 6, string? Edited = null);

  private TocTopic Parse (string subject, string body) => _parser.GetTopics(_parser.Read(CreateJson(new Post(subject, body))), forumId: 6).Single();

  private static Stream CreateJson (params Post[] posts)
  {
    var file = new Dictionary<string, object>
               {
                   ["timestamp"] = "2026-12-25T08:40:02Z",
                   ["toc-entries"] = posts.Select(
                       p => new Dictionary<string, object?>
                            {
                                ["forum_id"] = p.ForumId,
                                ["topic_id"] = 1,
                                ["post_id"] = p.PostId,
                                ["topic_subject"] = p.Subject,
                                ["post_body"] = p.Body,
                                ["posted_timestamp"] = "2026-01-01T00:00:00Z",
                                ["last_edited_timestamp"] = p.Edited
                            })
               };

    return new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(file));
  }

  [Fact]
  public void Read_ReturnsTheTimestampAndEveryField ()
  {
    var file = _parser.Read(CreateJson(new Post("Subject", "Body", PostId: 7, ForumId: 7, Edited: "2026-02-03T04:05:06Z")));

    file.Timestamp.Should().Be(new DateTimeOffset(2026, 12, 25, 8, 40, 2, TimeSpan.Zero));
    file.Posts.Should().Equal(
        new TocPost(7, 1, 7, "Subject", "Body", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 2, 3, 4, 5, 6, TimeSpan.Zero)));
  }

  [Theory]
  [InlineData("forum_id")]
  [InlineData("topic_id")]
  [InlineData("post_id")]
  [InlineData("topic_subject")]
  [InlineData("post_body")]
  [InlineData("posted_timestamp")]
  [InlineData("last_edited_timestamp")]
  public void Read_WithAMissingField_NamesIt (string field)
  {
    var entry = new Dictionary<string, object?>
                {
                    ["forum_id"] = 6, ["topic_id"] = 1, ["post_id"] = 1, ["topic_subject"] = "s", ["post_body"] = "b",
                    ["posted_timestamp"] = null, ["last_edited_timestamp"] = null
                };
    entry.Remove(field);
    var json = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object> { ["timestamp"] = "2026-01-01T00:00:00Z", ["toc-entries"] = new[] { entry } });

    var read = () => _parser.Read(new MemoryStream(json));

    read.Should().Throw<InvalidDataException>().WithMessage($"*'{field}'*");
  }

  [Fact]
  public void Read_WithABrokenEntry_TellsWhichOne ()
  {
    const string json = """
        {"timestamp":"2026-01-01T00:00:00Z","toc-entries":[
        {"forum_id":6,"topic_id":1,"post_id":10,"topic_subject":"Good","post_body":"b","posted_timestamp":null,"last_edited_timestamp":null},
        {"forum_id":6,"topic_id":2,"post_id":20,"topic_subject":"Bad","post_body":"long text","posted_timestamp":"yesterday","last_edited_timestamp":null}]}
        """;

    var read = () => _parser.Read(new MemoryStream(Encoding.UTF8.GetBytes(json)));

    read.Should().Throw<InvalidDataException>().WithMessage("*index 1*topic_id: 2, post_id: 20, topic_subject: Bad*").Which.Message.Should().NotContain("long text");
  }

  [Theory]
  [InlineData("series toc: A Series")]
  [InlineData("A Series [Series]")]
  public void Series_IsSkipped_WhateverTheCaseOrBrackets (string subject)
  {
    _parser.GetTopics(_parser.Read(CreateJson(new Post(subject, ""))), forumId: 6).Should().BeEmpty();
  }
}
