using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Northgate.Api.Common;
using Northgate.Api.Infrastructure;
using Northgate.Api.Quotes;
using Northgate.Domain;
using Northgate.Domain.Policies;
using Northgate.Domain.Rating;

namespace Northgate.Api.Policies;

public sealed class IssuePolicyRequestValidator : AbstractValidator<IssuePolicyRequest>
{
    public IssuePolicyRequestValidator() =>
        RuleFor(x => x.QuoteNumber)
            .Must(n => !string.IsNullOrWhiteSpace(n)).WithErrorCode("REQUIRED").WithMessage("Quote number is required.")
            .OverridePropertyName("quoteNumber");
}

public sealed class EndorsementRequestValidator : AbstractValidator<EndorsementRequest>
{
    public EndorsementRequestValidator()
    {
        RuleFor(x => x.NewInsuredValue).Cascade(CascadeMode.Stop)
            .Must(v => v is not null).WithErrorCode("REQUIRED").WithMessage("New insured value is required.")
            .Must(v => Money.Round(v!.Value) == v.Value).WithErrorCode("INVALID_FORMAT").WithMessage("New insured value must have at most 2 decimals.")
            .Must(v => v >= RatingConstants.InsuredValueMin && v <= RatingConstants.InsuredValueMax).WithErrorCode("OUT_OF_RANGE")
            .WithMessage("New insured value must be between 10,000.00 and 2,000,000.00")
            .OverridePropertyName("newInsuredValue");
        RuleFor(x => x.EffectiveDate)
            .Must(d => d is not null).WithErrorCode("REQUIRED").WithMessage("Effective date is required.")
            .OverridePropertyName("effectiveDate");
        RuleFor(x => x.Reason).ChangeReason();
    }
}

public sealed class CancellationRequestValidator : AbstractValidator<CancellationRequest>
{
    public CancellationRequestValidator()
    {
        RuleFor(x => x.EffectiveDate)
            .Must(d => d is not null).WithErrorCode("REQUIRED").WithMessage("Effective date is required.")
            .OverridePropertyName("effectiveDate");
        RuleFor(x => x.Reason).ChangeReason();
    }
}

public sealed class SearchPoliciesQueryValidator : AbstractValidator<SearchPoliciesQuery>
{
    public SearchPoliciesQueryValidator()
    {
        RuleFor(x => x.Status)
            .Must(s => Enum.TryParse<PolicyStatus>(s, out var v) && Enum.IsDefined(v) && s == v.ToString())
            .When(x => !string.IsNullOrEmpty(x.Status))
            .WithErrorCode("INVALID_VALUE").WithMessage("Status must be one of Active, Cancelled, Expired.")
            .OverridePropertyName("status");

        RuleFor(x => x.Query)
            .Must(q => q!.Trim().Length <= 200).When(x => x.Query is not null)
            .WithErrorCode("TOO_LONG").WithMessage("The search text must be at most 200 characters.")
            .OverridePropertyName("query");

        this.AddPagingRules(x => x.Page, x => x.PageSize);
    }
}

internal static class ChangeValidation
{
    public static IRuleBuilderOptions<T, string?> ChangeReason<T>(this IRuleBuilderInitial<T, string?> rule) =>
        rule.Cascade(CascadeMode.Stop)
            .Must(r => !string.IsNullOrWhiteSpace(r)).WithErrorCode("REQUIRED").WithMessage("Reason is required.")
            .Must(r => r!.Trim().Length >= 3).WithErrorCode("TOO_SHORT").WithMessage("Reason must be at least 3 characters.")
            .Must(r => r!.Trim().Length <= 500).WithErrorCode("TOO_LONG").WithMessage("Reason must be at most 500 characters.")
            .OverridePropertyName("reason");
}

internal static class PolicyNumberFormat
{
    public static bool IsValid(string value) =>
        value.Length == 15 && value.StartsWith("NGC-", StringComparison.Ordinal) && value[8] == '-'
        && value.Where((c, i) => i is not (0 or 1 or 2 or 3 or 8)).All(c => c is >= '0' and <= '9');
}

public static class PolicyEndpoints
{
    private const string PolicyPrefix = "NGC";

    public static IServiceCollection AddPolicies(this IServiceCollection services)
    {
        services.AddScoped<IValidator<IssuePolicyRequest>, IssuePolicyRequestValidator>();
        services.AddScoped<IValidator<EndorsementRequest>, EndorsementRequestValidator>();
        services.AddScoped<IValidator<CancellationRequest>, CancellationRequestValidator>();
        services.AddScoped<IValidator<SearchPoliciesQuery>, SearchPoliciesQueryValidator>();
        return services;
    }

    public static IEndpointRouteBuilder MapPolicies(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/policies");
        group.MapPost("/", IssueAsync).RequireAgent().Validate<IssuePolicyRequest>();
        group.MapGet("/", SearchAsync).Validate<SearchPoliciesQuery>();
        group.MapGet("/{policyNumber}", GetAsync);
        group.MapPost("/{policyNumber}/endorsements", EndorseAsync).RequireAgent().Validate<EndorsementRequest>();
        group.MapPost("/{policyNumber}/cancellation", CancelAsync).RequireAgent().Validate<CancellationRequest>();
        return app;
    }

