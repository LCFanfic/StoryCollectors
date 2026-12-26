// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

namespace LCFanfic.StoryCollectors.lcficmbs.StoryParser.Tests;

public class PostSelectionTest
{
  private const string c_topics = "https://www.lcficmbs.com/ubb/ubbthreads.php/topics/";
  private const string c_thread = c_topics + "10";

  private readonly FakePageLoader _pageLoader = new();
  private readonly StoryPartParser _parser;

  public PostSelectionTest ()
  {
    _parser = new StoryPartParser(_pageLoader);
  }

  [Fact]
  public async Task FragmentFurtherDown_TakesOnlyThatPost ()
  {
    Page(new FakePost(10), new FakePost(11), new FakePost(12));

    (await Select(c_thread + "#Post11")).Posts.Select(p => p.Id).Should().Equal(11);
  }

  [Theory]
  [InlineData(c_thread)]
  [InlineData(c_thread + "#Post10")]
  public async Task FirstPost_TakesTheRunOfTheSameAuthor_ComparedWithoutCase (string url)
  {
    Page(new FakePost(10), new FakePost(11, "AUTHOR"), new FakePost(12, "Reader"), new FakePost(13));

    var selection = await Select(url);

    selection.Posts.Select(p => p.Id).Should().Equal(10, 11);
  }

  [Fact]
  public async Task Run_CrossesPages ()
  {
    Page(1, 2, new FakePost(10), new FakePost(11));
    Page(2, 2, new FakePost(12), new FakePost(13, "Reader"));

    (await Select(c_thread)).Posts.Select(p => p.Id).Should().Equal(10, 11, 12);
  }

  [Fact]
  public async Task Run_EndsBeforeThePostOfAnotherLink ()
  {
    Page(new FakePost(10), new FakePost(11), new FakePost(12), new FakePost(13));

    (await Select(c_thread, 10, 12)).Posts.Select(p => p.Id).Should().Equal(10, 11);
  }

  [Fact]
  public async Task PostOnALaterPage_IsReadFromItsOwnPage ()
  {
    Page(2, 2, new FakePost(30), new FakePost(31));

    (await Select(c_thread + "/A_Title/9#Post30")).Posts.Select(p => p.Id).Should().Equal(30);
  }

  [Fact]
  public async Task LinkWithoutPostNumber_IsLoadedAsItIs_AndStartsAtTheFirstPost ()
  {
    const string oldUrl = "https://www.lcficmbs.com/ubb/ultimatebb.php?ubb=get_topic;f=1;t=000057";
    _pageLoader.Pages[oldUrl] = ThreadHtml.Page(10, [new FakePost(10), new FakePost(11)]);

    (await Select(oldUrl)).Posts.Select(p => p.Id).Should().Equal(10, 11);
  }

  [Theory]
  [InlineData("ubbthreads.php/topics/12/A_Title", 12)]
  [InlineData("ubbthreads.php/topics/12/A_Title/9#Post34", 34)]
  [InlineData("ubbthreads.php/ubb/showflat/Number/12/", 12)]
  [InlineData("ubbthreads.php?ubb=showflat&Number=12&Search=true", 12)]
  [InlineData("ubbthreads.php/ubb/showflat/Forum/3/topic/000174/Number/0/site_id/1#import", null)]
  [InlineData("ultimatebb.php?ubb=get_topic;f=1;t=000502;p=1#000000", null)]
  public void PostId_IsReadFromEveryLinkForm (string link, int? id)
  {
    StoryPartParser.GetPostId(new Uri("https://www.lcficmbs.com/ubb/" + link)).Should().Be(id);
  }

  [Fact]
  public async Task Metadata_IsSummedOverThePosts_AndDatedByTheLast ()
  {
    Page(new FakePost(10, Body: "Summary: a &amp; b<br>one two"), new FakePost(11, Body: "three", Date: "12/01/22"));

    var metadata = _parser.GetStoryPartMetadata(await Select(c_thread));

    metadata.CompletionDate.Date.Should().Be(new DateTime(2022, 12, 1));
    metadata.WordCount.Should().Be(7);
    metadata.Summary.Should().Be("a & b");
  }

  [Fact]
  public async Task PostWithoutBody_Fails_NamingThePost ()
  {
    _pageLoader.Pages[c_thread] = ThreadHtml.Page(10, [new FakePost(10)]).Replace("id=\"body", "id=\"other");

    var select = () => Select(c_thread);

    await select.Should().ThrowAsync<InvalidDataException>().WithMessage("Post10: *body*");
  }

