// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System.Net;
using System.Text.Json;
using LCFanfic.StoryCollectors.lcficmbs.StoryParser;
using LCFanfic.StoryCollectors.lcficmbs.StoryParser.Tests;

namespace LCFanfic.StoryCollectors.lcficmbs.Console.Tests;

public sealed class ProgramTest : IDisposable
{
  private const string c_topics = "https://www.lcficmbs.com/ubb/ubbthreads.php/topics/";

  private readonly string _folder = Directory.CreateTempSubdirectory().FullName;
  private readonly StringWriter _log = new();
  private FakeBoard _board = new();

  private string Out => Path.Combine(_folder, "out");

  private string StateFile => Path.Combine(_folder, "state.json");

  public ProgramTest ()
  {
    File.WriteAllText(Path.Combine(_folder, "authors.json"), """{ "author": { "name": "The Author", "email": "a@example.org" } }""");
  }

  public void Dispose () => Directory.Delete(_folder, recursive: true);

  [Fact]
  public async Task Run_ExportsCompletedAndUnfinishedStories ()
  {
    Toc((1, "Done by Author (Complete)", Link(100, "Part 1") + Link(200, "Part 2")), (2, "Open by Nobody (WIP)", Link(300, "Part 1")));
    Story(100, new FakePost(100, Body: "Summary: short.<br>one"));
    Story(200, new FakePost(200, Body: "two", Date: "12/24/22"));

    (await Run("--since", "2025-01-01")).Should().Be(0);

    var stories = Export().GetProperty("stories").EnumerateArray().ToDictionary(s => s.GetProperty("key").GetString()!);
    var done = stories["mbs10"];
    done.GetProperty("status").GetString().Should().Be("Complete");
    done.GetProperty("completionDate").GetString().Should().Be("2022-12-24");
    done.GetProperty("partCount").GetInt32().Should().Be(2);
    done.GetProperty("authorSlugs")[0].GetString().Should().Be("author");
    done.GetProperty("summary").GetString().Should().Be("short.");
    done.GetProperty("markdownFile").GetString().Should().Be("mbs10 - Done.md");

    var open = stories["mbs20"];
    open.GetProperty("status").GetString().Should().Be("InProgress");
    open.GetProperty("wordCount").ValueKind.Should().Be(JsonValueKind.Null);
    open.GetProperty("authorSlugs").GetArrayLength().Should().Be(0);

    File.ReadAllText(Path.Combine(Out, "mbs10 - Done.md")).Should().Contain("By The Author <a@example.org>").And.Contain("## Part 2");
  }

  [Fact]
  public async Task FailedPart_GivesNoOutput_AndIsRetriedByTheNextRun ()
  {
    Toc((1, "Done by Author (Complete)", Link(100, "Part 1") + Link(200, "Part 2")));
    Story(100, new FakePost(100));

    (await Run("--since", "2025-01-01")).Should().Be(1);

    Directory.GetFiles(Out).Should().BeEmpty();
    CollectorState.Load(StateFile, Rating.GFic)!.Pending.Should().Equal(1);

    Toc((1, "Done by Author (Complete)", Link(100, "Part 1") + Link(200, "Part 2")));
    Story(100, new FakePost(100));
    Story(200, new FakePost(200));

    (await Run()).Should().Be(0);
    File.Exists(Path.Combine(Out, "mbs10 - Done.md")).Should().BeTrue();
    CollectorState.Load(StateFile, Rating.GFic)!.Pending.Should().BeEmpty();
  }

  [Fact]
  public async Task SecondRun_ProcessesNothing_AndWritesNoExport ()
  {
    Toc((1, "Open by Author (WIP)", Link(100, "Part 1")));
    await Run("--since", "2025-01-01");
    var files = Directory.GetFiles(Out);

    (await Run()).Should().Be(0);

    Directory.GetFiles(Out).Should().Equal(files);
  }

