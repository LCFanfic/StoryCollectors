// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System.Net;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using LCFanfic.StoryCollectors.lcficmbs.StoryParser;

namespace LCFanfic.StoryCollectors.lcficmbs.Console;

public static class Program
{
  private const int c_success = 0;
  private const int c_storyFailed = 1;
  private const int c_fatal = 2;

  private static readonly Uri s_tocUrl = new($"https://{BoardUrl.Host}/data/toc-entries.json");

  private static readonly UTF8Encoding s_utf8 = new(encoderShouldEmitUTF8Identifier: false);

  private static readonly JsonSerializerOptions s_exportOptions = new(JsonSerializerDefaults.Web)
                                                                  {
                                                                      WriteIndented = true,
                                                                      Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                                                                      Converters = { new JsonStringEnumConverter() }
                                                                  };

  private record Export(DateTime TocTimestamp, Rating Rating, IReadOnlyList<StoryMetadata> Stories);

  public static async Task<int> Main (string[] args)
  {
    Options options;
    try
    {
      options = Options.Parse(args);
    }
    catch (ArgumentException e)
    {
      System.Console.WriteLine(e.Message);
      System.Console.WriteLine(Options.Usage);
      return c_fatal;
    }

    var cookies = new CookieContainer();
    if (options.Rating == Rating.NFic)
    {
      try
      {
        await new SessionCookieFactory().AddSessionCookiesAsync(cookies, options.Username!, options.Password!, options.RequestWhitelistKey);
      }
      catch (Exception e)
      {
        // the message of the browser automation can repeat what was typed or sent
        System.Console.WriteLine($"The login failed ({e.GetType().Name}).");
        return c_fatal;
      }
    }

    using var boardClient = BoardClient.Create(options.RequestWhitelistKey, cookies);
    return await RunAsync(options, boardClient, System.Console.Out);
  }

  public static async Task<int> RunAsync (Options options, BoardClient boardClient, TextWriter log)
  {
    try
    {
      return await CollectAsync(options, boardClient, log);
    }
    catch (Exception e) when (e is BoardException or InvalidDataException or JsonException or IOException or UnauthorizedAccessException
                                  or InvalidOperationException or FormatException)
    {
      log.WriteLine(e.Message);
      return c_fatal;
    }
  }

  private static async Task<int> CollectAsync (Options options, BoardClient boardClient, TextWriter log)
  {
    var state = CollectorState.Load(options.StateFile, options.Rating);
    if (state == null && options.Since == null && options.Only == null)
    {
      log.WriteLine("Argument --since is required when the state file does not exist.");
      return c_fatal;
    }

    AuthorDirectory authors;
    await using (var stream = File.OpenRead(options.AuthorsFile))
      authors = new AuthorDirectory(stream);

    var parser = new TocJsonParser();
    var toc = await boardClient.GetAsync(s_tocUrl);
    var file = parser.Read(new MemoryStream(s_utf8.GetBytes(toc.Content)));
    var topics = parser.GetTopics(file, options.Rating == Rating.GFic ? 6 : 7);

    IReadOnlyList<TocTopic> selected;
    if (options.Only != null)
    {
      selected = topics.Where(t => t.ThreadNumber == options.Only).ToArray();
      if (selected.Count == 0)
      {
        log.WriteLine($"There is no story mbs{options.Only} in the {options.Rating} TOC.");
        return c_fatal;
      }
    }
    else
    {
      var changes = CollectorState.FindChanges(topics, state, options.Since);
      selected = changes.Topics;
      if (state == null)
        log.WriteLine($"{changes.UncheckableCount} older topics have no edit time: changes of them since the start date stay unnoticed.");
    }

    log.WriteLine($"{selected.Count} stories to process.");
    Directory.CreateDirectory(options.OutputFolder);

    var reader = new StoryReader(new StoryPartParser(boardClient), authors, log);
    var stories = new List<StoryMetadata>();
    var failed = new List<int>();
    foreach (var topic in selected)
    {
      try
      {
        var story = await reader.ReadAsync(topic);
        if (story.Markdown != null)
          WriteMarkdown(options.OutputFolder, story, log);
        stories.Add(story.Metadata);
      }
      catch (Exception e)
      {
        log.WriteLine($"mbs{topic.ThreadNumber}: FAILED: {e.Message}");
        failed.Add(topic.TopicId);
      }
    }

    if (stories.Count > 0)
      WriteExport(options, new Export(file.Timestamp.UtcDateTime, options.Rating, stories), log);

    // last: an interrupted run can be repeated
    if (options.Only == null)
      CollectorState.Create(options.Rating, file, topics, failed, options.Since ?? state!.LastEdited).Save(options.StateFile);

    log.WriteLine($"{stories.Count} stories processed, {failed.Count} failed.");
    return failed.Count > 0 ? c_storyFailed : c_success;
  }

  private static void WriteMarkdown (string folder, Story story, TextWriter log)
  {
    var fileName = story.Metadata.MarkdownFile!;
    foreach (var old in Directory.GetFiles(folder, $"{story.Metadata.Key} - *.md"))
    {
      if (!Path.GetFileName(old).Equals(fileName, StringComparison.OrdinalIgnoreCase))
        log.WriteLine($"{story.Metadata.Key}: the title changed, the old file stays: {Path.GetFileName(old)}");
    }

    File.WriteAllText(Path.Combine(folder, fileName), story.Markdown, s_utf8);
  }

  private static void WriteExport (Options options, Export export, TextWriter log)
  {
    var path = Path.Combine(options.OutputFolder, $"mbs-export-{DateTime.UtcNow:yyyyMMdd-HHmmss}.json");

    // an export which was not imported yet is never overwritten
    using var stream = new FileStream(path, FileMode.CreateNew);
    JsonSerializer.Serialize(stream, export, s_exportOptions);
    log.WriteLine($"Export: {path}");
  }
}
