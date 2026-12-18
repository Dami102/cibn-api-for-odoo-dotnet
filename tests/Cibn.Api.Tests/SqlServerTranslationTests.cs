using System.Data;
using System.Data.Common;
using Cibn.Api.Data;
using Cibn.Api.Dtos;
using Cibn.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit.Abstractions;

namespace Cibn.Api.Tests;

/// <summary>
/// The API tests run on EF's in-memory provider, which accepts almost any LINQ. These tests use the real SQL Server
/// provider instead — with no server involved: connections are never opened and every command is intercepted, its SQL
/// captured and answered with an empty result. That proves that the model maps and every service query translates to
/// SQL Server, and lets us look at the SQL that would run.
/// </summary>
public sealed class SqlServerTranslationTests(ITestOutputHelper output)
{
    private sealed class CapturingInterceptor : DbCommandInterceptor, IDbConnectionInterceptor
    {
        public List<string> Sql { get; } = [];

        public ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection, ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult.Suppress());

        public InterceptionResult ConnectionOpening(DbConnection connection, ConnectionEventData eventData, InterceptionResult result) =>
            InterceptionResult.Suppress();

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Sql.Add(Normalise(command));
            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(Answer(command)));
        }

        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
        {
            Sql.Add(Normalise(command));
            return InterceptionResult<DbDataReader>.SuppressWithResult(Answer(command));
        }

        /// <summary>No rows, except that a COUNT gets its one row (the total is 0).</summary>
        private static DbDataReader Answer(DbCommand command)
        {
            var table = new DataTable();
            if (command.CommandText.Contains("COUNT(*)"))
            {
                table.Columns.Add("c", typeof(int));
                table.Rows.Add(0);
            }

            return table.CreateDataReader();
        }

        private static string Normalise(DbCommand command) =>
            string.Join(' ', command.CommandText.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()));
    }

    private static (CibnDbContext Db, CapturingInterceptor Sql) CibnContext()
    {
        var interceptor = new CapturingInterceptor();
        var options = new DbContextOptionsBuilder<CibnDbContext>()
            .UseSqlServer("Server=nowhere.invalid;Database=none;User Id=x;Password=x;Encrypt=True;TrustServerCertificate=True")
            .AddInterceptors(interceptor)
            .Options;
        return (new CibnDbContext(options), interceptor);
    }

    private static (JournalDbContext Db, CapturingInterceptor Sql) JournalContext()
    {
        var interceptor = new CapturingInterceptor();
        var options = new DbContextOptionsBuilder<JournalDbContext>()
            .UseSqlServer("Server=nowhere.invalid;Database=none;User Id=x;Password=x;Encrypt=True;TrustServerCertificate=True")
            .AddInterceptors(interceptor)
            .Options;
        return (new JournalDbContext(options), interceptor);
    }

    /// <summary>The statement that fetches the rows. A page that is not the first (or is full) also runs a COUNT.</summary>
    private string Last(CapturingInterceptor interceptor)
    {
        var sql = Assert.Single(interceptor.Sql, statement => !statement.Contains("COUNT(*)"));
        output.WriteLine(sql);
        return sql;
    }

    /// <summary>The COUNT that gives the total: same filter as the rows, but no ordering or paging.</summary>
    private string Count(CapturingInterceptor interceptor)
    {
        var sql = Assert.Single(interceptor.Sql, statement => statement.Contains("COUNT(*)"));
        output.WriteLine(sql);
        Assert.DoesNotContain("ORDER BY", sql);
        Assert.DoesNotContain("OFFSET", sql);
        return sql;
    }

    // ---- the relational model ------------------------------------------------------------------------------------

    [Fact]
    public void The_model_builds_for_sql_server_and_maps_the_expected_tables_and_columns()
    {
        var (db, _) = CibnContext();
        using var _ = db;

        var script = db.Database.GenerateCreateScript();
        output.WriteLine(script);

        foreach (var table in new[] { "[Members]", "[refresh_tokens]", "[AccountCode]", "[outstanding]", "[PaymentDetail]", "[PaymentCategory]" })
        {
            Assert.Contains($"CREATE TABLE {table}", script);
        }

        Assert.DoesNotContain("vw_membersODO", script); // a view is never created by the app
        Assert.Contains("[memberId]", script);
        Assert.Contains("[expiresAt]", script);
        Assert.Contains("[Bankname]", script);          // legacy column spellings are kept
        Assert.Contains("[CIBNBranch]", script);
        Assert.Contains("[TransactionID]", script);
        Assert.Matches(@"FOREIGN KEY \(\[memberId\]\) REFERENCES \[Members\] \(\[MemberId\]\) ON DELETE CASCADE", script);
    }

    [Fact]
    public void The_journal_model_builds_for_sql_server()
    {
        var (db, _) = JournalContext();
        using var _ = db;

        var script = db.Database.GenerateCreateScript();
        output.WriteLine(script);

        Assert.Contains("CREATE TABLE [Journal]", script);
        Assert.Contains("[Journal_Seqno]", script);
        Assert.Contains("[D_C]", script);
        Assert.Contains("[Amount_Paid]", script);
    }

    // ---- queries -------------------------------------------------------------------------------------------------

    [Fact]
    public async Task Members_list_selects_only_the_exposed_columns_and_pages_deterministically()
    {
        var (db, sql) = CibnContext();
        await using var _ = db;

        await new CibnMemberService(db).GetAllMembersAsync(new MemberSearchDto
        {
            Page = 3, Limit = 25, Category = "F", Status = "A", State = "LAG", Branch = "IKEJA",
        });

        var statement = Last(sql);
        Assert.Contains("FROM [Members]", statement);
        Assert.Contains("[m].[Category] = @", statement);
        Assert.Contains("[m].[Status] = @", statement);
        Assert.Contains("[m].[StateID] = @", statement);
        Assert.Contains("[m].[CIBNBranch] = @", statement);
        Assert.Contains("ORDER BY [m].[MemberId]", statement);
        Assert.Contains("OFFSET @", statement);
        Assert.Contains("FETCH NEXT @", statement);
        Assert.DoesNotContain("[Password]", statement);
        Assert.DoesNotContain("[Image]", statement);

        // Page 3 is past the end of the (empty) fake result, so the total needs its own COUNT with the same filter.
        var count = Count(sql);
        Assert.Contains("FROM [Members]", count);
        Assert.Contains("[m].[StateID] = @", count);
    }

    [Fact]
    public async Task Member_by_id_and_search_translate()
    {
        var (db, sql) = CibnContext();
        await using var _ = db;
        var service = new CibnMemberService(db);

        await Assert.ThrowsAsync<Exceptions.HttpException>(() => service.GetMemberByIdAsync(1));
        Assert.Contains("[m].[MemberId] = @", Last(sql));

        sql.Sql.Clear();
        await service.SearchMembersAsync("Lasisi", 2, 20);
        var search = Last(sql);
        Assert.Contains("[m].[Email] LIKE @", search);
        Assert.Contains("[m].[Surname] LIKE @", search);
        Assert.Contains("[m].[FirstName] LIKE @", search);
        Assert.Contains("[m].[OtherName] LIKE @", search);
        Assert.Contains("[m].[Mobile] LIKE @", search);
        Assert.Contains("ORDER BY [m].[MemberId]", search);
        Assert.Contains("OFFSET @", search);
        Assert.Contains("FETCH NEXT @", search);
    }

    [Fact]
    public async Task Payments_list_filters_orders_newest_first_and_applies_an_inclusive_date_range()
    {
        var (db, sql) = CibnContext();
        await using var _ = db;

        await new CibnPaymentService(db).GetAllPaymentsAsync(new PaymentSearchDto
        {
            MemberNo = "M001", CYear = "2024", StartDate = "2024-01-01", EndDate = "2024-02-01T00:00:00Z", Page = 2, Limit = 5,
        });

        var statement = Last(sql);
        Assert.Contains("FROM [PaymentDetail]", statement);
        Assert.Contains("[p].[MemberNo] = @", statement);
        Assert.Contains("[p].[CYear] = @", statement);
        Assert.Contains("[p].[DatePaid] >= @", statement);
        Assert.Contains("[p].[DatePaid] <= @", statement);
        Assert.Contains("ORDER BY [p].[DatePaid] DESC", statement);
        Assert.Contains("OFFSET @", statement);
        Assert.Contains("[p].[MemberNo] = @", Count(sql));
    }

    [Fact]
    public async Task Payment_search_translates_like_over_five_columns()
    {
        var (db, sql) = CibnContext();
        await using var _ = db;

        await new CibnPaymentService(db).SearchPaymentsAsync("PS", 1, 100);

        var statement = Last(sql);
        foreach (var column in new[] { "MemberNo", "PaymentId", "TransactionID", "PayStackRef", "PaymentOption" })
        {
            Assert.Contains($"[p].[{column}] LIKE @", statement);
        }
    }

    [Fact]
    public async Task Outstandings_translate()
    {
        var (db, sql) = CibnContext();
        await using var _ = db;
        var service = new CibnOutstandingService(db);

        await service.GetAllAsync(new OutstandingSearchDto { MemberId = "5", PaymentOption = "BANK", TransactionId = "T" });
        var list = Last(sql);
        Assert.Contains("FROM [outstanding]", list);
        Assert.Contains("[o].[MemberId] = @", list);
        Assert.Contains("ORDER BY [o].[DatePaid] DESC", list);

        sql.Sql.Clear();
        await service.GetPaidOutstandingAsync();
        Assert.Contains("[o].[Status] = ", Last(sql));
    }

    [Fact]
    public async Task Account_codes_and_payment_categories_translate()
    {
        var (db, sql) = CibnContext();
        await using var _ = db;

        await new CibnAccountCodeService(db).GetAllAsync(new AccountCodeSearchDto());
        // DueCode is varchar: ordered by length, then value, so the order is numeric.
        Assert.Contains("ORDER BY CAST(LEN(CONVERT(varchar(11), [a].[DueCode])) AS int) DESC, [a].[DueCode] DESC", Last(sql));

        sql.Sql.Clear();
        await new CibnAccountCodeService(db).GetAllAsync(new AccountCodeSearchDto { Sort = SortOrder.Asc });
        Assert.Contains("ORDER BY CAST(LEN(CONVERT(varchar(11), [a].[DueCode])) AS int), [a].[DueCode]", Last(sql));

        // With no page or limit, every category: no OFFSET/FETCH.
        sql.Sql.Clear();
        await new CibnPaymentCategoryService(db).GetAllAsync(null, null);
        Assert.Contains("FROM [PaymentCategory]", Last(sql));
        Assert.Contains("ORDER BY [p].[PaymentId] DESC", Last(sql));
        Assert.DoesNotContain("OFFSET", Last(sql));

        sql.Sql.Clear();
        await new CibnPaymentCategoryService(db).GetAllAsync(2, 5, SortOrder.Asc);
        Assert.Contains("ORDER BY [p].[PaymentId] OFFSET @", Last(sql));
    }

    [Fact]
    public async Task Sort_asc_reverses_every_order_column()
    {
        var (db, sql) = CibnContext();
        await using var _ = db;

        await new CibnPaymentService(db).GetAllPaymentsAsync(new PaymentSearchDto { Sort = SortOrder.Asc });
        Assert.Contains("ORDER BY [p].[DatePaid], [p].[Id] OFFSET", Last(sql));

        sql.Sql.Clear();
        await new CibnPaymentService(db).SearchPaymentsAsync("PS", 1, 100);
        Assert.Contains("ORDER BY [p].[DatePaid] DESC, [p].[Id] DESC", Last(sql));

        sql.Sql.Clear();
        await new CibnOutstandingService(db).GetAllAsync(new OutstandingSearchDto { Sort = SortOrder.Asc });
        Assert.Contains("ORDER BY [o].[DatePaid], [o].[MemberId] OFFSET", Last(sql));
    }

    [Fact]
    public async Task Odoo_view_queries_hit_the_view_and_the_outstanding_filter_is_one_or_condition()
    {
        var (db, sql) = CibnContext();
        await using var _ = db;
        var service = new MembersOdooViewService(db);

        await service.GetOutstandingAsync(new MemberOdooViewSearchDto
        {
            MemberId = "4", StartDate = "2024-06-01", EndDate = "2024-06-30",
        });
        var outstanding = Last(sql);
        Assert.Contains("FROM [vw_membersODO]", outstanding);
        // The money columns are float, so the literal is a float one.
        Assert.Contains("([v].[Arrears] > 0.0E0 OR [v].[AnnualSub] > 0.0E0)", outstanding);
        Assert.Contains("[v].[MemberId] = @", outstanding);
        Assert.Contains("[v].[BillingDate] >= @", outstanding);
        Assert.Contains("ORDER BY [v].[MemberId] DESC", outstanding);

        foreach (var action in new Func<Task>[]
                 {
                     () => service.GetAllAsync(new MemberOdooViewSearchDto { MemberId = "4" }),
                     () => service.GetByMemberIdAsync(4),
                     () => service.GetActiveMembersAsync(),
                     () => service.SearchByNameAsync("ade"),
                 })
        {
            sql.Sql.Clear();
            await action();
            Assert.Contains("FROM [vw_membersODO]", Last(sql));
        }
    }

    [Fact]
    public async Task Journal_queries_translate()
    {
        var (db, sql) = JournalContext();
        await using var _ = db;
        var service = new CibnJournalService(db);

        await service.GetAllJournalsAsync(new JournalSearchDto { MemberNo = "M1", Dc = "D", Page = 2, Limit = 3 });
        var list = Last(sql);
        Assert.Contains("FROM [Journal]", list);
        Assert.Contains("[j].[Member_No] = @", list);
        Assert.Contains("[j].[D_C] = @", list);
        Assert.Contains("ORDER BY [j].[Journal_Seqno]", list);

        sql.Sql.Clear();
        await service.SearchJournalsAsync("x", 1, 100);
        Assert.Contains("[j].[Journal_ID] LIKE @", Last(sql));

        sql.Sql.Clear();
        await Assert.ThrowsAsync<Exceptions.HttpException>(() => service.GetJournalBySeqnoAsync("1"));
        Assert.Contains("[j].[Journal_Seqno] = @", Last(sql));

        // Journal_Seqno is an int column: a non-numeric seqno is a 404 without a query.
        var queries = sql.Sql.Count;
        await Assert.ThrowsAsync<Exceptions.HttpException>(() => service.GetJournalBySeqnoAsync("J1"));
        Assert.Equal(queries, sql.Sql.Count);
    }
}
