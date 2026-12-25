// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System;

namespace LCFanfic.StoryCollectors.ArchiveOfOurOwn.StoryParser;

public record WorksListingPage(IReadOnlyList<StoryMetadata> Stories, IReadOnlyList<string> UnrevealedWorks, bool HasNextPage);
