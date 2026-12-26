// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System.Text;

namespace LCFanfic.StoryCollectors.lcficmbs.StoryParser.Tests;

public class AuthorDirectoryTest
{
  private readonly AuthorDirectory _directory = new(
      new MemoryStream(
          Encoding.UTF8.GetBytes(
              """
              {
                "michael": { "name": "Michael", "email": "m@example.org", "alias": ["Darth Michael"] },
                "jose": { "name": "José Smith", "alias-hidden": ["JoJo"] },
                "tic-toc": { "name": "Tic and Toc" },
                "ann-one": { "name": "Ann" },
                "ann-two": { "name": "Ann" }
              }
              """)));

  [Theory]
  [InlineData("michael", "michael")]
  [InlineData("Darth_Michael", "michael")]
  [InlineData("Jose Smith", "jose")]
  [InlineData("jojo", "jose")]
  [InlineData("Tic and Toc", "tic-toc")]
  [InlineData("Michael and JoJo", "michael,jose")]
  [InlineData("Michael & JoJo", "michael,jose")]
  [InlineData("Michael with JoJo", "michael,jose")]
  [InlineData("Michael; JoJo/Tic-Toc, Michael", "michael,jose,tic-toc")]
  [InlineData("Somebody aka Michael", "michael")]
  [InlineData("Michael (aka Somebody)", "michael")]
  public void Resolve_KnownByline_ReturnsAuthors (string byline, string slugs)
  {
    _directory.Resolve(byline)!.Select(a => a.Slug).Should().Equal(slugs.Split(','));
  }

  [Theory]
  [InlineData(null)]
  [InlineData("Somebody")]
  [InlineData("Ann")]
  [InlineData("Michael and Somebody")]
  [InlineData("Michael aka JoJo")]
  public void Resolve_UnknownOrAmbiguousByline_ReturnsNull (string? byline)
  {
    _directory.Resolve(byline).Should().BeNull();
  }

  [Theory]
  [InlineData("Somebody and Michael", "Somebody,michael")]
  [InlineData("Michael & Ann", "michael,Ann")]
  public void ResolveEach_KeepsUnknownPeopleInOrder (string byline, string expected)
  {
    _directory.ResolveEach(byline).Select(n => n.Author?.Slug ?? n.Name).Should().Equal(expected.Split(','));
  }

  [Fact]
  public void Resolve_ReturnsNameAndEmail ()
  {
    _directory.Resolve("Darth Michael").Should().Equal(new Author("michael", "Michael", "m@example.org"));
  }

  [Theory]
  [InlineData("Single", "bob")]
  [InlineData("bob", "bob")]
  [InlineData("Seven", "seven")]
  public void Entry_WithAnAliasAsText_OrWithoutName_IsFound (string byline, string slug)
  {
    var directory = Directory("""{ "bob": { "alias": "Single" }, "seven": { "name": 7, "alias": 7 } }""");

    directory.Resolve(byline)!.Single().Slug.Should().Be(slug);
  }

  [Fact]
  public void Entry_WithoutNameAndEmail_IsNamedByItsSlug ()
  {
    Directory("""{ "bob": { "email": "" } }""").Resolve("Bob").Should().Equal(new Author("bob", "bob", null));
  }

  [Fact]
  public void File_WithCommentsAndTrailingCommas_IsRead ()
  {
    Directory("""{ /* roster */ "bob": { "name": "Bob", }, }""").Resolve("Bob").Should().NotBeNull();
  }

  [Theory]
  [InlineData("Ann and Bo", true)]
  [InlineData("Ann & Bo", true)]
  [InlineData("Ann with Bo", true)]
  [InlineData("Ann; Bo", true)]
  [InlineData("Ann/Bo", true)]
  [InlineData("Ann, Bo", true)]
  [InlineData("Ann AND Bo", true)]
  [InlineData("Ann", false)]
  [InlineData("Ann aka Bo", false)]
  [InlineData("Anderson", false)]
  [InlineData("Ann,", false)]
  public void NamesSeveralPeople_SplitsAtTheSeparators (string byline, bool expected)
  {
    AuthorDirectory.NamesSeveralPeople(byline).Should().Be(expected);
  }

  [Theory]
  [InlineData(null)]
  [InlineData("  ")]
  public void ResolveEach_WithoutByline_NamesNobody (string? byline)
  {
    _directory.ResolveEach(byline).Should().BeEmpty();
  }

  private static AuthorDirectory Directory (string json) => new(new MemoryStream(Encoding.UTF8.GetBytes(json)));
}
