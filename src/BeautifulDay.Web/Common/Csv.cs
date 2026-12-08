using System.Text;

namespace BeautifulDay.Web.Common;

/// <summary>RFC 4180 writer with a spreadsheet formula-injection guard (S6 section 7.4).</summary>
public static class Csv
{
    /// <summary>A cell whose first character is = + - @ tab or carriage return is prefixed with a single quote, so a spreadsheet never runs it.</summary>
    public static string Guard(string? value)
    {
        value ??= "";
        return value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r' ? "'" + value : value;
    }

    public static string Cell(string? value)
    {
        var text = Guard(value);
        return text.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? "\"" + text.Replace("\"", "\"\"") + "\"" : text;
    }

    public static string Row(IEnumerable<string?> cells) => string.Join(',', cells.Select(Cell));

    /// <summary>Header and rows joined with CRLF, ending with CRLF.</summary>
    public static string Table(IEnumerable<string?> header, IEnumerable<IEnumerable<string?>> rows)
    {
        var sb = new StringBuilder();
        sb.Append(Row(header)).Append("\r\n");
        foreach (var row in rows) sb.Append(Row(row)).Append("\r\n");
        return sb.ToString();
    }
}
