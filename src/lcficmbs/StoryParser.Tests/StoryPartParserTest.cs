// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System.Text;

namespace LCFanfic.StoryCollectors.lcficmbs.StoryParser.Tests;

public class StoryPartParserTest
{
  private readonly FakePageLoader _pageLoader = new();
  private readonly StoryPartParser _storyPartParser;

  public StoryPartParserTest ()
  {
    _storyPartParser = new StoryPartParser(_pageLoader);
  }


  [Fact]
  public void GivenTestData_WhenStoryHasASinglePart_ThenReturnsOneStoryPart ()
  {
    using var testData = Resources.GetStoryPart();

    var storyPartMetaData = Parse(testData);

    storyPartMetaData
        .Should()
        .Be(
            new StoryPartMetadata(
                Author: "LoremAuthor",
                Title: "Lorem Ipsum 1/1",
                CompletionDate: new DateTime(2022, 11, 18, 21, 59, 00),
                LengthInBytes: 189,
                WordCount: 25,
                Forum: Forum.Fanfic,
                Summary: "Ut enim ad minim veniam, quis nostrud…exercitation."));
  }

  [Fact]
  public void GivenTestData_WhenStoryStartsWithSummaryTagAndColonInSameLineAsSummary_ThenReturnsStoryPartWithSummary ()
  {
    var body = $"""
        Summary: this is the summary...
        <br/>
        this is the content
        <br/>
        some more content
        """;

    using var testData = GetTestDataWithCustomBody(body);

    var storyPartMetaData = Parse(testData);

    storyPartMetaData.Summary.Should().Be("this is the summary...");
  }

  [Fact]
  public void GivenTestData_WhenStoryStartsWithSummaryTagAndNoColonInSameLineAsSummary_ThenReturnsStoryPartWithoutSummary ()
  {
    var body = $"""
        Summary this is the summary...
        <br/>
        this is the content
        <br/>
        some more content
        """;

    using var testData = GetTestDataWithCustomBody(body);

    var storyPartMetaData = Parse(testData);

    storyPartMetaData.Summary.Should().Be(null);
  }

  [Fact]
  public void GivenTestData_WhenStoryStartsWithSummaryAndColonAndHasWhitespace_ThenReturnsStoryPartWithSummary ()
  {
    var body = $"""
          Summary:  this is the summary...
        <br/>
        this is the content
        <br/>
        some more content
        """;

    using var testData = GetTestDataWithCustomBody(body);

    var storyPartMetaData = Parse(testData);

    storyPartMetaData.Summary.Should().Be("this is the summary...");
  }

  [Fact]
  public void GivenTestData_WhenStoryStartsWithSummaryTagAndColonInSeparateLinesFromSummary_ThenReturnsStoryPartWithSummary ()
  {
    var body = $"""
        Summary:
        <br/>
        this is the summary...
        <br/>
        this is the content
        <br/>
        some more content
        """;

    using var testData = GetTestDataWithCustomBody(body);

    var storyPartMetaData = Parse(testData);

    storyPartMetaData.Summary.Should().Be("this is the summary...");
  }

  [Fact]
  public void GivenTestData_WhenStoryStartsWithSummaryTagAndColonHeadingAndExtraWhitespace_ThenReturnsStoryPartWithSummary ()
  {
    var body = $"""
        Summary:
        <br/>
        <br/>
         this is the summary...
        <br/>
        this is the content
        <br/>
        some more content
        """;

    using var testData = GetTestDataWithCustomBody(body);

    var storyPartMetaData = Parse(testData);

    storyPartMetaData.Summary.Should().Be("this is the summary...");
  }

  [Fact]
  public void GivenTestData_WhenStoryStartsWithSummaryTagAndNoColonInSeparateLinesFromSummary_ThenReturnsStoryPartWithSummary ()
  {
    var body = $"""
        Summary
        <br/>
        this is the summary...
        <br/>
        this is the content
        <br/>
        some more content
        """;

    using var testData = GetTestDataWithCustomBody(body);

    var storyPartMetaData = Parse(testData);

    storyPartMetaData.Summary.Should().Be("this is the summary...");
  }

