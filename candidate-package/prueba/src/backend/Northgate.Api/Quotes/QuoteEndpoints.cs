using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using Northgate.Api.Common;
using Northgate.Api.Infrastructure;
using Northgate.Domain;
using Northgate.Domain.Quotes;
using Northgate.Domain.Rating;

namespace Northgate.Api.Quotes;

public static class QuoteEndpoints
{
    private const string QuotePrefix = "Q";

    public static IServiceCollection AddQuotes(this IServiceCollection services)
    {
        services.AddOptions<QuoteReviewOptions>()
            .BindConfiguration(QuoteReviewOptions.SectionName)
            .Validate(QuoteReviewOptions.IsValid, "QuoteReview options are invalid.")
            .ValidateOnStart();
        services.AddScoped<IValidator<CreateQuoteRequest>, CreateQuoteRequestValidator>();
        services.AddScoped<IValidator<ReviewDecisionRequest>, ReviewDecisionRequestValidator>();
        services.AddScoped<IValidator<ListQuotesQuery>, ListQuotesQueryValidator>();
        return services;
    }

    public static IEndpointRouteBuilder MapQuotes(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/quotes");
        group.MapPost("/", CreateAsync).RequireAgent().Validate<CreateQuoteRequest>();
        group.MapGet("/", ListAsync).Validate<ListQuotesQuery>();
        group.MapGet("/{quoteNumber}", GetAsync);
        group.MapPost("/{quoteNumber}/approve", (string quoteNumber, ReviewDecisionRequest request, HttpContext http, NorthgateDbContext db,
                BusinessClock clock, TimeProvider time, CancellationToken ct) =>
            DecideAsync(quoteNumber, request, http, db, clock, time, approve: true, ct)).RequireAgent().Validate<ReviewDecisionRequest>();
        group.MapPost("/{quoteNumber}/reject", (string quoteNumber, ReviewDecisionRequest request, HttpContext http, NorthgateDbContext db,
                BusinessClock clock, TimeProvider time, CancellationToken ct) =>
            DecideAsync(quoteNumber, request, http, db, clock, time, approve: false, ct)).RequireAgent().Validate<ReviewDecisionRequest>();
        return app;
    }

    private static async Task<IResult> CreateAsync(CreateQuoteRequest request, HttpContext http, NorthgateDbContext db, BusinessClock clock,
        TimeProvider time, IOptions<QuoteReviewOptions> review, CancellationToken ct)
    {
        var today = clock.Today;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // One atomic statement (design D6): concurrent requests serialize on the row and never share a number.
        // A raw command is used because EF would wrap an INSERT ... RETURNING in a subquery.
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.Transaction = transaction.GetDbTransaction();
        command.CommandText = """
            INSERT INTO "NumberSequences" ("Prefix", "Year", "LastValue") VALUES (@prefix, @year, 1)
            ON CONFLICT ("Prefix", "Year") DO UPDATE SET "LastValue" = "NumberSequences"."LastValue" + 1
            RETURNING "LastValue"
            """;
        AddParameter(command, "prefix", QuotePrefix);
        AddParameter(command, "year", today.Year);
        var number = Convert.ToInt32(await command.ExecuteScalarAsync(ct));

        var quote = Quote.Create($"{QuotePrefix}-{today.Year:D4}-{number:D6}", request.BusinessName!.Trim(),
            Enum.Parse<BusinessType>(request.BusinessType!), request.InsuredValue!.Value, request.StartDate!.Value,
            today, time.GetUtcNow().UtcDateTime, http.GetAgent(), review.Value);
        db.Quotes.Add(quote);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return Results.Created($"/api/quotes/{quote.QuoteNumber}", QuoteResponse.From(quote, today));
    }

    private static void AddParameter(System.Data.Common.DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }

    private static async Task<IResult> GetAsync(string quoteNumber, NorthgateDbContext db, BusinessClock clock, CancellationToken ct)
    {
        var quote = await FindAsync(db, quoteNumber, track: false, ct);
        return Results.Ok(QuoteResponse.From(quote, clock.Today));
    }

