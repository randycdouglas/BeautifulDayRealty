using System.ComponentModel.DataAnnotations;

namespace BeautifulDay.Web.Data;

public abstract class Entity
{
    public int Id { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
}

/// <summary>Single-row brokerage settings (BD section 4). Blank text means "do not render".</summary>
public class SiteSettings : Entity
{
    [MaxLength(200)] public string LegalName { get; set; } = "";
    [MaxLength(200)] public string DisplayName { get; set; } = "";
    [MaxLength(300)] public string Tagline { get; set; } = "";
    [MaxLength(200)] public string Street { get; set; } = "";
    [MaxLength(100)] public string City { get; set; } = "";
    [MaxLength(50)] public string State { get; set; } = "";
    [MaxLength(20)] public string Postal { get; set; } = "";
    public string AreasServedText { get; set; } = "";
    [MaxLength(50)] public string Phone { get; set; } = "";
    public bool PhoneVerified { get; set; }
    [MaxLength(200)] public string Email { get; set; } = "";
    public string HoursText { get; set; } = "";
    [MaxLength(500)] public string LicenseText { get; set; } = "";
    [MaxLength(500)] public string EqualHousingText { get; set; } = "";
    [MaxLength(1000)] public string LeadNotifyEmails { get; set; } = "";
    public bool SendAcknowledgements { get; set; }
    public bool NewsletterEnabled { get; set; }
    [MaxLength(50)] public string PrivacyVersion { get; set; } = "";
    [MaxLength(300)] public string FacebookUrl { get; set; } = "";
    [MaxLength(300)] public string InstagramUrl { get; set; } = "";
    [MaxLength(300)] public string GoogleBusinessProfileUrl { get; set; } = "";
    [MaxLength(300)] public string SearchBaseUrl { get; set; } = "";
    [MaxLength(100)] public string SearchAccountKey { get; set; } = "";
    public bool SearchSendReturnUrl { get; set; } = true;
    public bool AnalyticsSnippetEnabled { get; set; }
}

public class SitePage : Entity
{
    [MaxLength(50)] public string Key { get; set; } = "";
    [MaxLength(200)] public string Title { get; set; } = "";
    [MaxLength(500)] public string MetaDescription { get; set; } = "";
    public int? HeroMediaId { get; set; }
    public Media? HeroMedia { get; set; }
    /// <summary>Photograph for this page's card on the home page (V1.5); falls back to <see cref="HeroMediaId"/>.</summary>
    public int? CardMediaId { get; set; }
    public Media? CardMedia { get; set; }
    public bool Published { get; set; } = true;
}

public class ContentBlock : Entity
{
    [MaxLength(100)] public string Key { get; set; } = "";
    public string Text { get; set; } = "";
}

/// <summary>
/// An uploaded photograph. <see cref="FileName"/> is the random base name (32 hex characters); the derivatives are
/// <c>{FileName}-{width}.webp</c> in the media folder, at the widths <c>MediaWidths.For(Width)</c> gives.
/// <see cref="Width"/> and <see cref="Height"/> are those of the original after orientation. <see cref="Bytes"/> is the
/// size of the upload; <see cref="ContentType"/> is the detected type of the upload.
/// </summary>
public class Media : Entity
{
    [MaxLength(200)] public string FileName { get; set; } = "";
    [MaxLength(100)] public string ContentType { get; set; } = "";
    public long Bytes { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    [MaxLength(500)] public string Alt { get; set; } = "";
    public bool IsDecorative { get; set; }

    /// <summary>Where the photograph came from (V1.9). <see cref="MediaSource.Unknown"/> is shown on the dashboard when the photograph is in use.</summary>
    public MediaSource Source { get; set; } = MediaSource.Unknown;
    [MaxLength(200)] public string Credit { get; set; } = "";
    [MaxLength(500)] public string SourceUrl { get; set; } = "";
    [MaxLength(100)] public string License { get; set; } = "";
    public DateOnly? AcquiredOn { get; set; }
    [MaxLength(500)] public string RightsNote { get; set; } = "";
}

public enum MediaSource
{
    Unknown = 0,
    OwnerSupplied = 1,
    Commissioned = 2,
    Stock = 3,
}

/// <summary>A question and answer shown on one page (BD section 4). Only published rows render.</summary>
public class Faq : Entity
{
    [MaxLength(50)] public string PageKey { get; set; } = "";
    [MaxLength(300)] public string Question { get; set; } = "";
    public string Answer { get; set; } = "";
    public int SortOrder { get; set; }
    public bool Published { get; set; } = true;
}

/// <summary>Records that a named list set (for example <c>faq-1</c>) has been offered to the seeder once (D1.1).</summary>
public class SeedSet
{
    public int Id { get; set; }
    [MaxLength(64)] public string Name { get; set; } = "";
    public DateTime AppliedUtc { get; set; }
}