  [Fact]
  public async Task WithoutByline_TheAuthorIsReadFromTheFirstStoryPage ()
  {
    Toc((1, "Open (WIP)", Link(100, "Part 1") + Link(200, "Part 2")));
    Story(100, new FakePost(100));

    (await Run("--since", "2025-01-01")).Should().Be(0);

    Export().GetProperty("stories")[0].GetProperty("author").GetString().Should().Be("Author");
  }

  [Fact]
  public async Task CommentPage_IsSkipped_AndNotCounted ()
  {
    Toc((1, "Done by Author (Complete)", Link(100, "Part 1") + Link(200, "Thoughts")));
    Story(100, new FakePost(100));
    _board.Page(c_topics + "200", ThreadHtml.Page(200, [new FakePost(200)], title: "FDK: Done"));

    await Run("--since", "2025-01-01");

    Export().GetProperty("stories")[0].GetProperty("partCount").GetInt32().Should().Be(1);
  }

  [Fact]
  public async Task CompletedStoryWithoutLinks_NeedsALongFirstPost ()
  {
    Toc((1, "Long by Author (Complete)", ""), (2, "Short by Author (Complete)", ""));
    _board.Page(c_topics + "10", ThreadHtml.Page(10, [new FakePost(10, "Moderator", ThreadHtml.LongText)], forum: 6));
    _board.Page(c_topics + "20", ThreadHtml.Page(20, [new FakePost(20, "Moderator")], forum: 6));

    (await Run("--since", "2025-01-01")).Should().Be(1);

    var story = Export().GetProperty("stories").EnumerateArray().Single();
    story.GetProperty("key").GetString().Should().Be("mbs10");
    story.GetProperty("partCount").GetInt32().Should().Be(0);
  }

  [Fact]
  public async Task Only_ProcessesOneStory_AndWritesNoState ()
  {
    Toc((1, "One by Author (WIP)", ""), (2, "Two by Author (WIP)", ""));

    (await Run("--only", "mbs20")).Should().Be(0);

    Export().GetProperty("stories").EnumerateArray().Single().GetProperty("key").GetString().Should().Be("mbs20");
    File.Exists(StateFile).Should().BeFalse();
  }

  [Theory]
  [InlineData("Part 2")]
  [InlineData("Archive Version")]
  public async Task CompletedStory_WithADroppedLink_FailsOnlyForAChapter (string label)
  {
    Toc((1, "Done by Author (Complete)", Link(100, "Part 1") + $"[url=http://{c_topics}200]{label}[/url]"));
    Story(100, new FakePost(100));
    var isChapter = label == "Part 2";

    (await Run("--since", "2025-01-01")).Should().Be(isChapter ? 1 : 0);

    File.Exists(Path.Combine(Out, "mbs10 - Done.md")).Should().Be(!isChapter);
    CollectorState.Load(StateFile, Rating.GFic)!.Pending.Should().HaveCount(isChapter ? 1 : 0);
    _log.ToString().Should().Contain($"http://{c_topics}200");
  }

  [Fact]
  public async Task UnfinishedStory_CountsAMissingChapter ()
  {
    Toc((1, "Open by Author (WIP)", Link(100, "Part 1") + "[url=http://www.zoomway.net/x]Part 2[/url]"));

    (await Run("--since", "2025-01-01")).Should().Be(0);

    Export().GetProperty("stories")[0].GetProperty("partCount").GetInt32().Should().Be(2);
  }

  [Theory]
  [InlineData("Part 2", 1)]
  [InlineData("Another tale", 0)]
  public async Task PageOutsideOfTheFanficForums_FailsACompletedStoryOnlyForAChapter (string label, int exitCode)
  {
    Toc((1, "Done by Author (Complete)", Link(100, "Part 1") + Link(200, label)));
    Story(100, new FakePost(100));
    _board.Page(c_topics + "200", ThreadHtml.Page(200, [new FakePost(200)], forum: 9));

    (await Run("--since", "2025-01-01")).Should().Be(exitCode);

    if (exitCode == 0)
      Export().GetProperty("stories")[0].GetProperty("partCount").GetInt32().Should().Be(1);
    else
      Directory.GetFiles(Out).Should().BeEmpty();
  }

