// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace LCFanfic.StoryCollectors.ArchiveOfOurOwn.Console;

public static class Program
{
  public static int Main (string[] args)
  {
    using var handler = new HttpClientHandler();
    using var httpClient = new HttpClient(handler);
    httpClient.DefaultRequestHeaders.Add("User-Agent", "curl/8.16.0");

    return Run(args, httpClient, DateTime.Today, System.Console.Out);
  }

  /// <summary>Arguments: [output path] [collection year]. Returns the exit code.</summary>
  public static int Run (string[] args, HttpClient httpClient, DateTime today, TextWriter logOutput)
  {
    var outputPath = args.Length > 0 ? args[0] : "stories.json";

    const int monthApril = 4;
    var previousYear = today.Year - 1;
    var currentYear = today.Year;
    var collectionYear = today.Month <= monthApril ? previousYear : currentYear;
    if (args.Length > 1 && !int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out collectionYear))
    {
      logOutput.WriteLine($"'{args[1]}' is not a year. Usage: ao3 [output path] [collection year]");
      return 1;
    }

    try
    {
      var storyReader = new StoryReader(logOutput, httpClient);
      var storyMetadata = storyReader.ReadStoriesFromCollection(collectionYear);

      var jsonSerializerOptions = new JsonSerializerOptions(JsonSerializerOptions.Default);
      jsonSerializerOptions.WriteIndented = true;
      jsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
      var json = JsonSerializer.SerializeToUtf8Bytes(storyMetadata, jsonSerializerOptions);
      File.WriteAllBytes(outputPath, json);
      return 0;
    }
    catch (Exception ex)
    {
      logOutput.WriteLine(ex.Message);
      logOutput.WriteLine("No export written.");
      return 1;
    }
  }
}
