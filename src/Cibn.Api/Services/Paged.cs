using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Cibn.Api.Services;

/// <summary>One page of results and the number of records that match the request across all pages.</summary>
public sealed record Paged<T>(List<T> Items, int Total);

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
    /// Sends the page as a plain JSON array, with the total in the <c>X-Total-Count</c> header.
    /// A page with no records is <c>200</c> and <c>[]</c>, not a 404.
    /// </summary>
    public static IActionResult OkPage<T>(this ControllerBase controller, Paged<T> page)
    {
        controller.Response.Headers[TotalHeader] = page.Total.ToString();
        return controller.Ok(page.Items);
    }
}
