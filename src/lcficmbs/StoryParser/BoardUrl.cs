// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

namespace LCFanfic.StoryCollectors.lcficmbs.StoryParser;

public static class BoardUrl
{
  public const string Host = "www.lcficmbs.com";

  /// <summary>Rewrites a board url to https on <see cref="Host" />. Fails for every other host.</summary>
  public static bool TryNormalize (Uri url, out Uri normalized)
  {
    normalized = url;
    if (!url.IsAbsoluteUri || (url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps))
      return false;

    if (!url.Host.Equals(Host, StringComparison.OrdinalIgnoreCase) && !url.Host.Equals("lcficmbs.com", StringComparison.OrdinalIgnoreCase))
      return false;

    normalized = new UriBuilder(url) { Scheme = Uri.UriSchemeHttps, Host = Host, Port = -1 }.Uri;
    return true;
  }
}
