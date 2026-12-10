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

    /// <summary>Which part stays in view when the photograph is cropped to fit (S4): 0, 25, 50, 75 or 100 percent, left to right.</summary>
    public int FocusX { get; set; } = 50;
    /// <summary>Top to bottom; see <see cref="FocusX"/>.</summary>
    public int FocusY { get; set; } = 50;

    public static readonly IReadOnlyList<int> FocusSteps = [0, 25, 50, 75, 100];
}

public enum MediaSource
{
    Unknown = 0,
    OwnerSupplied = 1,
    Commissioned = 2,
    Stock = 3,
}

/// <summary>
/// A person on the team page (S4). Nothing about an agent is public until she is approved in admin; <see cref="IsPublic"/> is the one rule every reader uses.
/// There is deliberately no field for statistics, ratings, sales, awards or years of experience.
/// </summary>
public class Agent : Entity
{
    [MaxLength(200)] public string Name { get; set; } = "";
    [MaxLength(100)] public string Slug { get; set; } = "";
    [MaxLength(100)] public string Role { get; set; } = "";
    public string Bio { get; set; } = "";
    /// <summary>One area per line.</summary>
    public string AreasText { get; set; } = "";
    [MaxLength(50)] public string Phone { get; set; } = "";
    public bool PhoneVerified { get; set; }
    /// <summary>Routing only (S6); never rendered.</summary>
    [MaxLength(200)] public string Email { get; set; } = "";
    [MaxLength(300)] public string LicenseText { get; set; } = "";
    public int? PhotoMediaId { get; set; }
    public Media? PhotoMedia { get; set; }
    public int? ProfilePhotoMediaId { get; set; }
    public Media? ProfilePhotoMedia { get; set; }
    public bool IsBroker { get; set; }
    public int SortOrder { get; set; }
    public bool Approved { get; set; }
    [MaxLength(500)] public string MetaDescription { get; set; } = "";

    /// <summary>A photograph that may be shown as a person's portrait: informative, described, and from the person or a photographer, never stock or unknown.</summary>
    public static bool PortraitOk(Media? m) =>
        m is not null && !m.IsDecorative && !string.IsNullOrWhiteSpace(m.Alt) && (m.Source == MediaSource.OwnerSupplied || m.Source == MediaSource.Commissioned);

    /// <summary>The single rule that decides whether an agent is public.</summary>
    public bool IsPublic() => Approved && !string.IsNullOrWhiteSpace(Name) && !string.IsNullOrWhiteSpace(Role) && PortraitOk(PhotoMedia);

    /// <summary>The larger portrait: the profile portrait when it is acceptable, otherwise the card portrait.</summary>
    public Media? FeaturePortrait() => PortraitOk(ProfilePhotoMedia) ? ProfilePhotoMedia : PhotoMedia;

    /// <summary>The first whitespace-separated word of the name.</summary>
    public string GetFirstName() => Name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? Name;

    /// <summary>The non-blank lines of <see cref="AreasText"/>.</summary>
    public IReadOnlyList<string> GetAreas() => AreasText.Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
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

public enum LeadKind { Contact, Valuation, Showing, RelocationGuide, Listing }
public enum LeadStatus { New, Contacted, Closed, Spam }
public enum LeadInterest { None, Buy, Sell, Relocate, Rentals, Other }
public enum PreferredContact { None, Email, Call, Text }
public enum OutboxPurpose { Notify, Agent, Ack }

/// <summary>An inquiry sent through one of the four public forms (S6). No IP address, score or marketing-consent column exists by design (L-4).</summary>
public class Lead : Entity
{
    /// <summary>From the form token; a repeated post of the same rendered form never creates a second row.</summary>
    public Guid SubmissionId { get; set; }
    public LeadKind Kind { get; set; }
    public LeadStatus Status { get; set; } = LeadStatus.New;
    /// <summary>Blank, <c>honeypot</c>, <c>fast</c> or <c>token</c>.</summary>
    [MaxLength(20)] public string SpamReason { get; set; } = "";
    public int? AgentId { get; set; }
    public Agent? Agent { get; set; }
    public LeadInterest Interest { get; set; }
    [MaxLength(200)] public string Name { get; set; } = "";
    [MaxLength(200)] public string Email { get; set; } = "";
    [MaxLength(50)] public string Phone { get; set; } = "";
    public PreferredContact PreferredContact { get; set; }
    public string Message { get; set; } = "";
    /// <summary>JSON object of the kind-specific fields, keyed by field id; never holds a blank field.</summary>
    public string Extra { get; set; } = "";
    [MaxLength(200)] public string SourcePath { get; set; } = "";
    [MaxLength(200)] public string ReferrerHost { get; set; } = "";
    [MaxLength(100)] public string UtmSource { get; set; } = "";
    [MaxLength(100)] public string UtmMedium { get; set; } = "";
    [MaxLength(100)] public string UtmCampaign { get; set; } = "";
    [MaxLength(1000)] public string ConsentText { get; set; } = "";
    [MaxLength(50)] public string PrivacyVersion { get; set; } = "";
    /// <summary>Admin only.</summary>
    public string Notes { get; set; } = "";
    public List<OutboxEmail> Outbox { get; set; } = [];
}

/// <summary>A mail waiting to go out for a lead (S6). Holds no subject or body: the text is composed from the lead at send time (L-5).</summary>
public class OutboxEmail : Entity
{
    public int LeadId { get; set; }
    public Lead? Lead { get; set; }
    public OutboxPurpose Purpose { get; set; }
    /// <summary>Comma-separated addresses, resolved when the row is created.</summary>
    [MaxLength(1000)] public string To { get; set; } = "";
    public int Attempts { get; set; }
    /// <summary>When the next attempt is due; also the lease while a send is in progress.</summary>
    public DateTime NextAttemptUtc { get; set; }
    public DateTime? SentUtc { get; set; }
    public DateTime? FailedUtc { get; set; }
    [MaxLength(500)] public string LastError { get; set; } = "";
}
