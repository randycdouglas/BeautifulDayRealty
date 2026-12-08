using Microsoft.EntityFrameworkCore;

namespace BeautifulDay.Web.Data;

public class SiteDbContext(DbContextOptions<SiteDbContext> options) : DbContext(options)
{
    public DbSet<SiteSettings> SiteSettings => Set<SiteSettings>();
    public DbSet<SitePage> SitePages => Set<SitePage>();
    public DbSet<ContentBlock> ContentBlocks => Set<ContentBlock>();
    public DbSet<Media> Media => Set<Media>();
    public DbSet<Faq> Faqs => Set<Faq>();
    public DbSet<SeedSet> SeedSets => Set<SeedSet>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<SitePage>().HasIndex(p => p.Key).IsUnique();
        b.Entity<SitePage>().HasOne(p => p.HeroMedia).WithMany().HasForeignKey(p => p.HeroMediaId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<ContentBlock>().HasIndex(c => c.Key).IsUnique();
        b.Entity<SeedSet>().HasIndex(s => s.Name).IsUnique();
        b.Entity<Faq>().HasIndex(f => new { f.PageKey, f.SortOrder });
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        Stamp();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        Stamp();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void Stamp()
    {
        var now = DateTime.UtcNow;
        foreach (var e in ChangeTracker.Entries<Entity>())
        {
            if (e.State == EntityState.Added) { e.Entity.CreatedUtc = now; e.Entity.UpdatedUtc = now; }
            else if (e.State == EntityState.Modified) { e.Entity.UpdatedUtc = now; }
        }
    }
}
