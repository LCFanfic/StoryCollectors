// SPDX-License-Identifier: MIT
// SPDX-FileCopyrightText: COPYRIGHT Lois & Clark Fanfiction Tooling

using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace LCFanfic.StoryCollectors.lcficmbs.StoryParser;

/// <summary>Port of <c>ConvertTo-Markdown</c> and <c>Protect-Markdown</c> of <c>export-mbs-stories.ps1</c>.</summary>
public static class HtmlToMarkdownConverter
{
  // placeholders of the emphasis marks until their places are settled
  private const string c_emOpen = "\uE000";
  private const string c_emClose = "\uE001";
  private const string c_strongOpen = "\uE002";
  private const string c_strongClose = "\uE003";

  private static readonly Regex s_tokenRegex = new(@"<[^>]+>|[^<]+|<", RegexOptions.Compiled);
  private static readonly Regex s_tagNameRegex = new(@"^<\s*(?<close>/?)\s*(?<name>[a-zA-Z0-9]+)", RegexOptions.Compiled);
  private static readonly Regex s_hrefRegex = new(@"href\s*=\s*[""'](?<href>[^""']*)[""']", RegexOptions.IgnoreCase | RegexOptions.Compiled);

  /// <summary>Escapes text which must reach the document as written.</summary>
  public static string Protect (string text)
  {
    foreach (var c in new[] { "\\", "*", "_", "<", ">", "[", "]", "`" })
      text = text.Replace(c, "\\" + c);

    return text;
  }

  public static string Convert (string html)
  {
    var result = new StringBuilder();
    var em = 0;
    var strong = 0;
    var hrefs = new Stack<string>();
    foreach (Match match in s_tokenRegex.Matches(html))
    {
      var token = match.Value;
      if (token[0] != '<' || token.Length == 1)
      {
        result.Append(Protect(Regex.Replace(WebUtility.HtmlDecode(token), @"\s*[\r\n]+\s*", " ")));
        continue;
      }

      var tag = s_tagNameRegex.Match(token);
      if (!tag.Success)
        continue;

      var isClosing = tag.Groups["close"].Value == "/";
      switch (tag.Groups["name"].Value.ToLowerInvariant())
      {
        case "em" or "i":
          if (!isClosing)
          {
            em++;
            result.Append(c_emOpen);
          }
          else if (em > 0)
          {
            em--;
            result.Append(c_emClose);
          }

          break;
        case "strong" or "b":
          if (!isClosing)
          {
            strong++;
            result.Append(c_strongOpen);
          }
          else if (strong > 0)
          {
            strong--;
            result.Append(c_strongClose);
          }

          break;
        case "br":
          result.Append('\n');
          break;
        case "p" or "div" or "tr" or "blockquote":
          result.Append("\n\n");
          break;
        case "hr":
          result.Append("\n\n---\n\n");
          break;
        case "li":
          if (!isClosing)
            result.Append("\n- ");
          break;
        case "a":
          if (isClosing)
          {
            if (hrefs.TryPop(out var closed) && closed.Length > 0)
              result.Append("](").Append(closed).Append(')');
          }
          else
          {
            var href = WebUtility.HtmlDecode(s_hrefRegex.Match(token).Groups["href"].Value).Replace(" ", "%20").Replace(")", "%29");
            if (Regex.IsMatch(href, @"^(javascript:|#|$)", RegexOptions.IgnoreCase))
              href = "";

            hrefs.Push(href);
            if (href.Length > 0)
              result.Append('[');
          }

          break;
      }
    }

    return PlaceEmphasis(result.ToString()).Trim();
  }

  private static string PlaceEmphasis (string text)
  {
    // emphasis may not span a paragraph break: close before it, reopen after it
    var em = 0;
    var strong = 0;
    const string marks = c_emOpen + c_emClose + c_strongOpen + c_strongClose;
    text = Regex.Replace(
        text,
        $"[{marks}]|[^{marks}]+",
        match =>
        {
          switch (match.Value)
          {
            case c_emOpen:
              em++;
              return match.Value;
            case c_emClose:
              em--;
              return match.Value;
            case c_strongOpen:
              strong++;
              return match.Value;
            case c_strongClose:
              strong--;
              return match.Value;
          }

          return Regex.Replace(
              match.Value,
              @"\n+",
              breaks => (strong > 0 ? c_strongClose : "") + (em > 0 ? c_emClose : "") + breaks.Value
                        + (em > 0 ? c_emOpen : "") + (strong > 0 ? c_strongOpen : ""));
        });

    string before;
    do
    {
      before = text;
      text = Regex.Replace(text, $@"{c_emOpen}(\s*){c_emClose}", "$1");
      text = Regex.Replace(text, $@"{c_strongOpen}(\s*){c_strongClose}", "$1");
      text = text.Replace(c_emClose + c_emOpen, "").Replace(c_strongClose + c_strongOpen, "");
      text = Regex.Replace(text, $@"([{c_emOpen}{c_strongOpen}])(\s+)", "$2$1");
      text = Regex.Replace(text, $@"(\s+)([{c_emClose}{c_strongClose}])", "$2$1");
    } while (text != before);

    text = text.Replace(c_emOpen, "*").Replace(c_emClose, "*").Replace(c_strongOpen, "**").Replace(c_strongClose, "**");
    text = Regex.Replace(text, @"[ \t\xA0]+(?=\n)", "");
    text = Regex.Replace(text, @"\n{3,}", "\n\n");
    return Regex.Replace(text, @"(?<!\n)\n(?!\n)", "  \n");
  }
}
