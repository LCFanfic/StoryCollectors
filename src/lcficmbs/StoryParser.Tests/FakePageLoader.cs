// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

namespace LCFanfic.StoryCollectors.lcficmbs.StoryParser.Tests;

/// <summary>Serves pages from a table of urls.</summary>
public class FakePageLoader : IPageLoader
{
  public Dictionary<string, string> Pages { get; } = new();

  public Task<string> GetPageAsync (Uri url) => Task.FromResult(Pages[url.AbsoluteUri]);
}
