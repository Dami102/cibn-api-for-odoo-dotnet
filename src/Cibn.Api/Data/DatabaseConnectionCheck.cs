using Microsoft.EntityFrameworkCore;

namespace Cibn.Api.Data;

/// <summary>
/// Mirrors the original <c>initializeDB()</c> / <c>initializeJournalDB()</c> calls: on startup, try to reach each
/// database and log the outcome. A failure is logged (with the reason) but never stops the API from starting.
/// EF Core connects lazily, so this is purely a diagnostic.
/// </summary>
public sealed class DatabaseConnectionCheck(
    IServiceScopeFactory scopeFactory,
    ILogger<DatabaseConnectionCheck> logger) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        // Fire and forget so a slow or unreachable database never delays startup.
        _ = Task.Run(() => CheckAsync(cancellationToken), CancellationToken.None);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task CheckAsync(CancellationToken cancellationToken)
    {
        await CheckAsync<CibnDbContext>("CIBN", cancellationToken);
        await CheckAsync<JournalDbContext>("Journal", cancellationToken);
    }

    private async Task CheckAsync<TContext>(string name, CancellationToken cancellationToken)
        where TContext : DbContext
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<TContext>().Database;

            if (database.IsRelational())
            {
                // Opening the connection (rather than CanConnectAsync) keeps the failure reason for the log.
                await database.OpenConnectionAsync(cancellationToken);
                await database.CloseConnectionAsync();
            }

            logger.LogInformation("{Database} database connection initialized", name);
        }
        catch (Exception ex)
        {
            logger.LogError("Error during {Database} data source connection initialization: {Reason}", name, ex.Message);
        }
    }
}
