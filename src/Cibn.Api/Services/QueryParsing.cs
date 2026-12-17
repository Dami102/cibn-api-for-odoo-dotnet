using System.Globalization;
using Cibn.Api.Exceptions;

namespace Cibn.Api.Services;

/// <summary>Small helpers for turning loosely-typed query-string values into typed query inputs.</summary>
public static class QueryParsing
{
    /// <summary>Rows to skip for a 1-based page. Page and limit are expected to be positive already.</summary>
    public static int Offset(int page, int limit) => (page - 1) * limit;

    /// <summary>The requested page, or 1 when it is missing, zero, negative or not a number.</summary>
    public static int PageOrDefault(int? page) => page is > 0 ? page.Value : 1;

    public const int DefaultLimit = 10;
    public const int DefaultSearchLimit = 100;
    public const int MaxLimit = 500;

    /// <summary>
    /// The requested page size, or <paramref name="fallback"/> when it is missing, zero, negative or not a number.
    /// Never more than <see cref="MaxLimit"/>.
    /// </summary>
    public static int LimitOrDefault(int? limit, int fallback = DefaultLimit) =>
        Math.Min(limit is > 0 ? limit.Value : fallback, MaxLimit);

    /// <summary>The search term, or a 400 when it is missing or blank.</summary>
    public static string RequireTerm(string? term) =>
        string.IsNullOrWhiteSpace(term) ? throw new HttpException("term is required", 400) : term;

    /// <summary>Parses a numeric id coming from a query string or route; throws a 400 when it is not a whole number.</summary>
    public static int ParseId(string raw, string name)
    {
        if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id))
        {
            throw new HttpException($"Invalid {name}: '{raw}'", 400);
        }

        return id;
    }

    /// <summary>Same as <see cref="ParseId"/> for 64-bit ids.</summary>
    public static long ParseLong(string raw, string name)
    {
        if (!long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id))
        {
            throw new HttpException($"Invalid {name}: '{raw}'", 400);
        }

        return id;
    }

    /// <summary>
    /// Parses an ISO-8601 date or date-time like JavaScript's <c>new Date(value)</c> would for the formats clients send:
    /// date-only values and values without an offset are taken as UTC. Throws a 400 for anything unparseable.
    /// </summary>
    public static DateTime ParseUtcDate(string raw, string name)
    {
        if (!DateTime.TryParse(
                raw,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var value))
        {
            throw new HttpException($"Invalid {name}: '{raw}'", 400);
        }

        return value;
    }

    /// <summary>A "contains" pattern for SQL LIKE. As in the original, wildcards inside the term are not escaped.</summary>
    public static string Contains(string term) => $"%{term}%";
}
