using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Northgate.Domain.Policies;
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

    public DbSet<Policy> Policies => Set<Policy>();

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
            b.Ignore(q => q.PolicyNumber); // Issued is derived from the Policy navigation.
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

        modelBuilder.Entity<Policy>(b =>
        {
            b.ToTable("Policies");
            b.HasKey(p => p.Id);
            b.Property(p => p.PolicyNumber).HasMaxLength(20).IsRequired();
            b.HasIndex(p => p.PolicyNumber).IsUnique();
            b.Ignore(p => p.QuoteNumber);
            b.HasOne(p => p.Quote).WithOne(q => q.Policy).HasForeignKey<Policy>(p => p.QuoteId).IsRequired().OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(p => p.QuoteId).IsUnique(); // a quote becomes at most one policy (A21)
            b.Property(p => p.BusinessName).HasMaxLength(200).IsRequired();
            b.Property(p => p.BusinessNameSearch).HasMaxLength(200).IsRequired();
            b.Property(p => p.BusinessType).HasConversion<string>().HasMaxLength(20);
            b.ComplexProperty(p => p.Term, t =>
            {
                t.Property(x => x.Start).HasColumnName("TermStart");
                t.Property(x => x.End).HasColumnName("TermEnd");
            });
            b.Property(p => p.IssuedBy).HasMaxLength(100).IsRequired();
            b.Property(p => p.Version).IsConcurrencyToken();
            b.HasIndex(p => new { p.IssuedAt, p.Id });
            b.HasMany(p => p.Versions).WithOne().HasForeignKey("PolicyId").IsRequired().OnDelete(DeleteBehavior.Restrict);
            b.HasMany(p => p.Movements).WithOne().HasForeignKey("PolicyId").IsRequired().OnDelete(DeleteBehavior.Restrict);
            b.Navigation(p => p.Versions).UsePropertyAccessMode(PropertyAccessMode.Field);
            b.Navigation(p => p.Movements).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelBuilder.Entity<PolicyVersion>(b =>
        {
            b.ToTable("PolicyVersions");
            b.HasKey(v => v.Id);
            b.Property(v => v.InsuredValue).HasPrecision(18, 2);
            b.Property(v => v.AnnualPremium).HasPrecision(18, 2);
            b.Property(v => v.RecordedBy).HasMaxLength(100).IsRequired();
            b.HasIndex("PolicyId", nameof(PolicyVersion.VersionNumber)).IsUnique();
        });

        modelBuilder.Entity<PremiumMovement>(b =>
        {
            b.ToTable("PremiumMovements");
            b.HasKey(m => m.Id);
            b.Property(m => m.Type).HasConversion<string>().HasMaxLength(20);
            b.Property(m => m.Amount).HasPrecision(18, 2);
            b.Property(m => m.RecordedBy).HasMaxLength(100).IsRequired();
            b.Property(m => m.Reason).HasMaxLength(500).IsRequired();
        });
    }
}
