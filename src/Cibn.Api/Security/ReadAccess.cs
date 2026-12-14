namespace Cibn.Api.Security;

/// <summary>
/// Access to the read endpoints: Odoo's read-only API key or a member's token.
/// Use <c>[Authorize(Policy = ReadAccess.Policy)]</c> on GET endpoints only. A plain <c>[Authorize]</c> accepts member
/// tokens and never the API key, so use that for anything that changes data.
/// </summary>
public static class ReadAccess
{
    public const string Policy = "ReadAccess";

    /// <summary>Picks the API key scheme when the request sends a key, and the member token scheme otherwise.</summary>
    public const string SelectorScheme = "ApiKeyOrBearer";

    public const string ApiKeyScheme = "OdooApiKey";
}
