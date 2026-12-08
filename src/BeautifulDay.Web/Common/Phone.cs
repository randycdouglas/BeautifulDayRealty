namespace BeautifulDay.Web.Common;

public static class Phone
{
    /// <summary>The <c>tel:</c> link for a phone number as typed: digits only, with a leading plus kept.</summary>
    public static string TelHref(string phone)
    {
        var p = phone.Trim();
        return "tel:" + (p.StartsWith('+') ? "+" : "") + new string(p.Where(char.IsAsciiDigit).ToArray());
    }
}
