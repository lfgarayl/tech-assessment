using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Northgate.Api.Common;
using Northgate.Api.Infrastructure;
using Northgate.Api.Quotes;
using Northgate.Domain.Policies;

namespace Northgate.Api.Policies;

public sealed class IssuePolicyRequestValidator : AbstractValidator<IssuePolicyRequest>
{
    public IssuePolicyRequestValidator() =>
        RuleFor(x => x.QuoteNumber)
            .Must(n => !string.IsNullOrWhiteSpace(n)).WithErrorCode("REQUIRED").WithMessage("Quote number is required.")
            .OverridePropertyName("quoteNumber");
}

public static class PolicyEndpoints
{
    private const string PolicyPrefix = "NGC";

    public static IServiceCollection AddPolicies(this IServiceCollection services)
    {
        services.AddScoped<IValidator<IssuePolicyRequest>, IssuePolicyRequestValidator>();
        return services;
    }

    public static IEndpointRouteBuilder MapPolicies(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/policies");
        group.MapPost("/", IssueAsync).RequireAgent().Validate<IssuePolicyRequest>();
        return app;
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
