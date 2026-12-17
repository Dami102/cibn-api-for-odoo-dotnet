using Cibn.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace Cibn.Api.Data;

/// <summary>The journal database (<c>JOURNAL_DB_*</c> settings).</summary>
public class JournalDbContext(DbContextOptions<JournalDbContext> options) : DbContext(options)
{
    public DbSet<Journal> Journals => Set<Journal>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        MoneyConvention.Apply(configurationBuilder);
}
