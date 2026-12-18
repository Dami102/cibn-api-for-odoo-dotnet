using System.Linq.Expressions;
using Cibn.Api.Exceptions;

namespace Cibn.Api.Services;

/// <summary>The direction of a list, from the <c>sort</c> query parameter.</summary>
public enum SortOrder
{
    Asc,
    Desc,
}

public static class Sorting
{
    /// <summary>
    /// Reads <c>sort</c>: <c>asc</c> or <c>desc</c> in any case. Missing or blank means <see cref="SortOrder.Desc"/>;
    /// anything else is a 400.
    /// </summary>
    public static SortOrder ParseSort(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return SortOrder.Desc;
        }

        return raw.Trim().ToLowerInvariant() switch
        {
            "asc" => SortOrder.Asc,
            "desc" => SortOrder.Desc,
            _ => throw new HttpException("sort must be asc or desc", 400),
        };
    }

    /// <summary><c>OrderBy</c> or <c>OrderByDescending</c>, as <paramref name="sort"/> says.</summary>
    public static IOrderedQueryable<T> OrderByDirection<T, TKey>(
        this IQueryable<T> source,
        Expression<Func<T, TKey>> key,
        SortOrder sort) =>
        sort == SortOrder.Asc ? source.OrderBy(key) : source.OrderByDescending(key);

    /// <summary><c>ThenBy</c> or <c>ThenByDescending</c>, as <paramref name="sort"/> says.</summary>
    public static IOrderedQueryable<T> ThenByDirection<T, TKey>(
        this IOrderedQueryable<T> source,
        Expression<Func<T, TKey>> key,
        SortOrder sort) =>
        sort == SortOrder.Asc ? source.ThenBy(key) : source.ThenByDescending(key);
}
