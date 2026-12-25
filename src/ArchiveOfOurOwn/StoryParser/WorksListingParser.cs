// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using HtmlAgilityPack;

namespace LCFanfic.StoryCollectors.ArchiveOfOurOwn.StoryParser;

public class WorksListingParser
{
  private const char LineBreak = '\n';
  private const char ItemBreak = '\r';
  private const char ParagraphBreak = '\u2029';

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

    // AO3 writes no rel="next" since 2025; on the last page, "Next" is not a link.
    var hasNextPage = doc.DocumentNode.SelectSingleNode(".//ol[contains(@class, 'pagination')]/li[contains(@class, 'next')]/a[@href]") != null;

    // Unrevealed works ("Mystery Work") have neither title nor link.
    var unrevealedNodes = storyNodes.Where(node => node.HasClass("mystery")).ToArray();
    var stories = storyNodes.Except(unrevealedNodes).Select(ParseStoryNode).ToArray();

    return new WorksListingPage(stories, unrevealedNodes.Select(node => node.GetAttributeValue("id", "?")).ToArray(), hasNextPage);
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

    var text = new StringBuilder();
    AppendText(summaryNode, text);

    // A run of separators becomes a blank line between paragraphs (also for two <br>), otherwise a line break.
    var summary = Regex.Replace(
            text.ToString(),
            $"[ {LineBreak}{ItemBreak}{ParagraphBreak}]*[{LineBreak}{ItemBreak}{ParagraphBreak}][ {LineBreak}{ItemBreak}{ParagraphBreak}]*",
            match => match.Value.Contains(ParagraphBreak) || match.Value.Count(c => c == LineBreak) > 1 ? "\n\n" : "\n")
        .Trim();
    return summary.Length > 0 ? summary : null;
  }

  private static void AppendText (HtmlNode node, StringBuilder text)
  {
    if (node is HtmlTextNode textNode)
    {
      // Line breaks in the HTML source are ordinary white space.
      var decoded = WebUtility.HtmlDecode(Regex.Replace(textNode.Text, @"[ \t\r\n]+", " "));
      text.Append(string.IsNullOrWhiteSpace(decoded) ? " " : decoded);
      return;
    }

    if (node.NodeType == HtmlNodeType.Comment)
      return;

    if (node.Name == "br")
    {
      text.Append(LineBreak);
      return;
    }

    char? separator = node.Name switch
    {
        "li" or "dt" or "dd" or "tr" => ItemBreak,
        "p" or "div" or "blockquote" or "ul" or "ol" or "dl" or "table" or "pre" or "center" or "hr"
            or "h1" or "h2" or "h3" or "h4" or "h5" or "h6" => ParagraphBreak,
        _ => null
    };

    text.Append(separator);
    foreach (var child in node.ChildNodes)
      AppendText(child, text);
    text.Append(separator);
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