  [Theory]
  [InlineData("Alicia and Rivka", "", "Alicia and Rivka")]
  [InlineData("Somebody", "rivka", "Somebody")]
  public async Task Username_ReplacesOnlyABylineOfOnePerson (string byline, string slugs, string author)
  {
    File.WriteAllText(Path.Combine(_folder, "authors.json"), """{ "rivka": { "name": "Rivka" } }""");
    Toc((1, $"Story by {byline} (Complete)", Link(100, "Part 1")));
    Story(100, new FakePost(100, "Rivka"));

    await Run("--since", "2025-01-01");

    var story = Export().GetProperty("stories")[0];
    story.GetProperty("author").GetString().Should().Be(author);
    string.Join(",", story.GetProperty("authorSlugs").EnumerateArray().Select(s => s.GetString())).Should().Be(slugs);
    _log.ToString().Contains("unknown author").Should().Be(slugs.Length == 0);
  }

  [Theory]
  [InlineData("The Woods (Complete) By Rivka", "Somebody", "The Woods", "Rivka", "rivka")]
  [InlineData("Cook By Newbie (Complete)", "newbie", "Cook", "newbie", "")]
  [InlineData("Dead By The Deadline (Complete)", "Somebody", "Dead By The Deadline", "Somebody", "")]
  [InlineData("Home By Earthlight (WIP)", "Rivka", "Home By Earthlight", "Rivka", "rivka")]
  [InlineData("Cook By Newbie (WIP)", "Newbie", "Cook", "Newbie", "")]
  public async Task CapitalBy_IsABylineOnlyForAKnownNameOrTheWriter (string subject, string user, string title, string author, string slugs)
  {
    File.WriteAllText(Path.Combine(_folder, "authors.json"), """{ "rivka": { "name": "Rivka" } }""");
    Toc((1, subject, Link(100, "Part 1")));
    Story(100, new FakePost(100, user));

    await Run("--since", "2025-01-01");

    var story = Export().GetProperty("stories")[0];
    story.GetProperty("title").GetString().Should().Be(title);
    story.GetProperty("author").GetString().Should().Be(author);
    string.Join(",", story.GetProperty("authorSlugs").EnumerateArray().Select(s => s.GetString())).Should().Be(slugs);
    if (story.GetProperty("markdownFile").GetString() is { } file)
    {
      file.Should().Be($"mbs10 - {title}.md");
      File.ReadAllText(Path.Combine(Out, file)).Should().StartWith(title + "\n");
    }
  }

  [Fact]
  public async Task SeveralAuthors_NotAllKnown_KeepTheKnownEmail ()
  {
    Toc((1, "Story by The Author and Rivka (Complete)", Link(100, "Part 1")));
    Story(100, new FakePost(100, "Rivka"));

    await Run("--since", "2025-01-01");

    var story = Export().GetProperty("stories")[0];
    story.GetProperty("author").GetString().Should().Be("The Author and Rivka");
    story.GetProperty("authorSlugs").GetArrayLength().Should().Be(0);
    File.ReadAllText(Path.Combine(Out, "mbs10 - Story.md")).Should().Contain("\nBy The Author <a@example.org>, Rivka\n");
    _log.ToString().Should().Contain("unknown author 'Rivka'");
  }

  [Fact]
  public async Task FailedExportWrite_LeavesTheStateUnchanged ()
  {
    Toc((1, "Open by Author (WIP)", ""));
    await Run("--since", "2025-01-01");
    var state = File.ReadAllText(StateFile);
    Toc((1, "Open again by Author (WIP)", ""));

    foreach (var export in Directory.GetFiles(Out))
      File.Delete(export);

    // folders in the place of every export file name of the next minute
    for (var second = -1; second < 60; second++)
      Directory.CreateDirectory(Path.Combine(Out, $"mbs-export-{DateTime.UtcNow.AddSeconds(second):yyyyMMdd-HHmmss}.json"));

    (await Run()).Should().Be(2);

    File.ReadAllText(StateFile).Should().Be(state);
  }

