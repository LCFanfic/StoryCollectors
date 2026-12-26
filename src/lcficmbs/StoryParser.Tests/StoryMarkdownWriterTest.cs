// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

namespace LCFanfic.StoryCollectors.lcficmbs.StoryParser.Tests;

public class StoryMarkdownWriterTest
{
  private static readonly BylineName s_michael = Known("Michael", "a.b_c@example.org");

  [Fact]
  public void SingleStory_HasTheHeaderOfTheSamples_NoHeading_AndAnEmptySummaryLine ()
  {
    var markdown = Write([s_michael], null, new MarkdownPart("Complete Story", ["text"]));

    markdown.Should().Be("A Title\n\nBy Michael <a.b_c@example.org>\n\nRated: \n\nSubmitted: January 2008\n\nSummary:\n\ntext\n");
  }

  [Theory]
  [InlineData("A *short* one.", "Summary: A \\*short\\* one.")]
  [InlineData("", "Summary:")]
  public void Summary_IsOnTheLabelLine (string summary, string line)
  {
    Write([s_michael], summary, new MarkdownPart("", ["text"])).Split('\n').Should().Contain(line);
  }

  [Fact]
  public void SeveralParts_HaveHeadings_AndPostsAreJoinedWithoutOne ()
  {
    var markdown = Write(
        [s_michael],
        null,
        new MarkdownPart(" Part [One] ", ["<em>first</em>", "more"]),
        new MarkdownPart(" ", ["second<br>"]));

    markdown.Should().EndWith("Summary:\n\n## Part \\[One\\]\n\n*first*\n\nmore\n\n## Part 2\n\nsecond\n");
  }

  [Theory]
  [InlineData("Ann|ann@example.org,Bo|", "By Ann <ann@example.org>, Bo")]
  [InlineData("Ann|ann@example.org,?Some_One", "By Ann <ann@example.org>, Some\\_One")]
  [InlineData("?Some_One", "By Some\\_One")]
  [InlineData("A*B|", "By A\\*B")]
  [InlineData("", "By ")]
  public void Byline_NamesEveryoneInOrder_WithTheAddressesKnown (string names, string line)
  {
    var byline = names.Split(',', StringSplitOptions.RemoveEmptyEntries)
        .Select(n => n.StartsWith('?') ? new BylineName(n[1..], null) : Known(n.Split('|')[0], n.Split('|')[1] is { Length: > 0 } email ? email : null))
        .ToArray();

    Write(byline, null, new MarkdownPart("", ["text"])).Split('\n')[2].Should().Be(line);
  }

  [Fact]
  public void Title_IsEscaped ()
  {
    StoryMarkdownWriter.Write("A_Title", [], new DateOnly(2024, 12, 1), null, []).Should().StartWith("A\\_Title\n\n")
        .And.Contain("Submitted: December 2024");
  }

  [Theory]
  [InlineData("A Title", "mbs5 - A Title.md")]
  [InlineData("a\\b/c:d*e?f\"g<h>i|j", "mbs5 - a b c d e f g h i j.md")]
  [InlineData("tab\there\u0001", "mbs5 - tab here.md")]
  [InlineData("Wait...", "mbs5 - Wait.md")]
  [InlineData("What? \"If\": A/B...", "mbs5 - What If A B.md")]
  [InlineData("Lois & Clark's Day #2", "mbs5 - Lois & Clark's Day #2.md")]
  public void FileName_HasNoCharactersWindowsRefuses (string title, string fileName)
  {
    StoryMarkdownWriter.GetFileName(5, title).Should().Be(fileName);
  }

  private static BylineName Known (string name, string? email) => new(name, new Author(name, name, email));

  private static string Write (IReadOnlyList<BylineName> names, string? summary, params MarkdownPart[] parts)
  {
    return StoryMarkdownWriter.Write("A Title", names, new DateOnly(2008, 1, 21), summary, parts);
  }
}
