using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Northgate.Domain.Policies;
using Northgate.Domain.Quotes;
using Northgate.Domain.Rating;

namespace Northgate.Api.Infrastructure;

/// <summary>
/// Demo data loaded at startup when <c>Seed:Enabled</c> is true and the database has no quotes or policies (design D2).
/// All names are fictional. Past policies are built with the domain at a past date (the API refuses backdated issue, so only the
/// seed can do it) and still reach the database through the same inserts, so the ledger stays append-only.
/// </summary>
public static class DemoSeed
{
    private const string PolicyPrefix = "NGC";
    private const string QuotePrefix = "Q";
    private const string Agent = "demo-agent";

    public static async Task RunAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var provider = scope.ServiceProvider;
        if (!provider.GetRequiredService<IConfiguration>().GetValue<bool>("Seed:Enabled")) return;

        var db = provider.GetRequiredService<NorthgateDbContext>();
        if (await db.Quotes.AnyAsync(ct) || await db.Policies.AnyAsync(ct)) return;

        var today = provider.GetRequiredService<BusinessClock>().Today;
        var now = provider.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;
        var options = provider.GetRequiredService<IOptions<QuoteReviewOptions>>().Value;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Oldest first, so that ids and numbers follow the chronology. Past policies: quote created and issued on their start date.
        var expired1 = await IssueAsync(today.AddDays(-400), "Lighthouse Row Stationery", BusinessType.Office, 80_000m);
        var expired2 = await IssueAsync(today.AddDays(-380), "Copper Kettle Diner", BusinessType.Restaurant, 150_000m);
        var active1 = await IssueAsync(today, "Willow Creek Books", BusinessType.RetailShop, 200_000m);
        active1.Endorse(250_000m, today, "Stock extension", today, now, Agent);
        await IssueAsync(today, "Tidewater Studio", BusinessType.Office, 120_000m, startOffset: 7);
        var cancelled = await IssueAsync(today, "Quarry Hill Workshop", BusinessType.Workshop, 300_000m);
        cancelled.Cancel(today.AddDays(60), "Business closed", today, now, Agent);
        await db.SaveChangesAsync(ct);

        await CreateQuoteAsync(today, "Seaside Kiosk", BusinessType.RetailShop, 60_000m);
        await CreateQuoteAsync(today, "Granite Peak Workshop", BusinessType.Workshop, 900_000m); // above the hazardous threshold: PendingReview
        await transaction.CommitAsync(ct);

        provider.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DemoSeed))
            .LogInformation("Demo seed loaded: 7 quotes, 5 policies.");

        async Task<Quote> CreateQuoteAsync(DateOnly on, string name, BusinessType type, decimal value, int startOffset = 14)
        {
            var number = await NumberAllocator.NextAsync(db, transaction, QuotePrefix, on.Year, ct);
            var recordedAt = RecordedAt(on, now, today);
            var quote = Quote.Create($"{QuotePrefix}-{on.Year:D4}-{number:D6}", name, type, value, on.AddDays(startOffset), on, recordedAt, Agent, options);
            db.Quotes.Add(quote);
            await db.SaveChangesAsync(ct);
            return quote;
        }

        async Task<Policy> IssueAsync(DateOnly on, string name, BusinessType type, decimal value, int startOffset = 0)
        {
            var quote = await CreateQuoteAsync(on, name, type, value, startOffset);
            var number = await NumberAllocator.NextAsync(db, transaction, PolicyPrefix, on.Year, ct);
            var policy = Policy.Issue(quote, $"{PolicyPrefix}-{on.Year:D4}-{number:D6}", on, RecordedAt(on, now, today), Agent);
            db.Policies.Add(policy);
            await db.SaveChangesAsync(ct);
            return policy;
        }
    }

    /// <summary>The current instant for today's data, otherwise 09:00 UTC on the given date.</summary>
    private static DateTime RecordedAt(DateOnly on, DateTime now, DateOnly today) =>
        on == today ? now : on.ToDateTime(new TimeOnly(9, 0), DateTimeKind.Utc);
}