  [Fact]
  public async Task Only_LeavesAnExistingStateUnchanged ()
  {
    Toc((1, "Open by Author (WIP)", ""));
    await Run("--since", "2025-01-01");
    var state = File.ReadAllText(StateFile);
    Toc((1, "Open again by Author (WIP)", ""), (2, "New by Author (WIP)", ""));
    foreach (var export in Directory.GetFiles(Out))
      File.Delete(export);

    (await Run("--only", "mbs20")).Should().Be(0);

    File.ReadAllText(StateFile).Should().Be(state);
  }

  [Fact]
  public async Task FirstRun_WithoutSince_IsFatal ()
  {
    (await Run()).Should().Be(2);

    _log.ToString().Should().Contain("--since");
    _board.Requests.Should().BeEmpty();
  }

  [Fact]
  public async Task OldFieldSpelling_IsFatal_AndWritesNoState ()
  {
    _board.Page(
        "https://www.lcficmbs.com/data/toc-entries.json",
        """{"timestamp":"2026-12-25T08:40:02Z","toc-entries":[{"forum_id":6,"topic_id":1,"post_id":1,"topic_subject":"s","post_body":"b","posted_timetamp":null,"last_edited_timetamp":null}]}""");

    (await Run("--since", "2025-01-01")).Should().Be(2);

    File.Exists(StateFile).Should().BeFalse();
    _log.ToString().Should().NotContain("test-key");
  }

  private static string Link (int post, string label) => $"[url={c_topics}{post}#Post{post}]{label}[/url] ";

  private void Story (int post, params FakePost[] posts) => _board.Page(c_topics + post, ThreadHtml.Page(post, posts));

  private void Toc (params (int Topic, string Subject, string Body)[] topics)
  {
    _board = new FakeBoard();
    _board.Page(
        "https://www.lcficmbs.com/data/toc-entries.json",
        JsonSerializer.Serialize(
            new Dictionary<string, object>
            {
                ["timestamp"] = "2026-12-25T08:40:02Z",
                ["toc-entries"] = topics.Select(
                    t => new Dictionary<string, object?>
                         {
                             ["forum_id"] = 6,
                             ["topic_id"] = t.Topic,
                             ["post_id"] = t.Topic * 10,
                             ["topic_subject"] = t.Subject,
                             ["post_body"] = t.Body,
                             ["posted_timestamp"] = "2026-01-01T00:00:00Z",
                             ["last_edited_timestamp"] = null
                         })
            }));
  }

  private async Task<int> Run (params string[] extra)
  {
    var options = Options.Parse(
        [
            "--state", StateFile,
            "--out", Out,
            "--authors", Path.Combine(_folder, "authors.json"),
            "--request-whitelist-key", "test-key",
            ..extra
        ]);

    using var client = _board.CreateClient(cookies: new CookieContainer());
    return await Program.RunAsync(options, client, _log);
  }

  private JsonElement Export () => JsonDocument.Parse(File.ReadAllBytes(Directory.GetFiles(Out, "mbs-export-*.json").Single())).RootElement;

  [Fact]
  public async Task Export_IsUtf8WithoutByteOrderMark_AndNamesTimeAndRating ()
  {
    Toc((1, "Open by Author (WIP)", ""));

    await Run("--since", "2025-01-01");

    var file = Directory.GetFiles(Out).Single();
    Path.GetFileName(file).Should().MatchRegex(@"^mbs-export-\d{8}-\d{6}\.json$");
    File.ReadAllBytes(file)[0].Should().Be((byte)'{');
    var export = Export();
    export.GetProperty("tocTimestamp").GetString().Should().Be("2026-12-25T08:40:02Z");
    export.GetProperty("rating").GetString().Should().Be("GFic");
  }

