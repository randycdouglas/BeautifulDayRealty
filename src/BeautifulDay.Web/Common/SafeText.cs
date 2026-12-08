using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace BeautifulDay.Web.Common;

/// <summary>
/// Allowlist formatter for admin-typed body text (ARCHITECTURE section 1.3). The input is plain text with a few
/// marks; everything else, including any HTML, is encoded and shown as text. Output is a closed set of tags:
/// p, br, h3, ul, ol, li, strong, a.
/// <list type="bullet">
/// <item>A blank line separates blocks. A single line break inside a paragraph becomes a line break.</item>
/// <item><c>## Heading</c> on its own line is a level-3 heading (the body sits under a level-2 section heading).</item>
/// <item>Lines starting <c>- </c> or <c>* </c> form a bulleted list; lines starting <c>1. </c> (any number) form a numbered list.</item>
/// <item><c>**bold**</c> and <c>[label](target)</c>. A link target must be a site path (<c>/buy</c>) or an <c>https://</c> address;
/// any other target leaves just the label as text. Absolute links get <c>rel="noopener noreferrer"</c>.</item>
/// </list>
/// </summary>
public static partial class SafeText
{
    public static string ToHtml(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var sb = new StringBuilder();
        var blocks = BlankLine().Split(text.Replace("\r\n", "\n").Replace('\r', '\n').Trim());
        foreach (var block in blocks)
        {
            var lines = block.Split('\n').Select(l => l.TrimEnd()).Where(l => l.Length > 0).ToList();
            if (lines.Count == 0) continue;
            if (lines.All(l => BulletLine().IsMatch(l))) AppendList(sb, "ul", lines.Select(l => BulletLine().Replace(l, "")));
            else if (lines.All(l => NumberedLine().IsMatch(l))) AppendList(sb, "ol", lines.Select(l => NumberedLine().Replace(l, "")));
            else if (lines.Count == 1 && lines[0].StartsWith("## ")) sb.Append("<h3>").Append(Inline(lines[0][3..].Trim())).Append("</h3>");
            else sb.Append("<p>").Append(string.Join("<br />", lines.Select(l => Inline(l.Trim())))).Append("</p>");
        }
        return sb.ToString();
    }

    private static void AppendList(StringBuilder sb, string tag, IEnumerable<string> items)
    {
        sb.Append('<').Append(tag).Append('>');
        foreach (var item in items) sb.Append("<li>").Append(Inline(item.Trim())).Append("</li>");
        sb.Append("</").Append(tag).Append('>');
    }

    /// <summary>Encodes first, then re-introduces only strong and a from marks that survived encoding.</summary>
    private static string Inline(string line)
    {
        var html = Encode(line);
        // Bold first: a stray ** inside a link target then becomes text in the target, which LinkHtml re-encodes.
        html = BoldMark().Replace(html, "<strong>$1</strong>");
        return LinkMark().Replace(html, m => LinkHtml(m.Groups[1].Value, m.Groups[2].Value));
    }

    private static string LinkHtml(string label, string target)
    {
        var raw = WebUtility.HtmlDecode(target).Trim();
        var isSitePath = raw.StartsWith('/') && !raw.StartsWith("//") && !raw.Contains((char)92);
        var isHttps = raw.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && Uri.TryCreate(raw, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;
        if (!isSitePath && !isHttps) return label;
        return isHttps
            ? $"<a href=\"{Encode(raw)}\" rel=\"noopener noreferrer\">{label}</a>"
            : $"<a href=\"{Encode(raw)}\">{label}</a>";
    }

    private static string Encode(string s) =>
        s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&#39;");

    [GeneratedRegex(@"\n\s*\n")] private static partial Regex BlankLine();
    [GeneratedRegex(@"^[-*] +")] private static partial Regex BulletLine();
    [GeneratedRegex(@"^\d+\. +")] private static partial Regex NumberedLine();
    [GeneratedRegex(@"\[([^\]\[]+)\]\(([^)\s]+)\)")] private static partial Regex LinkMark();
    [GeneratedRegex(@"\*\*([^*]+)\*\*")] private static partial Regex BoldMark();
}
