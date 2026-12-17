using System.Runtime.CompilerServices;

namespace Cibn.Api.Tests;

internal static class TestEnvironment
{
    /// <summary>
    /// Runs before any test. The "Testing" environment makes the app skip loading a developer's real .env file,
    /// so tests can never pick up real database settings.
    /// </summary>
    [ModuleInitializer]
    internal static void Initialize()
    {
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Testing");
        Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Testing");
    }
}
