using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Northgate.Domain.Quotes;

namespace Northgate.Api.Infrastructure;

/// <summary>Next number of a sequence (design D6), one row per prefix and year.</summary>
public sealed class NumberSequence
{
    public string Prefix { get; set; } = null!;
    public int Year { get; set; }
    public int LastValue { get; set; }
}

public class NorthgateDbContext(DbContextOptions<NorthgateDbContext> options) : DbContext(options)
{
    public DbSet<Quote> Quotes => Set<Quote>();

    public DbSet<NumberSequence> NumberSequences => Set<NumberSequence>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<NumberSequence>(b =>
        {
            b.ToTable("NumberSequences");
            b.HasKey(s => new { s.Prefix, s.Year });
            b.Property(s => s.Prefix).HasMaxLength(10);
        });

        modelBuilder.Entity<Quote>(b =>
        {
            b.ToTable("Quotes");
            b.HasKey(q => q.Id);
            b.Property(q => q.QuoteNumber).HasMaxLength(20).IsRequired();
            b.HasIndex(q => q.QuoteNumber).IsUnique();
            b.Property(q => q.BusinessName).HasMaxLength(200).IsRequired();
            b.Property(q => q.BusinessType).HasConversion<string>().HasMaxLength(20);
            b.Property(q => q.InsuredValue).HasPrecision(18, 2);
            b.Property(q => q.AnnualPremium).HasPrecision(18, 2);
            b.Property(q => q.CreatedBy).HasMaxLength(100).IsRequired();
            b.Ignore(q => q.ValidUntil);
            b.Ignore(q => q.PolicyNumber); // Issued is derived from the policy (task group 6).
            b.Property(q => q.Version).IsConcurrencyToken();
            b.HasIndex(q => new { q.CreatedAt, q.Id });

            b.Property(q => q.ReviewReasons)
                .HasColumnType("jsonb")
                .HasConversion(
                    v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
                    v => JsonSerializer.Deserialize<List<ReviewReason>>(v, (JsonSerializerOptions?)null)!,
                    new ValueComparer<IReadOnlyList<ReviewReason>>(
                        (a, c) => a!.SequenceEqual(c!),
                        v => v.Aggregate(0, (h, r) => HashCode.Combine(h, r.GetHashCode())),
                        v => v.ToList()));

            b.ComplexProperty(q => q.ReviewDecision, d =>
            {
                d.Property(x => x.Outcome).HasColumnName("ReviewOutcome").HasConversion<string>().HasMaxLength(20);
                d.Property(x => x.DecidedBy).HasColumnName("ReviewedBy").HasMaxLength(100);
                d.Property(x => x.DecidedAt).HasColumnName("ReviewedAt");
                d.Property(x => x.Reason).HasColumnName("ReviewReason").HasMaxLength(500);
            });
        });
    }
}
