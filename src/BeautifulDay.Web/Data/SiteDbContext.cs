using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace BeautifulDay.Web.Data;

/// <summary>Site content plus ASP.NET Core Identity (admin users only; role <c>Admin</c>).</summary>
public class SiteDbContext(DbContextOptions<SiteDbContext> options) : IdentityDbContext<IdentityUser>(options)
{
    public DbSet<SiteSettings> SiteSettings => Set<SiteSettings>();
    public DbSet<SitePage> SitePages => Set<SitePage>();
    public DbSet<ContentBlock> ContentBlocks => Set<ContentBlock>();
    public DbSet<Media> Media => Set<Media>();
    public DbSet<Faq> Faqs => Set<Faq>();
    public DbSet<Agent> Agents => Set<Agent>();
    public DbSet<SeedSet> SeedSets => Set<SeedSet>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.Entity<Media>().HasIndex(m => m.FileName).IsUnique();
        b.Entity<SitePage>().HasIndex(p => p.Key).IsUnique();
        b.Entity<SitePage>().HasOne(p => p.HeroMedia).WithMany().HasForeignKey(p => p.HeroMediaId).OnDelete(DeleteBehavior.SetNull);
        b.Entity<SitePage>().HasOne(p => p.CardMedia).WithMany().HasForeignKey(p => p.CardMediaId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<ContentBlock>().HasIndex(c => c.Key).IsUnique();
        b.Entity<SeedSet>().HasIndex(s => s.Name).IsUnique();
        b.Entity<Faq>().HasIndex(f => new { f.PageKey, f.SortOrder });
        b.Entity<Agent>().HasIndex(a => a.Slug).IsUnique();
        // Two set-null paths to one table are refused by SQL Server; MediaDelete clears these in code.
        b.Entity<Agent>().HasOne(a => a.PhotoMedia).WithMany().HasForeignKey(a => a.PhotoMediaId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<Agent>().HasOne(a => a.ProfilePhotoMedia).WithMany().HasForeignKey(a => a.ProfilePhotoMediaId).OnDelete(DeleteBehavior.NoAction);
        b.Entity<Media>().Property(m => m.FocusX).HasDefaultValue(50).HasSentinel(-1); // 0 is a real value (left edge)
        b.Entity<Media>().Property(m => m.FocusY).HasDefaultValue(50).HasSentinel(-1);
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
