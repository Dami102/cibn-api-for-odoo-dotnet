using System.Globalization;
using Cibn.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace Cibn.Api.Data;

/// <summary>The main CIBN database (<c>DB_*</c> settings): members, payments, outstandings, account codes, ...</summary>
/// <remarks>
/// EF Core reads each column with the reader method for the property's CLR type, so a property whose type does not
/// match the real column type fails with <see cref="InvalidCastException"/> as soon as a row is read. Where the API
/// exposes a different type than the database stores, the conversion is declared here.
/// </remarks>
public class CibnDbContext(DbContextOptions<CibnDbContext> options) : DbContext(options)
{
    public DbSet<Member> Members => Set<Member>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<AccountCode> AccountCodes => Set<AccountCode>();
    public DbSet<Outstanding> Outstandings => Set<Outstanding>();
    public DbSet<PaymentDetail> PaymentDetails => Set<PaymentDetail>();
    public DbSet<PaymentCategory> PaymentCategories => Set<PaymentCategory>();
    public DbSet<MembersOdooView> MembersOdooView => Set<MembersOdooView>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        MoneyConvention.Apply(configurationBuilder);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<RefreshToken>()
            .HasOne(token => token.Member)
            .WithMany(member => member.RefreshTokens)
            .HasForeignKey(token => token.MemberId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<MembersOdooView>(view =>
        {
            view.ToView("vw_membersODO");
            view.HasKey(row => row.MemberId);
        });

        // DueCode is varchar(50) holding whole numbers; the API has always returned it as a number.
        modelBuilder.Entity<AccountCode>()
            .Property(code => code.DueCode)
            .HasConversion(
                code => code.ToString(CultureInfo.InvariantCulture),
                text => int.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture));

        // Telephone and OfficePhone are float columns; the API exposes them as text.
        modelBuilder.Entity<Member>(member =>
        {
            member.Property(m => m.Telephone).HasColumnType("float").HasConversion(PhoneToFloat, FloatToPhone);
            member.Property(m => m.OfficePhone).HasColumnType("float").HasConversion(PhoneToFloat, FloatToPhone);
        });
    }

    private static readonly System.Linq.Expressions.Expression<Func<string?, double?>> PhoneToFloat = text => ParsePhone(text);
    private static readonly System.Linq.Expressions.Expression<Func<double?, string?>> FloatToPhone = number => FormatPhone(number);

    /// <summary>A float column cannot hold a number that is not numeric (for example "+234 803..."); such input is stored as NULL.</summary>
    internal static double? ParsePhone(string? text) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;

    /// <summary>Writes the stored number as plain digits (8031234567, not 8.031234567E+09).</summary>
    internal static string? FormatPhone(double? number) =>
        number?.ToString("0.##########", CultureInfo.InvariantCulture);
}

/// <summary>
/// Every money column in the CIBN databases is SQL Server <c>float</c>. The API keeps <see cref="decimal"/> (and
/// serialises it like the original, see <c>NormalizedDecimalConverter</c>), so decimals are converted to and from
/// <see cref="double"/> at the database boundary.
/// </summary>
public static class MoneyConvention
{
    public static void Apply(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.Properties<decimal>().HaveConversion<double>().HaveColumnType("float");
}
