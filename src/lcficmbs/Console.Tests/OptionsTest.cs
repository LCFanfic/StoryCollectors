// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using LCFanfic.StoryCollectors.lcficmbs.StoryParser;

namespace LCFanfic.StoryCollectors.lcficmbs.Console.Tests;

public class OptionsTest
{
  private static readonly string[] s_required = ["--state", "s.json", "--out", "o", "--authors", "a.json", "--request-whitelist-key", "k3y"];

  [Fact]
  public void Parse_RequiredArguments_UsesDefaults ()
  {
    var options = Options.Parse(s_required);

    (options.Rating, options.Since, options.Only, options.RequestWhitelistKey).Should().Be((Rating.GFic, null, null, "k3y"));
  }

  [Fact]
  public void Parse_AllArguments ()
  {
    var options = Options.Parse(
        [..s_required, "--rating", "nfic", "--since", "2026-11-01T05:00:00", "--only", "mbs171988", "--username", "u", "--password", "p"]);

    (options.Rating, options.Since, options.Only).Should().Be((Rating.NFic, new DateTime(2026, 11, 1, 5, 0, 0, DateTimeKind.Utc), 171988));
    options.Since!.Value.Kind.Should().Be(DateTimeKind.Utc);
  }

  [Fact]
  public void Parse_WithoutWhitelistKey_NamesTheArgument ()
  {
    var parse = () => Options.Parse(s_required[..6]);

    parse.Should().Throw<ArgumentException>().WithMessage("*--request-whitelist-key*");
  }

  [Theory]
  [InlineData("--request-whitelist-kye=s3cret")]
  [InlineData("s3cret")]
  [InlineData("--rating", "s3cret")]
  [InlineData("--since", "s3cret")]
  [InlineData("--only", "s3cret")]
  public void Parse_InvalidArgument_DoesNotEchoValues (params string[] extra)
  {
    var parse = () => Options.Parse([..s_required, ..extra]);

    parse.Should().Throw<ArgumentException>().Which.Message.Should().NotContain("s3cret").And.NotContain("k3y");
  }

  [Fact]
  public void Parse_NFicWithoutLogin_Fails ()
  {
    var parse = () => Options.Parse([..s_required, "--rating", "nfic"]);

    parse.Should().Throw<ArgumentException>().WithMessage("*--username*");
  }

  [Theory]
  [InlineData("*has no value*", "--since")]
  [InlineData("*--since has no value*", "--since", "--only", "mbs1")]
  [InlineData("*--out is given twice*", "--out", "p")]
  [InlineData("*printable ASCII*", "")]
  public void Parse_BrokenArgumentList_SaysWhatIsWrong (string message, params string[] extra)
  {
    var args = extra is [""]
        ? ["--state", "s", "--out", "o", "--authors", "a", "--request-whitelist-key", "k\u00e9y"]
        : (string[])[..s_required, ..extra];

    var parse = () => Options.Parse(args);

    parse.Should().Throw<ArgumentException>().WithMessage(message);
  }

  [Theory]
  [InlineData("--state")]
  [InlineData("--out")]
  [InlineData("--authors")]
  public void Parse_WithoutARequiredArgument_NamesIt (string name)
  {
    var index = Array.IndexOf(s_required, name);

    var parse = () => Options.Parse([..s_required[..index], ..s_required[(index + 2)..]]);

    parse.Should().Throw<ArgumentException>().WithMessage($"Argument {name} is required.");
  }

  [Fact]
  public void Parse_NFicWithoutPassword_Fails ()
  {
    var parse = () => Options.Parse([..s_required, "--rating", "NFIC", "--username", "u"]);

    parse.Should().Throw<ArgumentException>().WithMessage("Argument --password is required.");
  }

  [Fact]
  public void Parse_StoresThePaths_AndReadsTheSinceDayAsUtc ()
  {
    var options = Options.Parse([..s_required, "--since", "2026-11-25"]);

    (options.StateFile, options.OutputFolder, options.AuthorsFile).Should().Be(("s.json", "o", "a.json"));
    options.Since.Should().Be(new DateTime(2026, 11, 25, 0, 0, 0, DateTimeKind.Utc));
  }

  [Theory]
  [InlineData("--only", "171988")]
  [InlineData("--only", "mbs")]
  [InlineData("--since", "25.11.2026")]
  [InlineData("--rating", "pg")]
  public void Parse_MalformedValue_Fails (string name, string value)
  {
    var parse = () => Options.Parse([..s_required, name, value]);

    parse.Should().Throw<ArgumentException>().WithMessage($"Argument {name} must*");
  }

  [Fact]
  public void ToString_DoesNotShowTheSecrets ()
  {
    var options = Options.Parse([..s_required, "--username", "user1", "--password", "pa55"]);

    options.ToString().Should().NotContain("k3y").And.NotContain("pa55");
  }
}
