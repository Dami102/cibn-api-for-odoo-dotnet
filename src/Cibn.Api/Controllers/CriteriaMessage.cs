namespace Cibn.Api.Controllers;

internal static class CriteriaMessage
{
    /// <summary>
    /// Builds the 404 text for an empty result list, e.g.
    /// <c>No payments found matching criteria: memberNo: 123, startDate: </c> or
    /// <c>No Account Codes found (page: 1, limit: 10)</c>.
    /// Criteria whose value is <c>null</c> (parameter not supplied) are left out; an empty string is kept, as before.
    /// </summary>
    public static string NotFound(string noun, int page, int limit, params (string Key, string? Value)[] criteria)
    {
        var present = criteria
            .Where(criterion => criterion.Value is not null)
            .Select(criterion => $"{criterion.Key}: {criterion.Value}")
            .ToList();

        return present.Count > 0
            ? $"No {noun} found matching criteria: {string.Join(", ", present)}"
            : $"No {noun} found (page: {page}, limit: {limit})";
    }
}
