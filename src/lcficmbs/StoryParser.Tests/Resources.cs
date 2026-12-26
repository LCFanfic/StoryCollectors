// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System.Diagnostics;

namespace LCFanfic.StoryCollectors.lcficmbs.StoryParser.Tests;

public static class Resources
{
  public static Stream GetStoryPart ()
  {
    var resourceStream = GetTestData("story-part.html");
    return resourceStream;
  }


  public static Stream GetTocEntriesSample ()
  {
    var resourceStream = GetTestData("toc-entries.sample.json");
    return resourceStream;
  }

  private static Stream GetTestData (string localResourceName)
  {
    var resourceName = typeof(Resources).Namespace + ".TestData." + localResourceName;
    Stream? resourceStream = typeof(Resources).Assembly.GetManifestResourceStream(resourceName);
    Debug.Assert(resourceStream != null, $"'{resourceName}' not found.");

    return resourceStream;
  }
}
