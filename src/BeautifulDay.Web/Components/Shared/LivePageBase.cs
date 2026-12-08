using BeautifulDay.Web.Common;
using BeautifulDay.Web.Data;
using Microsoft.AspNetCore.Components;

namespace BeautifulDay.Web.Components.Shared;

/// <summary>
/// Base for public pages that belong to a <c>SitePage</c>. A page that is not live (unpublished, or not built yet)
/// answers 404 through the router's not-found page; its markup is guarded by <see cref="Found"/>.
/// </summary>
public abstract class LivePageBase : ComponentBase
{
    [Inject] protected SiteContent Content { get; set; } = default!;
    [Inject] protected ILiveRoutes Routes { get; set; } = default!;
    [Inject] protected NavigationManager Navigation { get; set; } = default!;
    [Inject] protected DraftPreview Drafts { get; set; } = default!;

    /// <summary>The <c>SitePage.Key</c> of this page.</summary>
    protected abstract string PageKey { get; }

    protected SiteSnapshot Snap { get; private set; } = SiteSnapshot.Empty;
    protected bool Found { get; private set; }

    /// <summary>The hero photograph chosen in admin for this page, or null (text-only hero).</summary>
    protected MediaImage? HeroImage { get; private set; }

    protected override async Task OnInitializedAsync()
    {
        Snap = await Content.GetAsync();
        if (!await Routes.IsLiveAsync(PageKey))
        {
            Navigation.NotFound();
            return;
        }
        Found = true;
        HeroImage = Snap.Page(PageKey)?.HeroMedia is { } media ? MediaImage.From(media) : null;
        await OnLoadedAsync();
    }

    protected virtual Task OnLoadedAsync() => Task.CompletedTask;

    /// <summary>Seeded block text, or null when blank.</summary>
    protected string? B(string key) => Snap.Block(key);
}