  [Fact]
  public async Task NFic_ReadsTheNFicForum ()
  {
    Toc((1, "Open by Author (WIP)", ""));

    await Run("--since", "2025-01-01", "--rating", "nfic", "--username", "u", "--password", "p");

    _log.ToString().Should().Contain("0 stories to process.");
    CollectorState.Load(StateFile, Rating.NFic).Should().NotBeNull();
  }

  [Fact]
  public async Task ChangedTitle_KeepsTheOldFile_AndSaysSo ()
  {
    Toc((1, "Done by Author (Complete)", Link(100, "Part 1")));
    Story(100, new FakePost(100));
    await Run("--since", "2025-01-01");
    foreach (var export in Directory.GetFiles(Out, "*.json"))
      File.Delete(export);
    Toc((1, "Renamed by Author (Complete)", Link(100, "Part 1")));
    Story(100, new FakePost(100));

    await Run();

    Directory.GetFiles(Out, "*.md").Select(Path.GetFileName).Should().BeEquivalentTo("mbs10 - Done.md", "mbs10 - Renamed.md");
    _log.ToString().Should().Contain("old file stays: mbs10 - Done.md");
  }

  [Fact]
  public async Task Only_UnknownStory_IsFatal ()
  {
    Toc((1, "Open by Author (WIP)", ""));

    (await Run("--only", "mbs999")).Should().Be(2);

    _log.ToString().Should().Contain("mbs999");
    Directory.Exists(Out).Should().BeFalse();
  }

  [Theory]
  [InlineData("toc")]
  [InlineData("json")]
  [InlineData("authors")]
  public async Task UnreadableInput_IsFatal_AndWritesNoState (string broken)
  {
    Toc((1, "Open by Author (WIP)", ""));
    if (broken == "authors")
      File.Delete(Path.Combine(_folder, "authors.json"));
    else
    {
      _board = new FakeBoard();
      if (broken == "json")
        _board.Page("https://www.lcficmbs.com/data/toc-entries.json", "<html>");
    }

    (await Run("--since", "2025-01-01")).Should().Be(2);

    File.Exists(StateFile).Should().BeFalse();
    _log.ToString().Should().NotBeEmpty().And.NotContain("test-key");
  }

  // Main talks to the real board, so these cases end before the first request. Should one not,
  // the request goes to a closed local port instead of the board.
  [Theory]
  [InlineData("Unknown argument at position 1.", "s3cret")]
  [InlineData("Argument --password is required.", "--request-whitelist-key", "s3cret", "--rating", "nfic", "--username", "u")]
  public async Task Main_UsageError_ShowsTheUsageWithoutValues (string message, params string[] args)
  {
    var (exitCode, output) = await RunMain(args);

    exitCode.Should().Be(2);
    output.Should().StartWith(message).And.Contain("--request-whitelist-key <value>").And.NotContain("s3cret");
  }

  [Fact]
  public async Task Main_FatalError_ReturnsItsExitCode_WithoutTheKey ()
  {
    File.WriteAllText(StateFile, "{");

    var (exitCode, output) = await RunMain(
        ["--state", StateFile, "--out", Out, "--authors", Path.Combine(_folder, "authors.json"), "--request-whitelist-key", "s3cret"]);

    exitCode.Should().Be(2);
    output.Should().Contain("damaged").And.NotContain("s3cret");
  }

  private static async Task<(int ExitCode, string Output)> RunMain (string[] args)
  {
    var originalOut = System.Console.Out;
    var originalProxy = HttpClient.DefaultProxy;
    var output = new StringWriter();
    try
    {
      System.Console.SetOut(output);
      HttpClient.DefaultProxy = new WebProxy("http://127.0.0.1:1");
      return (await Program.Main(args), output.ToString());
    }
    finally
    {
      System.Console.SetOut(originalOut);
      HttpClient.DefaultProxy = originalProxy;
    }
  }
}
