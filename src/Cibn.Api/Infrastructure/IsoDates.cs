using System.Globalization;

namespace Cibn.Api.Infrastructure;

/// <summary>
/// Culture-proof date text. Formatting with the machine's current culture can change the calendar (e.g. Buddhist or
/// Persian years), the digits and even the ':' separator, so everything that is compared, signed or sent to a client
/// goes through the invariant culture.
/// </summary>
public static class IsoDates
{
    /// <summary>Like JavaScript's <c>new Date().toISOString()</c>: <c>2026-12-13T17:30:00.123Z</c>.</summary>
    public static string NowIso() => FormatIso(DateTime.UtcNow);

    public static string FormatIso(DateTime utc) =>
        utc.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    /// <summary>Today's UTC date as <c>yyyy-MM-dd</c>.</summary>
    public static string Today() => DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>The UTC day as <c>yyyyMMdd</c>, as used in the daily eBills signature.</summary>
    public static string CompactDate(DateTimeOffset utc) => utc.UtcDateTime.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
}
