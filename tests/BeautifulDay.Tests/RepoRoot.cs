namespace BeautifulDay.Tests;

public static class RepoRoot
{
    private static readonly Lazy<string> Root = new(Find);

    public static string Path => Root.Value;

    public static string Combine(params string[] parts) =>
        System.IO.Path.Combine([Path, .. parts]);

    private static string Find()
    {
        // Walk up from the test binaries; fall back to BDR_REPO_ROOT (covers --artifacts-path builds).
        foreach (var start in new[] { AppContext.BaseDirectory, Environment.GetEnvironmentVariable("BDR_REPO_ROOT") ?? "" }.Where(Directory.Exists))
        {
            var dir = new DirectoryInfo(start);
            while (dir is not null)
            {
                if (File.Exists(System.IO.Path.Combine(dir.FullName, "BeautifulDayRealty.slnx")))
                {
                    return dir.FullName;
                }
                dir = dir.Parent;
            }
        }
        throw new InvalidOperationException("BeautifulDayRealty.slnx not found above " + AppContext.BaseDirectory);
    }
}
