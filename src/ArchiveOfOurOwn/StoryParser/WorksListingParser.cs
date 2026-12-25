// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System;
using System.Globalization;
using System.Net;
using HtmlAgilityPack;

namespace LCFanfic.StoryCollectors.ArchiveOfOurOwn.StoryParser;

public class WorksListingParser
{
  private readonly Uri _baseUrl;
  private readonly int _collectionYear;

  public WorksListingParser (Uri baseUrl, int collectionYear)
  {
    _baseUrl = baseUrl;
    _collectionYear = collectionYear;
  }

  /// <summary>Parses one page of the listing.</summary>
  /// <exception cref="InvalidDataException">The page is not a listing of works, or a work cannot be read.</exception>
  public WorksListingPage GetPage (Stream html)
  {
    var doc = new HtmlDocument();
    doc.Load(html);

    // An error or "retry later" page has no works; accepting it would silently leave the export incomplete.
    var storyNodes = doc.DocumentNode.SelectNodes(".//li[@role='article']")
                     ?? throw new InvalidDataException("The page lists no works.");

    var hasNextPage = doc.DocumentNode.SelectSingleNode(".//ol[contains(@class, 'pagination')]//a[@rel='next']") != null;

    return new WorksListingPage(storyNodes.Select(ParseStoryNode).ToArray(), hasNextPage);
  }

  private StoryMetadata ParseStoryNode (HtmlNode node)
  {
    var basePath = _baseUrl.AbsolutePath;
    var storyLinkNode = SelectRequiredNode(node, $".//h4[@class='heading']/a[starts-with(@href, '{basePath}')]");

    var linkUrlBuilder = new UriBuilder("https", "archiveofourown.org");
    var postLinkHref = storyLinkNode.GetAttributeValue("href", "");
    if (postLinkHref.StartsWith(basePath, StringComparison.InvariantCultureIgnoreCase))
      postLinkHref = "/works/" + postLinkHref.Substring(basePath.Length);

    linkUrlBuilder.Path = postLinkHref;
    var storyUrl = linkUrlBuilder.Uri;
    var storyTitle = GetText(storyLinkNode);

    // Anonymous works have no author link.
    var storyAuthorNodes = node.SelectNodes(".//h4[@class='heading']/a[@rel='author']") ?? Enumerable.Empty<HtmlNode>();
    var storyAuthors = storyAuthorNodes.Select(GetText).ToArray();
    var storyAuthor = storyAuthors.Length > 0 ? string.Join(", ", storyAuthors) : "Anonymous";

    var storyDateNode = SelectRequiredNode(node, ".//p[@class='datetime']");
    DateTime storyDate = DateTime.ParseExact(storyDateNode.InnerText, "dd MMM yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None);

    var storyWordCountNode = SelectRequiredNode(node, ".//dd[@class='words']");
    var storyWordCount = Int32.Parse(storyWordCountNode.InnerText, NumberStyles.AllowThousands, CultureInfo.InvariantCulture);
    var storyLengthInBytes = (int) Math.Round(storyWordCount * 5.7, 0);

    var storySummary = GetSummary(node);

    var storyRatingNode = SelectRequiredNode(node, ".//ul[@class='required-tags']//span[contains(@class, 'rating')]");
    var storyRatingText = storyRatingNode.GetClasses().SingleOrDefault(value => value.StartsWith("rating-"));
    var storyRating = storyRatingText switch
    {
        "rating-notrated" => Rating.NotRated,
        "rating-general-audience" => Rating.GeneralAudience,
        "rating-teen" => Rating.Teen,
        "rating-mature" => Rating.Mature,
        "rating-explicit" => Rating.Explicit,
        _ => throw new ArgumentOutOfRangeException($"Story rating not supported: {storyRatingText}")
    };

    var storyStatusClasses = SelectRequiredNode(node, ".//ul[@class='required-tags']//span[contains(@class, 'complete-')]").GetClasses().ToArray();
    var storyStatus = storyStatusClasses.Contains("complete-yes")
        ? StoryStatus.Complete
        : storyStatusClasses.Contains("complete-no")
            ? StoryStatus.InProgress
            : throw new InvalidDataException($"Story status not supported: {string.Join(" ", storyStatusClasses)}");

    // "3/3" or "5/?", the first number is a link when there is more than one chapter.
    var storyChaptersText = GetText(SelectRequiredNode(node, ".//dd[@class='chapters']"));
    var storyPartCount = Int32.Parse(storyChaptersText.Split('/')[0], NumberStyles.AllowThousands, CultureInfo.InvariantCulture);

    return new StoryMetadata(
        Url: storyUrl,
        Rating: storyRating,
        Title: storyTitle,
        Author: storyAuthor,
        CompletionDate: storyDate,
        LengthInBytes: storyLengthInBytes,
        WordCount: storyWordCount,
        Summary: storySummary,
        Authors: storyAuthors,
        Status: storyStatus,
        PartCount: storyPartCount,
        CollectionYear: _collectionYear);
  }

  private static string? GetSummary (HtmlNode node)
  {
    var summaryNode = node.SelectSingleNode(".//blockquote[@class='userstuff summary']");
    if (summaryNode == null)
      return null;

    foreach (var lineBreak in summaryNode.SelectNodes(".//br")?.ToArray() ?? [])
      lineBreak.ParentNode.ReplaceChild(node.OwnerDocument.CreateTextNode("\n"), lineBreak);

    var paragraphs = summaryNode.ChildNodes
        .Where(child => child.NodeType != HtmlNodeType.Comment)
        .Select(child => string.Join("\n", GetText(child).Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)))
        .Where(paragraph => paragraph.Length > 0);

    var summary = string.Join("\n\n", paragraphs);
    return summary.Length > 0 ? summary : null;
  }

  private static HtmlNode SelectRequiredNode (HtmlNode node, string xpath)
  {
    return node.SelectSingleNode(xpath)
           ?? throw new InvalidDataException($"Work '{node.GetAttributeValue("id", "?")}': no element matches '{xpath}'.");
  }

  private static string GetText (HtmlNode node)
  {
    return WebUtility.HtmlDecode(node.InnerText).Trim();
  }
}
