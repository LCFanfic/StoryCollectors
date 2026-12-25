// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LCFanfic.StoryCollectors.lcficmbs.StoryParser;

namespace LCFanfic.StoryCollectors.lcficmbs.Console;

/// <param name="Topics">The topics to process.</param>
/// <param name="UncheckableCount">
/// On a first run: topics older than the start date without a recorded edit time, which may have changed unnoticed.
/// </param>
public record ChangeSet(IReadOnlyList<TocTopic> Topics, int UncheckableCount);

/// <summary>What the last run has seen. Times are UTC.</summary>
public record CollectorState(Rating Rating, DateTime LastEdited, Dictionary<string, string> Fingerprints, int[] Pending)
{
  private static readonly JsonSerializerOptions s_jsonOptions = new(JsonSerializerDefaults.Web)
                                                                {
                                                                    WriteIndented = true,
                                                                    Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
                                                                };

  /// <returns><see langword="null" /> when there is no state file yet.</returns>
  /// <exception cref="InvalidDataException">The file is damaged or belongs to the other rating.</exception>
  public static CollectorState? Load (string path, Rating rating)
  {
    if (!File.Exists(path))
      return null;

    CollectorState? state;
    try
    {
      state = JsonSerializer.Deserialize<CollectorState>(File.ReadAllBytes(path), s_jsonOptions);
    }
    catch (JsonException e)
    {
      throw new InvalidDataException($"The state file '{path}' is damaged: {e.Message}");
    }

    if (state?.Fingerprints == null || state.Pending == null || state.LastEdited == default)
      throw new InvalidDataException($"The state file '{path}' is incomplete.");

    if (state.Rating != rating)
      throw new InvalidDataException($"The state file '{path}' belongs to rating {state.Rating}, not {rating}.");

    return state;
  }

  /// <summary>Replaces the file in one step, so an interrupted run leaves the old state.</summary>
  public void Save (string path)
  {
    var fullPath = Path.GetFullPath(path);
    Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
    var temporaryPath = fullPath + ".tmp";
    File.WriteAllBytes(temporaryPath, JsonSerializer.SerializeToUtf8Bytes(this, s_jsonOptions));
    File.Move(temporaryPath, fullPath, overwrite: true);
  }

  /// <param name="state">The state of the last run, <see langword="null" /> on a first run.</param>
  /// <param name="since">Required on a first run; otherwise overrides the stored date.</param>
  public static ChangeSet FindChanges (IReadOnlyList<TocTopic> topics, CollectorState? state, DateTime? since)
  {
    var threshold = since ?? state?.LastEdited ?? throw new ArgumentException("A first run needs a start date.");

    var changed = new List<TocTopic>();
    var uncheckableCount = 0;
    foreach (var topic in topics)
    {
      var isNewer = topic.Posts.Any(post => post.Posted?.UtcDateTime > threshold || post.LastEdited?.UtcDateTime > threshold);
      var isDifferent = state != null
                        && (!state.Fingerprints.TryGetValue(GetKey(topic), out var fingerprint) || fingerprint != GetFingerprint(topic));
      var isPending = state != null && state.Pending.Contains(topic.TopicId);

      if (isNewer || isDifferent || isPending)
        changed.Add(topic);
      else if (state == null && topic.Posts.All(post => post.LastEdited == null))
        uncheckableCount++;
    }

    return new ChangeSet(changed, uncheckableCount);
  }

  /// <summary>The state after a run over <paramref name="file" />.</summary>
  public static CollectorState Create (
      Rating rating,
      TocFile file,
      IReadOnlyList<TocTopic> topics,
      IEnumerable<int> failedTopicIds,
      DateTime fallbackLastEdited)
  {
    var lastEdited = file.Posts
        .SelectMany(post => new[] { post.Posted, post.LastEdited })
        .Max()?.UtcDateTime ?? fallbackLastEdited;

    return new CollectorState(
        rating,
        lastEdited,
        topics.ToDictionary(GetKey, GetFingerprint),
        failedTopicIds.Order().ToArray());
  }

  public static string GetFingerprint (TocTopic topic)
  {
    var content = new StringBuilder();
    foreach (var post in topic.Posts.OrderBy(post => post.PostId))
    {
      // lengths keep text from moving unnoticed between subject and body
      content.Append(post.PostId).Append(';')
          .Append(post.Subject.Length).Append(':').Append(post.Subject)
          .Append(post.Body.Length).Append(':').Append(post.Body);
    }

    return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content.ToString()))).ToLowerInvariant();
  }

  private static string GetKey (TocTopic topic) => topic.TopicId.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