    private static async Task<IResult> SearchAsync([AsParameters] SearchPoliciesQuery query, NorthgateDbContext db, BusinessClock clock, CancellationToken ct)
    {
        var today = clock.Today;
        var page = query.Page is null ? 1 : PagingRules.Parse(query.Page);
        var pageSize = query.PageSize is null ? PagingRules.DefaultPageSize : PagingRules.Parse(query.PageSize);

        var policies = db.Policies.AsNoTracking().WhereMatches(query.Query);
        if (!string.IsNullOrEmpty(query.Status)) policies = policies.WhereStatus(Enum.Parse<PolicyStatus>(query.Status), today);

        var totalCount = await policies.CountAsync(ct);
        var rows = await policies.OrderByDescending(p => p.IssuedAt).ThenByDescending(p => p.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(p => new
            {
                p.PolicyNumber, p.BusinessName, p.BusinessType, p.IsCancelled, TermStart = p.Term.Start, TermEnd = p.Term.End,
                Latest = p.Versions.OrderByDescending(v => v.VersionNumber).Select(v => new { v.InsuredValue, v.AnnualPremium }).First(),
            })
            .ToListAsync(ct);

        var items = rows.Select(r => new PolicySummaryResponse(r.PolicyNumber, r.BusinessName, r.BusinessType.ToString(),
            r.IsCancelled ? PolicyStatus.Cancelled : today > r.TermEnd ? PolicyStatus.Expired : PolicyStatus.Active,
            r.TermStart, r.TermEnd, r.Latest.InsuredValue, r.Latest.AnnualPremium)).ToList();
        return Results.Ok(new PolicyPageResponse(page, pageSize, totalCount, (totalCount + pageSize - 1) / pageSize, items));
    }

    private static async Task<IResult> GetAsync(string policyNumber, NorthgateDbContext db, BusinessClock clock, CancellationToken ct)
    {
        var policy = await FindAsync(db, policyNumber, track: false, ct);
        return Results.Ok(PolicyDetailResponse.From(policy, clock.Today));
    }

    private static async Task<IResult> EndorseAsync(string policyNumber, EndorsementRequest request, HttpContext http, NorthgateDbContext db,
        BusinessClock clock, TimeProvider time, CancellationToken ct)
    {
        var today = clock.Today;
        var policy = await FindAsync(db, policyNumber, track: true, ct);
        policy.Endorse(request.NewInsuredValue!.Value, request.EffectiveDate!.Value, request.Reason!.Trim(), today,
            time.GetUtcNow().UtcDateTime, http.GetAgent());

        await db.SaveChangesAsync(ct); // a stale Version raises DbUpdateConcurrencyException -> 409 CONFLICT
        return Results.Ok(PolicyDetailResponse.From(policy, today));
    }

    private static async Task<IResult> CancelAsync(string policyNumber, CancellationRequest request, HttpContext http, NorthgateDbContext db,
        BusinessClock clock, TimeProvider time, CancellationToken ct)
    {
        var today = clock.Today;
        var policy = await FindAsync(db, policyNumber, track: true, ct);
        policy.Cancel(request.EffectiveDate!.Value, request.Reason!.Trim(), today, time.GetUtcNow().UtcDateTime, http.GetAgent());

        await db.SaveChangesAsync(ct);
        return Results.Ok(PolicyDetailResponse.From(policy, today));
    }

    /// <summary>Loads a policy with its quote, versions and movements; unknown or malformed numbers raise 404.</summary>
    internal static async Task<Policy> FindAsync(NorthgateDbContext db, string policyNumber, bool track, CancellationToken ct)
    {
        var notFound = new NotFoundException($"Policy {policyNumber} was not found.");
        if (!PolicyNumberFormat.IsValid(policyNumber)) throw notFound;
        var policies = (track ? db.Policies : db.Policies.AsNoTracking()).Include(p => p.Quote).Include(p => p.Versions).Include(p => p.Movements);
        return await policies.FirstOrDefaultAsync(p => p.PolicyNumber == policyNumber, ct) ?? throw notFound;
    }

    private static async Task<IResult> IssueAsync(IssuePolicyRequest request, HttpContext http, NorthgateDbContext db, BusinessClock clock,
        TimeProvider time, CancellationToken ct)
    {
        var today = clock.Today;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var quote = await QuoteEndpoints.FindAsync(db, request.QuoteNumber!.Trim(), track: true, ct);
        var number = await NumberAllocator.NextAsync(db, transaction, PolicyPrefix, today.Year, ct);
        var policy = Policy.Issue(quote, $"{PolicyPrefix}-{today.Year:D4}-{number:D6}", today, time.GetUtcNow().UtcDateTime, http.GetAgent());

        db.Policies.Add(policy);
        await db.SaveChangesAsync(ct); // policy, version 1, Issue movement and the quote's version bump are written together
        await transaction.CommitAsync(ct);

        return Results.Created($"/api/policies/{policy.PolicyNumber}", PolicyDetailResponse.From(policy, today));
    }
}
