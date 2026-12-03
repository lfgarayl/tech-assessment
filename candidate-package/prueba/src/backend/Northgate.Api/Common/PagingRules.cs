using System.Globalization;
using FluentValidation;

namespace Northgate.Api.Common;

/// <summary>Shared page and pageSize rules for list queries; values arrive as strings so that INVALID_FORMAT can be reported (design D3).</summary>
public static class PagingRules
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    public static bool TryParse(string? value, out int result) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out result);

    public static int Parse(string value) => int.Parse(value, NumberStyles.None, CultureInfo.InvariantCulture);

    public static void AddPagingRules<T>(this AbstractValidator<T> validator, Func<T, string?> page, Func<T, string?> pageSize)
    {
        validator.RuleFor(x => page(x)).Cascade(CascadeMode.Stop)
            .Must(p => TryParse(p, out _)).WithErrorCode("INVALID_FORMAT").WithMessage("Page must be a whole number.")
            .Must(p => Parse(p!) >= 1).WithErrorCode("OUT_OF_RANGE").WithMessage("Page must be at least 1.")
            .When(x => page(x) is not null)
            .OverridePropertyName("page");

        validator.RuleFor(x => pageSize(x)).Cascade(CascadeMode.Stop)
            .Must(p => TryParse(p, out _)).WithErrorCode("INVALID_FORMAT").WithMessage("Page size must be a whole number.")
            .Must(p => Parse(p!) is >= 1 and <= MaxPageSize).WithErrorCode("OUT_OF_RANGE").WithMessage($"Page size must be between 1 and {MaxPageSize}.")
            .When(x => pageSize(x) is not null)
            .OverridePropertyName("pageSize");
    }
}