  [Fact]
  public void GivenTestData_WhenStoryStartsWithSummaryTagAndNoColonAndExtraWhitespaceInSeparateLinesFromSummary_ThenReturnsStoryPartWithSummary ()
  {
    var body = $"""
        Summary
        <br/>
        this is the summary...
        <br/>
        this is the content
        <br/>
        some more content
        """;

    using var testData = GetTestDataWithCustomBody(body);

    var storyPartMetaData = Parse(testData);

    storyPartMetaData.Summary.Should().Be("this is the summary...");
  }

  [Fact]
  public void GivenTestData_WhenStoryStartsWithSomeText_AndHasSummary_ThenReturnsStoryPartWithSummary ()
  {
    var body = $"""
        This is some text
        <br/>
        By KSaraSara
        <br/>
        Author’s Note: this is the author notes...
        <br/>
        Summary: this is the summary...
        <br/>
        this is the content
        <br/>
        some more content
        <br/>
        """;

    using var testData = GetTestDataWithCustomBody(body);

    var storyPartMetaData = Parse(testData);

    storyPartMetaData.Summary.Should().Be("this is the summary...");
  }

  [Fact]
  public void GivenTestData_WhenStoryContainsNoASCIINewline_ThenReturnsStoryPartWithSummary ()
  {
    var body = $"""
        Summary:<br/>this is the summary...<br/>this is the content<br/>some more content
        """;

    using var testData = GetTestDataWithCustomBody(body);

    var storyPartMetaData = Parse(testData);

    storyPartMetaData.Summary.Should().Be("this is the summary...");
  }

  [Fact]
  public void GivenTestData_WhenStoryContainsNonClosedBRTags_ThenReturnsStoryPartWithSummary ()
  {
    var body = $"""
        Summary:<br>this is the summary...<br>this is the content<br>some more content
        """;

    using var testData = GetTestDataWithCustomBody(body);

    var storyPartMetaData = Parse(testData);

    storyPartMetaData.Summary.Should().Be("this is the summary...");
  }

  [Fact]
  public void GivenTestData_WhenStory_AndHasSummaryWithinFirstTwentyLines_ThenReturnsStoryPartWithSummary ()
  {
    var body = $"""
         1 This is some text<br/>
         2 This is some text<br/>
         3 This is some text<br/>
         4 This is some text<br/>
         5 This is some text<br/>
         6 This is some text<br/>
         7 This is some text<br/>
         8 This is some text<br/>
         9 This is some text<br/>
        10 This is some text<br/>
        <br/>
        11 This is some text<br/>
        12 This is some text<br/>
        13 This is some text<br/>
        14 This is some text<br/>
        15 This is some text<br/>
        16 This is some text<br/>
        17 This is some text<br/>
        18 This is some text<br/>
        19 This is some text<br/>
        Summary:
        <br/>
        this is the summary...
        <br/>
        this is the content
        <br/>
        some more content
        <br/>
        """;

    using var testData = GetTestDataWithCustomBody(body);

    var storyPartMetaData = Parse(testData);

    storyPartMetaData.Summary.Should().Be("this is the summary...");
  }

  [Fact]
  public void GivenTestData_WhenStory_AndHasSummaryNotWithinFirstTwentyLines_ThenReturnsStoryPartWithoutSummary ()
  {
    var body = $"""
         1 This is some text<br/>
         2 This is some text<br/>
         3 This is some text<br/>
         4 This is some text<br/>
         5 This is some text<br/>
         6 This is some text<br/>
         7 This is some text<br/>
         8 This is some text<br/>
         9 This is some text<br/>
        10 This is some text<br/>
        11 This is some text<br/>
        12 This is some text<br/>
        13 This is some text<br/>
        14 This is some text<br/>
        15 This is some text<br/>
        16 This is some text<br/>
        17 This is some text<br/>
        18 This is some text<br/>
        19 This is some text<br/>
        20 This is some text<br/>
        Summary: this is the summary...
        <br/>
        this is the content
        <br/>
        some more content
        <br/>
        """;

    using var testData = GetTestDataWithCustomBody(body);

    var storyPartMetaData = Parse(testData);

    storyPartMetaData.Summary.Should().Be(null);
  }

