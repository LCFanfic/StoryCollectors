// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

namespace LCFanfic.StoryCollectors.lcficmbs.StoryParser;

public interface IPageLoader
{
  /// <summary>Gets the html of a page of the board.</summary>
  Task<string> GetPageAsync (Uri url);
}
