using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ReviewPilot.Api.Data;

public class ReviewPilotDb(DbContextOptions<ReviewPilotDb> options) : DbContext(options), IDataProtectionKeyContext
{
    /// <summary>Provider and naming, shared by the app, the tests and migrations.</summary>
    public static DbContextOptionsBuilder Configure(DbContextOptionsBuilder options, string connectionString) =>
        options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention();

    public DbSet<StoredReview> Reviews { get; set; }

    /// <summary>The keys that protect the sign-in cookie.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var review = modelBuilder.Entity<StoredReview>();
        review.Property(x => x.Owner).HasMaxLength(100);
        review.Property(x => x.HeadSha).HasMaxLength(40);
        review.Property(x => x.Model).HasMaxLength(100);
        review.Property(x => x.PromptVersion).HasMaxLength(8);
        review.Property(x => x.Repo).HasMaxLength(100);
        review.HasIndex(x => new { x.Owner, x.Repo, x.PullRequestNumber });
        review.OwnsMany(x => x.Findings, y => y.ToJson());
        review.OwnsMany(x => x.Comments, y => y.ToJson());
        base.OnModelCreating(modelBuilder);
    }
}
