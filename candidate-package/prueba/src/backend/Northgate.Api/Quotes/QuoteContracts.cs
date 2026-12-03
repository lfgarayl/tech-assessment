using Northgate.Domain.Quotes;

namespace Northgate.Api.Quotes;

/// <summary>Body of POST /api/quotes. Value fields are nullable and the type is a string so that the validator reports REQUIRED / INVALID_VALUE (design D3).</summary>
public sealed record CreateQuoteRequest(string? BusinessName, string? BusinessType, decimal? InsuredValue, DateOnly? StartDate);

public sealed record ReviewDecisionRequest(string? Reason);

/// <summary>Query of GET /api/quotes; page values are strings so that the validator reports INVALID_FORMAT (design D3).</summary>
public sealed record ListQuotesQuery(string? Status, string? Page, string? PageSize);

public sealed record ReviewDecisionResponse(ReviewOutcome Outcome, string DecidedBy, DateTime DecidedAt, string Reason);

public sealed record QuoteResponse(
    string QuoteNumber, string BusinessName, string BusinessType, decimal InsuredValue, DateOnly StartDate,
    decimal AnnualPremium, DateOnly CreatedOn, DateOnly ValidUntil, DateTime CreatedAt, string CreatedBy,
    QuoteStatus Status, bool ReviewRequired, IReadOnlyList<ReviewReason> ReviewReasons,
    ReviewDecisionResponse? ReviewDecision, string? PolicyNumber)
{
    public static QuoteResponse From(Quote q, DateOnly today) => new(
        q.QuoteNumber, q.BusinessName, q.BusinessType.ToString(), q.InsuredValue, q.StartDate,
        q.AnnualPremium, q.CreatedOn, q.ValidUntil, q.CreatedAt, q.CreatedBy,
        q.StatusOn(today), q.ReviewRequired, q.ReviewReasons,
        q.ReviewDecision is { } d ? new ReviewDecisionResponse(d.Outcome, d.DecidedBy, d.DecidedAt, d.Reason) : null,
        q.PolicyNumber);
}

public sealed record QuotePageResponse(int Page, int PageSize, int TotalCount, int TotalPages, IReadOnlyList<QuoteResponse> Items);
