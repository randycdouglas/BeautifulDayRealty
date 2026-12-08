using BeautifulDay.Web.Data;

namespace BeautifulDay.Web.Common;

public static class TeamText
{
    /// <summary>"A", "A and B" or "A, B and C".</summary>
    public static string JoinNames(IReadOnlyList<string> names) => names.Count switch
    {
        0 => "",
        1 => names[0],
        _ => string.Join(", ", names.Take(names.Count - 1)) + " and " + names[^1],
    };

    /// <summary>
    /// The /our-team description (T-10): the stored one, unless it names an agent who is not public; then a sentence naming only public agents.
    /// </summary>
    public static string OurTeamDescription(SiteSnapshot snap)
    {
        var stored = snap.Page("our-team")?.MetaDescription ?? "";
        var hidden = snap.Agents.Where(a => !a.IsPublic());
        var namesHidden = hidden.Any(a => a.Name.Length > 0 && stored.Contains(a.Name, StringComparison.OrdinalIgnoreCase));
        if (!namesHidden && stored.Length > 0) return stored;
        return $"Meet {JoinNames(snap.PublicAgents.Select(a => a.Name).ToList())} at Beautiful Day Realty in Houma.";
    }
}

/// <summary>Wording for the admin Team screens.</summary>
public static class TeamAdmin
{
    /// <summary>What is missing before an agent can be public (empty when nothing is). The same checks run when approving and as the public backstop.</summary>
    public static List<string> Problems(Agent a)
    {
        var problems = new List<string>();
        if (string.IsNullOrWhiteSpace(a.Name)) problems.Add("The name is blank.");
        if (string.IsNullOrWhiteSpace(a.Role)) problems.Add("The role is blank.");
        if (a.PhotoMedia is null) problems.Add("No card portrait is chosen.");
        else if (!Agent.PortraitOk(a.PhotoMedia)) problems.Add("The card portrait is not acceptable: it needs a description, must not be decorative, and must come from the agent or a photographer (not stock or unknown).");
        if (a.ProfilePhotoMedia is not null && !Agent.PortraitOk(a.ProfilePhotoMedia)) problems.Add("The profile portrait is not acceptable: choose another, or none.");
        return problems;
    }

    public static string Status(Agent a) =>
        a.IsPublic() ? "Public"
        : !a.Approved ? "Hidden (not approved)"
        : "Approved but not shown: " + string.Join(" ", Problems(a));

    public static string PhoneStatus(Agent a) =>
        string.IsNullOrWhiteSpace(a.Phone) ? "none"
        : a.PhoneVerified ? "verified, shown" : "not verified, not shown";
}
