using Northgate.Domain.Rating;

namespace Northgate.Domain.Quotes;

/// <summary>Quote review rule (design D7), bound by the API from the <c>QuoteReview</c> configuration section.</summary>
public sealed class QuoteReviewOptions
{
    public const string SectionName = "QuoteReview";

    public decimal GeneralThreshold { get; set; }

    public string[] HazardousTrades { get; set; } = [];

    public decimal HazardousThreshold { get; set; }

    public static bool IsValid(QuoteReviewOptions options) =>
        options.GeneralThreshold > 0 && options.HazardousThreshold > 0
        && options.HazardousTrades.All(t => RatingConstants.BusinessTypes.Any(b => b.Type.ToString() == t));
}
