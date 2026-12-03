using System.Globalization;
using FluentValidation;
using Northgate.Api.Infrastructure;
using Northgate.Domain.Quotes;
using Northgate.Domain.Rating;

namespace Northgate.Api.Quotes;

public sealed class CreateQuoteRequestValidator : AbstractValidator<CreateQuoteRequest>
{
    public CreateQuoteRequestValidator(BusinessClock clock)
    {
        RuleFor(x => x.BusinessName).Cascade(CascadeMode.Stop)
            .Must(n => !string.IsNullOrWhiteSpace(n)).WithErrorCode("REQUIRED").WithMessage("Business name is required.")
            .Must(n => n!.Trim().Length >= 2).WithErrorCode("TOO_SHORT").WithMessage("Business name must be at least 2 characters.")
            .Must(n => n!.Trim().Length <= 200).WithErrorCode("TOO_LONG").WithMessage("Business name must be at most 200 characters.")
            .OverridePropertyName("businessName");

        RuleFor(x => x.BusinessType).Cascade(CascadeMode.Stop)
            .Must(t => !string.IsNullOrWhiteSpace(t)).WithErrorCode("REQUIRED").WithMessage("Business type is required.")
            .Must(t => RatingConstants.BusinessTypes.Any(b => b.Type.ToString() == t)).WithErrorCode("INVALID_VALUE")
            .WithMessage("Business type must be one of Office, RetailShop, Restaurant, Workshop.")
            .OverridePropertyName("businessType");

        RuleFor(x => x.InsuredValue).Cascade(CascadeMode.Stop)
            .Must(v => v is not null).WithErrorCode("REQUIRED").WithMessage("Insured value is required.")
            .Must(v => Money.Round(v!.Value) == v.Value).WithErrorCode("INVALID_FORMAT").WithMessage("Insured value must have at most 2 decimals.")
            .Must(v => v >= RatingConstants.InsuredValueMin && v <= RatingConstants.InsuredValueMax).WithErrorCode("OUT_OF_RANGE")
            .WithMessage("Insured value must be between 10,000.00 and 2,000,000.00")
            .OverridePropertyName("insuredValue");

        RuleFor(x => x.StartDate).Cascade(CascadeMode.Stop)
            .Must(d => d is not null).WithErrorCode("REQUIRED").WithMessage("Start date is required.")
            .Must(d => d >= clock.Today && d <= clock.Today.AddDays(RatingConstants.MaxStartDateDaysAhead)).WithErrorCode("OUT_OF_RANGE")
            .WithMessage($"Start date must be today or up to {RatingConstants.MaxStartDateDaysAhead} days ahead.")
            .OverridePropertyName("startDate");
    }
}

public sealed class ReviewDecisionRequestValidator : AbstractValidator<ReviewDecisionRequest>
{
    public ReviewDecisionRequestValidator()
    {
        RuleFor(x => x.Reason).Cascade(CascadeMode.Stop)
            .Must(r => !string.IsNullOrWhiteSpace(r)).WithErrorCode("REQUIRED").WithMessage("Reason is required.")
            .Must(r => r!.Trim().Length >= 3).WithErrorCode("TOO_SHORT").WithMessage("Reason must be at least 3 characters.")
            .Must(r => r!.Trim().Length <= 500).WithErrorCode("TOO_LONG").WithMessage("Reason must be at most 500 characters.")
            .OverridePropertyName("reason");
    }
}

public sealed class ListQuotesQueryValidator : AbstractValidator<ListQuotesQuery>
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    public static bool TryParse(string? value, out int result) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out result);

    public static int Parse(string value) => int.Parse(value, NumberStyles.None, CultureInfo.InvariantCulture);

    public ListQuotesQueryValidator()
    {
        RuleFor(x => x.Status)
            .Must(s => Enum.TryParse<QuoteStatus>(s, out var v) && Enum.IsDefined(v) && s == v.ToString())
            .When(x => !string.IsNullOrEmpty(x.Status))
            .WithErrorCode("INVALID_VALUE").WithMessage("Status must be one of Open, PendingReview, Rejected, Expired, Issued.")
            .OverridePropertyName("status");

        RuleFor(x => x.Page).Cascade(CascadeMode.Stop)
            .Must(p => ListQuotesQueryValidator.TryParse(p, out _)).WithErrorCode("INVALID_FORMAT").WithMessage("Page must be a whole number.")
            .Must(p => ListQuotesQueryValidator.Parse(p!) >= 1).WithErrorCode("OUT_OF_RANGE").WithMessage("Page must be at least 1.")
            .When(x => x.Page is not null)
            .OverridePropertyName("page");

        RuleFor(x => x.PageSize).Cascade(CascadeMode.Stop)
            .Must(p => ListQuotesQueryValidator.TryParse(p, out _)).WithErrorCode("INVALID_FORMAT").WithMessage("Page size must be a whole number.")
            .Must(p => ListQuotesQueryValidator.Parse(p!) is >= 1 and <= MaxPageSize).WithErrorCode("OUT_OF_RANGE").WithMessage($"Page size must be between 1 and {MaxPageSize}.")
            .When(x => x.PageSize is not null)
            .OverridePropertyName("pageSize");
    }
}
