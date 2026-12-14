using System.Text.RegularExpressions;

namespace Cibn.Api.Configuration;

/// <summary>
/// Loads a <c>.env</c> file into the process environment, exactly like Node's <c>dotenv</c> (v16) did for the original API:
/// the same line grammar, quoting rules and <c>\n</c> expansion in double quotes, no <c>$VAR</c> interpolation,
/// and values that are already set in the real environment are never overridden.
/// <para>
/// That makes the existing <c>.env</c> file (and the existing Azure application settings, which use the same names)
/// work unchanged.
/// </para>
/// </summary>
public static partial class DotEnvLoader
{
    // Ported verbatim from dotenv's `LINE` regular expression.
    [GeneratedRegex(
        """(?:^|^)\s*(?:export\s+)?([\w.-]+)(?:\s*=\s*?|:\s+?)(\s*'(?:\\'|[^'])*'|\s*"(?:\\"|[^"])*"|\s*`(?:\\`|[^`])*`|[^#\r\n]+)?\s*(?:#.*)?(?:$|$)""",
        RegexOptions.Multiline | RegexOptions.ECMAScript)]
    private static partial Regex LinePattern();

    [GeneratedRegex("""^(['"`])([\s\S]*)\1$""", RegexOptions.Multiline | RegexOptions.ECMAScript)]
    private static partial Regex QuotesPattern();

    /// <summary>
    /// Finds the nearest <c>.env</c> (current directory, then its parents, then the app directory) and loads it.
    /// Does nothing in the <c>Testing</c> environment so automated tests never pick up a developer's real settings.
    /// </summary>
    public static void LoadIfPresent()
    {
        var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT")
                          ?? Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT");
        if (string.Equals(environment, "Testing", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var path = FindUpwards(Directory.GetCurrentDirectory()) ?? FindUpwards(AppContext.BaseDirectory);
        if (path is not null)
        {
            Load(path);
        }
    }

    /// <summary>Loads <paramref name="path"/> into the environment without overriding existing variables.</summary>
    public static void Load(string path)
    {
        foreach (var (key, value) in Parse(File.ReadAllText(path)))
        {
            if (Environment.GetEnvironmentVariable(key) is null)
            {
                Environment.SetEnvironmentVariable(key, value);
            }
        }
    }

    public static Dictionary<string, string> Parse(string source)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        var text = source.Replace("\r\n", "\n").Replace('\r', '\n');

        foreach (Match match in LinePattern().Matches(text))
        {
            var key = match.Groups[1].Value;
            var value = match.Groups[2].Success ? match.Groups[2].Value.Trim() : string.Empty;
            var maybeQuote = value.Length > 0 ? value[0] : '\0';

            value = QuotesPattern().Replace(value, "$2");

            if (maybeQuote == '"')
            {
                value = value.Replace("\\n", "\n").Replace("\\r", "\r");
            }

            result[key] = value;
        }

        return result;
    }

    private static string? FindUpwards(string startDirectory)
    {
        var directory = new DirectoryInfo(startDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, ".env");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        return null;
    }
}
