using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Cibn.Api.Services;

/// <summary>
/// One page of results, the number of records that match the request across all pages, and the page number and
/// page size that produced it.
/// </summary>
public sealed record Paged<T>(List<T> Items, int Total, int Page, int Limit);

/// <summary>The body of every list response. The records are in <see cref="Data"/>.</summary>
public sealed record PagedResponse<T>(
    List<T> Data,
    int Total,
    int Page,
    int Limit,
    int TotalPages);

public static class PagedExtensions
{
    /// <summary>
    /// The number of records matching <paramref name="filtered"/> (the query before paging). A first page that is not
    /// full already shows the total, so the count query is skipped.
    /// </summary>
    public static async Task<int> TotalAsync<T>(this IQueryable<T> filtered, int page, int limit, int returned, CancellationToken cancellationToken) =>
        page == 1 && returned < limit ? returned : await filtered.CountAsync(cancellationToken);

    public const string TotalHeader = "X-Total-Count";

    /// <summary>
    /// Sends the page as <c>{ data, total, page, limit, totalPages }</c>, with the total also in the
    /// <c>X-Total-Count</c> header. A page with no records is <c>200</c> with <c>"data": []</c>, not a 404.
    /// </summary>
    public static IActionResult OkPage<T>(this ControllerBase controller, Paged<T> page)
    {
        controller.Response.Headers[TotalHeader] = page.Total.ToString();
        var totalPages = page.Limit > 0 ? (int)Math.Ceiling(page.Total / (double)page.Limit) : 0;
        return controller.Ok(new PagedResponse<T>(page.Items, page.Total, page.Page, page.Limit, totalPages));
    }
}