  [Fact]
  public void GivenTestData_WithStoryContent_ThenReturnsWordCountBasedOnWhitespaceAndLineBreaks ()
  {
    var body = $"""
        Summary:<br>this is the summary...<br>this is the three-year-old content<br>some more content
        """;

    using var testData = GetTestDataWithCustomBody(body);

    var storyPartMetaData = Parse(testData);

    storyPartMetaData.LengthInBytes.Should().Be(88);
    storyPartMetaData.WordCount.Should().Be(13);
  }

  private Stream GetTestDataWithCustomBody (string body)
  {
    var htmlSnippet = $"""
        <a id="Post293771"></a>
        <table class="t_inner">
        <tr>
        <td id="breadcrumbs" class="breadcrumbs">
        <a href="/ubb/ubbthreads.php/category/2/fan-fiction">Fan Fiction</a>
        </td>
        </tr>

        <tr>
        <td class="subjecttable" colspan="2">
        <div class="fblock" style="align-items:center;">
          <div class="truncate bold" title="A Lucky Strike 1/1"><a href="/ubb/ubbthreads.php/topics/293771/a-lucky-strike-1-1#Post293771" class="nd" rel="nofollow">A Lucky Strike 1/1</a></div>
          <div class="iblock">
            <span class="date">11/18/22</span> <span class="time">09:59 PM</span>
          </div>
        </div>
        </td>
        </tr>

        <tr>
        <td class="author-content alvt mblwide" colspan="2">
        <div class="bold author-name fwrap dblock">
        <a href="/ubb/ubbthreads.php/users/490/ksarasara"><span class='adminname'>KSaraSara</span></a>
        <span class="lmar rmar nw">
        <img src="/ubb/images/moods/default/offline.gif" alt="Offline" title="Offline">
        <span class="post-op">OP</span></span>
        </div>
        </td>
        </tr>

        <tr>
        <td class="post-content alvt">
        <div class="post_inner">
        <div id="body0">
        {body}
        </div>

        </td>
        </tr>
        </table>
        """;

    return new MemoryStream(Encoding.UTF8.GetBytes(htmlSnippet));
  }

  [Theory]
  [InlineData(1, Forum.Fanfic)]
  [InlineData(2, Forum.NFanfic)]
  [InlineData(3, Forum.FanficChallenge)]
  [InlineData(6, Forum.Other)]
  public void Forum_IsReadFromTheBreadcrumbs (int forumId, Forum forum)
  {
    ReadThread(ThreadHtml.Page(10, [new FakePost(10)], forum: forumId)).Forum.Should().Be(forum);
  }

  [Fact]
  public void Thread_HasDecodedTexts_WithoutSignatureAndEditNote ()
  {
    var thread = ReadThread(ThreadHtml.Page(10, [new FakePost(10, "A &amp; B", "story")], title: "FDK: Lois &amp; Clark"));

    thread.Posts.Should().Equal(new ThreadPost(10, "FDK: Lois & Clark", "A & B", "11/18/22 09:59 PM", "story"));
  }

  [Theory]
  [InlineData("a<br>b <em>c</em>", 5)]
  [InlineData("  a  &amp;\r\n b  ", 5)]
  [InlineData("<img src=\"x\">", 0)]
  public void PlainTextLength_CountsWhatAReaderSees (string html, int length)
  {
    StoryPartParser.GetPlainTextLength(html).Should().Be(length);
  }

  private StoryPartMetadata Parse (Stream html) => _storyPartParser.GetStoryPartMetadata(ReadThread(new StreamReader(html).ReadToEnd()));

  private StoryThread ReadThread (string html)
  {
    // a url without post number takes the first post of the page
    var url = new Uri("https://www.lcficmbs.com/");
    _pageLoader.Pages[url.AbsoluteUri] = html;
    return _storyPartParser.ReadThreadAsync(url, new HashSet<int>()).Result;
  }
}
