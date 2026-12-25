// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System.Text;
using System.Text.Json;
using LCFanfic.StoryCollectors.lcficmbs.StoryParser;

namespace LCFanfic.StoryCollectors.lcficmbs.Console.Tests;

public sealed class CollectorStateTest : IDisposable
{
  private static readonly DateTime s_lastEdited = new(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);

  private readonly string _folder = Directory.CreateTempSubdirectory().FullName;

  private record Post(
      string Body = "body",
      string Posted = "2026-01-01T00:00:00Z",
      string? Edited = null,
      string Subject = "Story",
      int TopicId = 1);

  public void Dispose () => Directory.Delete(_folder, recursive: true);

  [Theory]
  [InlineData("2026-07-01T00:00:00Z", null)]
  [InlineData("2026-01-01T00:00:00Z", "2026-07-01T00:00:00Z")]
  public void PostedOrEditedAfterLastRun_IsChanged (string posted, string? edited)
  {
    var state = StateOf(new Post());

    Changes(state, null, new Post(Posted: posted, Edited: edited)).Topics.Should().ContainSingle();
  }

  [Theory]
  [InlineData(null)]
  [InlineData("1969-12-31T18:00:00Z")]
  public void ChangedBody_WithoutEditTime_IsChanged (string? edited)
  {
    var state = StateOf(new Post());

    Changes(state, null, new Post(Body: "new body", Edited: edited)).Topics.Should().ContainSingle();
  }

  [Fact]
  public void EpochBecomingNull_WithSameBody_IsUnchanged ()
  {
    var state = StateOf(new Post(Edited: "1969-12-31T18:00:00Z"));

    Changes(state, null, new Post(Edited: null)).Topics.Should().BeEmpty();
  }

  [Fact]
  public void WipBecomingComplete_WithoutDate_IsChanged ()
  {
    var state = StateOf(new Post(Subject: "Story (WIP)"));

    Changes(state, null, new Post(Subject: "Story (Complete)")).Topics.Should().ContainSingle();
  }

  [Fact]
  public void SameContent_IsUnchanged ()
  {
    Changes(StateOf(new Post()), null, new Post()).Topics.Should().BeEmpty();
  }

  [Fact]
  public void NewTopic_IsChanged_EvenWhenOld ()
  {
    Changes(StateOf(new Post()), null, new Post(), new Post(TopicId: 2)).Topics.Select(t => t.TopicId).Should().Equal(2);
  }

  [Fact]
  public void PendingTopic_IsRetried ()
  {
    var state = StateOf(new Post()) with { Pending = [1] };

    Changes(state, null, new Post()).Topics.Should().ContainSingle();
  }

  [Fact]
  public void FirstRun_TakesOnlyNewerTopics_AndCountsUncheckableOnes ()
  {
    var changes = Changes(
        null,
        s_lastEdited,
        new Post(TopicId: 1),
        new Post(TopicId: 2, Edited: "2026-02-01T00:00:00Z"),
        new Post(TopicId: 3, Posted: "2026-07-01T00:00:00Z"));

    changes.Topics.Select(t => t.TopicId).Should().Equal(3);
    changes.UncheckableCount.Should().Be(1);
  }

  [Fact]
  public void Since_OverridesTheStoredDate ()
  {
    var state = StateOf(new Post());

    Changes(state, new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc), new Post()).Topics.Should().ContainSingle();
  }

  [Fact]
  public void Create_StoresHighestTime_AllFingerprints_AndFailedTopics ()
  {
    var (file, topics) = Parse(new Post(Edited: "2026-12-01T05:25:02Z"), new Post(TopicId: 2));

    var state = CollectorState.Create(Rating.GFic, file, topics, [2], s_lastEdited);

    state.LastEdited.Should().Be(new DateTime(2026, 12, 1, 5, 25, 2, DateTimeKind.Utc));
    state.Fingerprints.Keys.Should().BeEquivalentTo("1", "2");
    state.Pending.Should().Equal(2);
  }

  [Fact]
  public void SavedState_IsLoadedAgain ()
  {
    var path = Path.Combine(_folder, "state.json");
    var state = StateOf(new Post()) with { Pending = [7] };

    state.Save(path);
    state.Save(path);

    CollectorState.Load(path, Rating.GFic).Should().BeEquivalentTo(state);
    File.ReadAllText(path).Should().Contain("\"rating\": \"GFic\"").And.Contain("\"lastEdited\": \"2026-06-01T00:00:00Z\"");
    Directory.GetFiles(_folder).Should().Equal(path);
  }

  [Fact]
  public void Load_MissingFile_ReturnsNull ()
  {
    CollectorState.Load(Path.Combine(_folder, "none.json"), Rating.GFic).Should().BeNull();
  }

  [Fact]
  public void Load_OtherRating_Fails ()
  {
    var path = Path.Combine(_folder, "state.json");
    StateOf(new Post()).Save(path);

    var load = () => CollectorState.Load(path, Rating.NFic);

    load.Should().Throw<InvalidDataException>();
  }

  [Theory]
  [InlineData("{")]
  [InlineData("{}")]
  public void Load_DamagedFile_Fails (string content)
  {
    var path = Path.Combine(_folder, "state.json");
    File.WriteAllText(path, content);

    var load = () => CollectorState.Load(path, Rating.GFic);

    load.Should().Throw<InvalidDataException>();
  }

  private static CollectorState StateOf (params Post[] posts)
  {
    var (file, topics) = Parse(posts);
    return CollectorState.Create(Rating.GFic, file, topics, [], s_lastEdited) with { LastEdited = s_lastEdited };
  }

  private static ChangeSet Changes (CollectorState? state, DateTime? since, params Post[] posts)
  {
    return CollectorState.FindChanges(Parse(posts).Topics, state, since);
  }

  private static (TocFile File, TocTopic[] Topics) Parse (params Post[] posts)
  {
    var json = JsonSerializer.Serialize(
        new Dictionary<string, object>
        {
            ["timestamp"] = "2026-12-25T08:40:02Z",
            ["toc-entries"] = posts.Select(
                p => new Dictionary<string, object?>
                     {
                         ["forum_id"] = 6,
                         ["topic_id"] = p.TopicId,
                         ["post_id"] = p.TopicId * 10,
                         ["topic_subject"] = p.Subject,
                         ["post_body"] = p.Body,
                         ["posted_timestamp"] = p.Posted,
                         ["last_edited_timestamp"] = p.Edited
                     })
        });

    var parser = new TocJsonParser();
    var file = parser.Read(new MemoryStream(Encoding.UTF8.GetBytes(json)));
    return (file, parser.GetTopics(file, forumId: 6));
  }
}
