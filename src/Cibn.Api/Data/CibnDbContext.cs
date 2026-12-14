using Cibn.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace Cibn.Api.Data;

/// <summary>The main CIBN database (<c>DB_*</c> settings): members, payments, outstandings, account codes, ...</summary>
public class CibnDbContext(DbContextOptions<CibnDbContext> options) : DbContext(options)
{
    public DbSet<Member> Members => Set<Member>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<AccountCode> AccountCodes => Set<AccountCode>();
    public DbSet<Outstanding> Outstandings => Set<Outstanding>();
    public DbSet<PaymentDetail> PaymentDetails => Set<PaymentDetail>();
    public DbSet<PaymentCategory> PaymentCategories => Set<PaymentCategory>();
    public DbSet<MembersOdooView> MembersOdooView => Set<MembersOdooView>();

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
    }
}
