// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System.Globalization;
using System.Text.RegularExpressions;
using LCFanfic.StoryCollectors.lcficmbs.StoryParser;

namespace LCFanfic.StoryCollectors.lcficmbs.Console;

public record Options(
    string StateFile,
    string OutputFolder,
    string AuthorsFile,
    string RequestWhitelistKey,
    Rating Rating,
    DateTime? Since,
    int? Only,
    string? Username,
    string? Password)
{
  public const string Usage =
      "lcficmbs --state <file> --out <folder> --authors <authors.json> --request-whitelist-key <value>\n"
      + "         [--rating gfic|nfic] [--since <yyyy-MM-dd[THH:mm:ss]>] [--only mbs<n>]\n"
      + "         [--username <u> --password <p>]";

  private static readonly string[] s_names =
      ["--state", "--out", "--authors", "--request-whitelist-key", "--rating", "--since", "--only", "--username", "--password"];

  /// <exception cref="ArgumentException">The arguments are not valid. The message never contains a value.</exception>
  public static Options Parse (string[] args)
  {
    var values = new Dictionary<string, string>(StringComparer.Ordinal);
    for (var i = 0; i < args.Length; i += 2)
    {
      if (!s_names.Contains(args[i]))
      {
        // only an option name is echoed: anything else could be a secret
        var name = args[i].StartsWith("--", StringComparison.Ordinal) ? args[i].Split('=')[0] : $"at position {i + 1}";
        throw new ArgumentException($"Unknown argument {name}.");
      }

      if (i + 1 >= args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal))
        throw new ArgumentException($"Argument {args[i]} has no value.");

      if (!values.TryAdd(args[i], args[i + 1]))
        throw new ArgumentException($"Argument {args[i]} is given twice.");
    }

    string Required (string name) => values.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value)
        ? value
        : throw new ArgumentException($"Argument {name} is required.");

    var whitelistKey = Required("--request-whitelist-key");
    if (whitelistKey.Any(c => c is < ' ' or > '~'))
      throw new ArgumentException("Argument --request-whitelist-key must hold printable ASCII characters only.");

    var rating = values.GetValueOrDefault("--rating", "gfic").ToLowerInvariant() switch
    {
        "gfic" => Rating.GFic,
        "nfic" => Rating.NFic,
        _ => throw new ArgumentException("Argument --rating must be gfic or nfic.")
    };

    DateTime? since = null;
    if (values.TryGetValue("--since", out var sinceValue))
    {
      if (!DateTime.TryParseExact(
              sinceValue,
              ["yyyy-MM-dd", "yyyy-MM-dd'T'HH:mm:ss"],
              CultureInfo.InvariantCulture,
              DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
              out var parsed))
        throw new ArgumentException("Argument --since must be yyyy-MM-dd or yyyy-MM-ddTHH:mm:ss (UTC).");

      since = parsed;
    }

    int? only = null;
    if (values.TryGetValue("--only", out var onlyValue))
    {
      var match = Regex.Match(onlyValue, @"^mbs(\d{1,9})$");
      if (!match.Success)
        throw new ArgumentException("Argument --only must be mbs<n>.");

      only = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
    }

    var username = values.GetValueOrDefault("--username");
    var password = values.GetValueOrDefault("--password");
    if (rating == Rating.NFic)
    {
      Required("--username");
      Required("--password");
    }

    return new Options(Required("--state"), Required("--out"), Required("--authors"), whitelistKey, rating, since, only, username, password);
  }

  // the record's default would print the secrets
  public override string ToString () => nameof(Options);
}