    private static async Task<IResult> ListAsync([AsParameters] ListQuotesQuery query, NorthgateDbContext db, BusinessClock clock, CancellationToken ct)
    {
        var today = clock.Today;
        var page = query.Page is null ? 1 : ListQuotesQueryValidator.Parse(query.Page);
        var pageSize = query.PageSize is null ? ListQuotesQueryValidator.DefaultPageSize : ListQuotesQueryValidator.Parse(query.PageSize);

        var quotes = db.Quotes.AsNoTracking();
        if (!string.IsNullOrEmpty(query.Status)) quotes = quotes.WhereStatus(Enum.Parse<QuoteStatus>(query.Status), today);

        var totalCount = await quotes.CountAsync(ct);
        var items = await quotes.OrderByDescending(q => q.CreatedAt).ThenByDescending(q => q.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        return Results.Ok(new QuotePageResponse(page, pageSize, totalCount, (totalCount + pageSize - 1) / pageSize,
            items.Select(q => QuoteResponse.From(q, today)).ToList()));
    }

    private static async Task<IResult> DecideAsync(string quoteNumber, ReviewDecisionRequest request, HttpContext http, NorthgateDbContext db,
        BusinessClock clock, TimeProvider time, bool approve, CancellationToken ct)
    {
        var today = clock.Today;
        var quote = await FindAsync(db, quoteNumber, track: true, ct);
        var agent = http.GetAgent();
        var reason = request.Reason!.Trim();
        var decidedAt = time.GetUtcNow().UtcDateTime;

        if (approve) quote.Approve(agent, reason, today, decidedAt);
        else quote.Reject(agent, reason, today, decidedAt);

        await db.SaveChangesAsync(ct); // a stale Version raises DbUpdateConcurrencyException -> 409 CONFLICT
        return Results.Ok(QuoteResponse.From(quote, today));
    }

    private static async Task<Quote> FindAsync(NorthgateDbContext db, string quoteNumber, bool track, CancellationToken ct)
    {
        var notFound = new NotFoundException($"Quote {quoteNumber} was not found.");
        if (!QuoteNumberFormat.IsValid(quoteNumber)) throw notFound;
        var quotes = track ? db.Quotes : db.Quotes.AsNoTracking();
        return await quotes.FirstOrDefaultAsync(q => q.QuoteNumber == quoteNumber, ct) ?? throw notFound;
    }
}

internal static class QuoteNumberFormat
{
    public static bool IsValid(string value) =>
        value.Length == 13 && value[0] == 'Q' && value[1] == '-' && value[6] == '-'
        && value.Where((c, i) => i is not (0 or 1 or 6)).All(c => c is >= '0' and <= '9');
}

internal static class QuoteQueries
{
    /// <summary>Translates a derived status to the same conditions as <see cref="Quote.StatusOn"/> (design D6).</summary>
    public static IQueryable<Quote> WhereStatus(this IQueryable<Quote> quotes, QuoteStatus status, DateOnly today)
    {
        var lastExpiredCreation = today.AddDays(-RatingConstants.QuoteValidityDays - 1); // CreatedOn <= this means today > CreatedOn + 30
        // Issued needs the policy table (task group 6): until then no quote is Issued.
        return status switch
        {
            QuoteStatus.Issued => quotes.Where(_ => false),
            QuoteStatus.Rejected => quotes.Where(q => q.ReviewDecision != null && q.ReviewDecision.Outcome == ReviewOutcome.Rejected),
            QuoteStatus.Expired => quotes.Where(q => !(q.ReviewDecision != null && q.ReviewDecision.Outcome == ReviewOutcome.Rejected)
                && q.CreatedOn <= lastExpiredCreation),
            QuoteStatus.PendingReview => quotes.Where(q => q.ReviewDecision == null && q.ReviewRequired && q.CreatedOn > lastExpiredCreation),
            _ => quotes.Where(q => !(q.ReviewDecision != null && q.ReviewDecision.Outcome == ReviewOutcome.Rejected)
                && q.CreatedOn > lastExpiredCreation && (q.ReviewDecision != null || !q.ReviewRequired)),
        };
    }
}
