// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace LCFanfic.StoryCollectors.lcficmbs.StoryParser;

public record Author(string Slug, string Name, string? Email);

/// <summary>One person of a byline; <paramref name="Author" /> is <see langword="null" /> for an unknown one.</summary>
public record BylineName(string Name, Author? Author);

/// <summary>The authors of <c>authors.json</c>, found by slug, name or alias.</summary>
public class AuthorDirectory
{
  private static readonly Regex s_separatorRegex = new(@"\s+and\s+|\s+&\s+|\s+with\s+|[;/,]", RegexOptions.IgnoreCase | RegexOptions.Compiled);

  private static readonly Regex s_akaRegex = new(@"\baka\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

  // a null value marks a name owned by several authors
  private readonly Dictionary<string, Author?> _authorsByName = new(StringComparer.Ordinal);

  public AuthorDirectory (Stream json)
  {
    using var document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
    foreach (var property in document.RootElement.EnumerateObject())
    {
      var value = property.Value;
      var author = new Author(property.Name, GetString(value, "name") ?? property.Name, GetString(value, "email"));

      var names = new[] { property.Name, author.Name }.Concat(GetStrings(value, "alias")).Concat(GetStrings(value, "alias-hidden"));
      foreach (var key in names.Select(Normalize).Where(key => key.Length > 0))
      {
        if (!_authorsByName.TryGetValue(key, out var owner))
          _authorsByName.Add(key, author);
        else if (owner?.Slug != author.Slug)
          _authorsByName[key] = null;
      }
    }
  }

  /// <summary>The authors named by a byline, or <see langword="null" /> when not every one of them is known.</summary>
  public IReadOnlyList<Author>? Resolve (string? byline)
  {
    var names = ResolveEach(byline);
    return names.Count > 0 && names.All(n => n.Author != null) ? names.Select(n => n.Author!).ToArray() : null;
  }

  /// <summary>The people named by a byline in its order.</summary>
  public IReadOnlyList<BylineName> ResolveEach (string? byline)
  {
    if (string.IsNullOrWhiteSpace(byline))
      return [];

    var whole = Find(byline);
    if (whole != null)
      return [new BylineName(byline, whole)];

    var names = new List<BylineName>();
    foreach (var part in s_separatorRegex.Split(byline).Where(part => Normalize(part).Length > 0))
    {
      // "X aka Y" are two names of one person
      var found = s_akaRegex.Split(part).Prepend(part).Select(Find).OfType<Author>().Distinct().ToArray();
      var author = found.Length == 1 ? found[0] : null;
      if (author == null || names.All(n => n.Author != author))
        names.Add(new BylineName(part.Trim(), author));
    }

    return names;
  }

  public static bool NamesSeveralPeople (string byline) => s_separatorRegex.Split(byline).Count(part => Normalize(part).Length > 0) > 1;

  private Author? Find (string name) => _authorsByName.GetValueOrDefault(Normalize(name));

  private static string Normalize (string name)
  {
    var result = new StringBuilder();
    foreach (var c in name.Normalize(NormalizationForm.FormD).ToLowerInvariant())
    {
      if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && c is >= 'a' and <= 'z' or >= '0' and <= '9')
        result.Append(c);
    }

    return result.ToString();
  }

  private static string? GetString (JsonElement element, string name)
  {
    return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } text
        ? text
        : null;
  }

  private static IEnumerable<string> GetStrings (JsonElement element, string name)
  {
    if (!element.TryGetProperty(name, out var value))
      return [];

    return value.ValueKind switch
    {
        JsonValueKind.Array => value.EnumerateArray().Select(item => item.GetString() ?? "").ToArray(),
        JsonValueKind.String => [value.GetString()!],
        _ => []
    };
  }
}
