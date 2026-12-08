namespace BeautifulDay.Web.Common;

/// <summary>
/// <c>Content:ShowDrafts</c> (ARCHITECTURE section 3): lets the owner review unpublished sections in Development.
/// The key is read only when the environment is Development; in any other environment it has no effect.
/// </summary>
public sealed class DraftPreview(IHostEnvironment env, IConfiguration config)
{
    public bool Enabled { get; } = env.IsDevelopment() && config.GetValue<bool>("Content:ShowDrafts");
}
