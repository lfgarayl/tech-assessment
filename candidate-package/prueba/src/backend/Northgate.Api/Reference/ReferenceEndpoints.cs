using Microsoft.Extensions.Options;
using Northgate.Domain.Quotes;
using Northgate.Domain.Rating;

namespace Northgate.Api.Reference;

public static class ReferenceEndpoints
{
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
