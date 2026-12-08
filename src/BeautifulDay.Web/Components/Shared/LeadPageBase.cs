using Microsoft.AspNetCore.Components;

namespace BeautifulDay.Web.Components.Shared;

/// <summary>Base for the four pages that carry a <see cref="LeadForm"/>: reads the query values the form may use (S6 section 4.1).</summary>
public abstract class LeadPageBase : LivePageBase
{
    [SupplyParameterFromQuery(Name = "interest")] public string? InterestQuery { get; set; }
    [SupplyParameterFromQuery(Name = "agent")] public string? AgentQuery { get; set; }
    [SupplyParameterFromQuery(Name = "utm_source")] public string? UtmSourceQuery { get; set; }
    [SupplyParameterFromQuery(Name = "utm_medium")] public string? UtmMediumQuery { get; set; }
    [SupplyParameterFromQuery(Name = "utm_campaign")] public string? UtmCampaignQuery { get; set; }
}