  [Fact]
  public async Task MissingPost_Fails ()
  {
    Page(new FakePost(10));
    _pageLoader.Pages[c_topics + "99"] = _pageLoader.Pages[c_thread];

    var select = () => Select(c_thread + "#Post99");

    await select.Should().ThrowAsync<InvalidDataException>().WithMessage("*#Post99*");
  }

  [Fact]
  public void TocSummary_IsReadFromBBCode ()
  {
    _parser.GetTocSummary("[b]Summary:[/b] Lois &amp; Clark\n[url=x]Part 1[/url]").Should().Be("Lois & Clark");
    _parser.GetTocSummary("No label here").Should().BeNull();
  }

  private void Page (params FakePost[] posts) => Page(1, 1, posts);

  private void Page (int number, int count, params FakePost[] posts)
  {
    var html = ThreadHtml.Page(10, posts, number, count);
    _pageLoader.Pages[$"{c_thread}/{number}"] = html;
    foreach (var post in posts)
      _pageLoader.Pages[c_topics + post.Id] = html;
  }

  private Task<StoryThread> Select (string url, params int[] otherParts)
  {
    return _parser.ReadThreadAsync(new Uri(url), otherParts.ToHashSet());
  }

  [Fact]
  public async Task NextPageNotServed_Fails_InsteadOfTruncatingTheStory ()
  {
    Page(1, 2, new FakePost(10));
    // the board answers the second page with the first one
    _pageLoader.Pages[c_thread + "/2"] = _pageLoader.Pages[c_thread];

    var select = () => Select(c_thread);

    await select.Should().ThrowAsync<InvalidDataException>().WithMessage("Page not found*/10/2");
  }

  [Fact]
  public async Task PossiblyMissedText_IsSearchedOnLaterPages ()
  {
    Page(1, 2, new FakePost(10), new FakePost(11, "Reader"));
    Page(2, 2, new FakePost(12, Body: new string('x', 1200)));

    var selection = await Select(c_thread);

    selection.Posts.Select(p => p.Id).Should().Equal(10);
    selection.Notes.Should().ContainSingle().Which.Should().Contain("12");
  }

  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public async Task LaterPost_FollowedByALongPostOfTheAuthor_IsTakenAloneAndNoted (bool isOnTheNextPage)
  {
    var next = new FakePost(12, Body: ThreadHtml.LongText);
    if (isOnTheNextPage)
    {
      Page(1, 2, new FakePost(10, "Host"), new FakePost(11));
      Page(2, 2, next);
    }
    else
      Page(new FakePost(10, "Host"), new FakePost(11), next);

    var selection = await Select(c_thread + "#Post11");

    selection.Posts.Select(p => p.Id).Should().Equal(11);
    selection.Notes.Should().ContainSingle().Which.Should().Contain("12");
  }

  [Theory]
  [InlineData("Reader", 1000)]
  [InlineData("Author", 999)]
  public async Task LaterPost_FollowedByAnythingElse_HasNoNote (string user, int length)
  {
    Page(new FakePost(10, "Host"), new FakePost(11), new FakePost(12, user, new string('x', length)));

    (await Select(c_thread + "#Post11")).Notes.Should().BeEmpty();
  }

  [Fact]
  public async Task EmptyUsername_NeverMatches ()
  {
    Page(new FakePost(10, ""), new FakePost(11, "", ThreadHtml.LongText));

    var selection = await Select(c_thread);

    selection.Posts.Select(p => p.Id).Should().Equal(10);
    selection.Notes.Should().BeEmpty();
  }

  [Fact]
  public async Task ShortFollowingPosts_AreTakenAndNoted ()
  {
    Page(new FakePost(10), new FakePost(11, Body: "bump"), new FakePost(12, Body: ThreadHtml.LongText));

    var selection = await Select(c_thread);

    selection.Posts.Should().HaveCount(3);
    selection.Notes.Should().ContainSingle().Which.Should().Contain("11");
  }

  [Fact]
  public async Task LongPostOfTheAuthorAfterAReply_IsNotTakenButNoted ()
  {
    Page(new FakePost(10), new FakePost(11, "Reader"), new FakePost(12, Body: "thanks"), new FakePost(13, Body: ThreadHtml.LongText));

    var selection = await Select(c_thread);

    selection.Posts.Select(p => p.Id).Should().Equal(10);
    selection.Notes.Should().ContainSingle().Which.Should().Contain("13");
  }
}
