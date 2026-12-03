using FluentValidation;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Northgate.Api.Common;
using Northgate.Domain;

namespace Northgate.Api.Tests.Infrastructure;

/// <summary>Request shaped like the quote form; value fields are nullable so a missing value is REQUIRED (design D3).</summary>
public sealed record TestQuoteRequest(string? BusinessName, decimal? InsuredValue, DateOnly? StartDate);

/// <summary>Validates like the quote form, with field error codes from specs/api-errors.</summary>
public sealed class TestQuoteRequestValidator : AbstractValidator<TestQuoteRequest>
{
    public TestQuoteRequestValidator()
    {
        RuleFor(x => x.BusinessName).NotEmpty().WithErrorCode("REQUIRED").WithMessage("Business name is required.")
            .OverridePropertyName("businessName");
        RuleFor(x => x.InsuredValue).NotNull().WithErrorCode("REQUIRED").WithMessage("Insured value is required.")
            .OverridePropertyName("insuredValue");
        RuleFor(x => x.InsuredValue)
            .InclusiveBetween(10_000m, 2_000_000m).When(x => x.InsuredValue is not null)
            .WithErrorCode("OUT_OF_RANGE").WithMessage("Insured value must be between 10,000.00 and 2,000,000.00")
            .OverridePropertyName("insuredValue");
    }
}

/// <summary>Maps test-only endpoints after the application pipeline, so they run inside its exception handler.</summary>
public sealed class TestEndpointsStartupFilter : IStartupFilter
{
    public const string QuotesPath = "/test-only/quotes";
    public const string IssuePattern = "/test-only/quotes/{quoteNumber}/issue";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        next(app);
        app.UseRouting();
        app.UseEndpoints(endpoints =>
        {
            endpoints.MapGet("/test-only/throw", () => { throw new InvalidOperationException("Test-only failure."); });

            // Stands in for "create quote": 201 with Location, agent required, body validated.
            endpoints.MapPost(QuotesPath, (TestQuoteRequest request) =>
                    Results.Created("/test-only/quotes/Q-2026-000001", new { quoteNumber = "Q-2026-000001" }))
                .RequireAgent()
                .Validate<TestQuoteRequest>();

            // Stands in for "issue": a business rule violation raised as an exception, on a route with a parameter.
            endpoints.MapPost(IssuePattern, (string quoteNumber) =>
                    {
                        throw new BusinessRuleException("QUOTE_EXPIRED", $"Quote {quoteNumber} expired on 2026-05-01.");
                    })
                .RequireAgent();

            // Stands in for an unexpected failure on a write; the message must never reach the client.
            endpoints.MapPost("/test-only/explode", () => { throw new InvalidOperationException("secret internal message"); })
                .RequireAgent();

            // Stands in for a read: no agent header needed.
            endpoints.MapGet("/test-only/read", () => Results.Ok(new { ok = true }));
        });
    };
}
