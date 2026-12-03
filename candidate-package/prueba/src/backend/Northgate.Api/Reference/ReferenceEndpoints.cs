using Microsoft.Extensions.Options;
using Northgate.Domain.Rating;

namespace Northgate.Api.Reference;

/// <summary>Quote review rule, bound from the <c>QuoteReview</c> configuration section (design D7).</summary>
public sealed class QuoteReviewOptions
{
    public const string SectionName = "QuoteReview";

    public decimal GeneralThreshold { get; set; }

    public string[] HazardousTrades { get; set; } = [];

    public decimal HazardousThreshold { get; set; }

    public static bool IsValid(QuoteReviewOptions o) =>
        o.GeneralThreshold > 0 && o.HazardousThreshold > 0
        && o.HazardousTrades.All(t => RatingConstants.BusinessTypes.Any(b => b.Type.ToString() == t));
}

public static class ReferenceEndpoints
{
    public static IServiceCollection AddReference(this IServiceCollection services)
    {
        services.AddOptions<QuoteReviewOptions>()
            .BindConfiguration(QuoteReviewOptions.SectionName)
            .Validate(QuoteReviewOptions.IsValid, "QuoteReview options are invalid.")
            .ValidateOnStart();
        return services;
    }

    public static IEndpointRouteBuilder MapReference(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/reference", (IOptions<QuoteReviewOptions> review) => new
        {
            businessTypes = RatingConstants.BusinessTypes.Select(b => new { code = b.Type.ToString(), name = b.Name, ratePerThousand = b.RatePerThousand }),
            ratingRules = new
            {
                insuredValueMin = RatingConstants.InsuredValueMin,
                insuredValueMax = RatingConstants.InsuredValueMax,
                largeValueThreshold = RatingConstants.LargeValueThreshold,
                largeValueLoadingPercent = RatingConstants.LargeValueLoadingPercent,
                minimumPremium = RatingConstants.MinimumPremium,
                quoteValidityDays = RatingConstants.QuoteValidityDays,
                maxStartDateDaysAhead = RatingConstants.MaxStartDateDaysAhead,
            },
            quoteReviewRule = new
            {
                generalThreshold = review.Value.GeneralThreshold,
                hazardousTrades = review.Value.HazardousTrades,
                hazardousThreshold = review.Value.HazardousThreshold,
            },
        });
        return app;
    }
}
