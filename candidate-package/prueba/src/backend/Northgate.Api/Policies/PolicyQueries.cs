using Microsoft.EntityFrameworkCore;
using Northgate.Domain.Policies;

namespace Northgate.Api.Policies;

internal static class PolicyQueries
{
    /// <summary>Translates a derived status to the same conditions as <see cref="Policy.StatusOn"/> (design D6).</summary>
    public static IQueryable<Policy> WhereStatus(this IQueryable<Policy> policies, PolicyStatus status, DateOnly today) => status switch
    {
        PolicyStatus.Cancelled => policies.Where(p => p.IsCancelled),
        PolicyStatus.Expired => policies.Where(p => !p.IsCancelled && p.Term.End < today),
        _ => policies.Where(p => !p.IsCancelled && p.Term.End >= today),
    };

    /// <summary>
    /// Policy number prefix or business name substring (A20). The text is trimmed and upper-cased like <c>BusinessNameSearch</c>;
    /// LIKE wildcards in it are escaped. An empty text matches everything.
    /// </summary>
    public static IQueryable<Policy> WhereMatches(this IQueryable<Policy> policies, string? text)
    {
        var term = text?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(term)) return policies;
        var escaped = term.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
        var prefix = escaped + "%";
        var contains = "%" + escaped + "%";
        return policies.Where(p => EF.Functions.Like(p.PolicyNumber, prefix, "\\") || EF.Functions.Like(p.BusinessNameSearch, contains, "\\"));
    }
}
