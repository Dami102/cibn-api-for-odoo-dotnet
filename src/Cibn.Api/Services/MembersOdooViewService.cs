using System.Reflection;
using Cibn.Api.Data;
using Cibn.Api.Dtos;
using Cibn.Api.Dtos.Responses;
using Cibn.Api.Entities;
using Cibn.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace Cibn.Api.Services;

/// <summary>Reads the <c>vw_membersODO</c> view, which feeds the Odoo integration.</summary>
public sealed class MembersOdooViewService(CibnDbContext db) : IMembersOdooViewService
{
    /// <summary>
    /// The products whose amount lives on the view as a column of the same name. Today that is only
    /// <c>AnnualSub</c> and <c>Arrears</c>; any key from <see cref="ProductFields"/> that is added to the view entity is
    /// picked up automatically.
    /// </summary>
    private static readonly (ProductField Field, PropertyInfo Column)[] ProductColumns = ProductFields.All
        .Select(field => (Field: field, Column: typeof(MembersOdooView).GetProperty(field.Key)))
        .Where(pair => pair.Column is not null && pair.Column.PropertyType == typeof(decimal?))
        .Select(pair => (pair.Field, pair.Column!))
        .ToArray();

    public async Task<Paged<MembersOdooView>> GetAllAsync(MemberOdooViewSearchDto searchDto, CancellationToken cancellationToken = default)
    {
        var query = db.MembersOdooView.AsNoTracking();

        if (!string.IsNullOrEmpty(searchDto.MemberId))
        {
            var memberId = QueryParsing.ParseId(searchDto.MemberId, "memberId");
            query = query.Where(member => member.MemberId == memberId);
        }

        var rows = await query
            .OrderByDirection(member => member.MemberId, searchDto.Sort)
            .Skip(QueryParsing.Offset(searchDto.Page, searchDto.Limit))
            .Take(searchDto.Limit)
            .ToListAsync(cancellationToken);
        var total = await query.TotalAsync(searchDto.Page, searchDto.Limit, rows.Count, cancellationToken);

        await FillStateCodesAsync(rows, cancellationToken);
        return new Paged<MembersOdooView>(rows, total, searchDto.Page, searchDto.Limit);
    }

    /// <summary>
    /// The view holds only the state name. The state code comes from Members, for the members on this page; a member
    /// that Members does not list gets <c>null</c>.
    /// </summary>
    private async Task FillStateCodesAsync(List<MembersOdooView> rows, CancellationToken cancellationToken)
    {
        var ids = rows.Select(row => row.MemberId).Distinct().ToList();
        if (ids.Count == 0)
        {
            return;
        }

        var codes = new Dictionary<long, string?>();
        var found = await db.Members
            .AsNoTracking()
            .Where(member => ids.Contains(member.MemberId))
            .Select(member => new { member.MemberId, member.StateId })
            .ToListAsync(cancellationToken);

        foreach (var row in found)
        {
            codes.TryAdd(row.MemberId, row.StateId);
        }

        foreach (var row in rows)
        {
            row.StateId = codes.GetValueOrDefault(row.MemberId);
        }
    }

    /// <summary>Members that currently owe something (arrears or an annual subscription), optionally within a billing-date range.</summary>
    public async Task<Paged<VwOutstandingsDto>> GetOutstandingAsync(MemberOdooViewSearchDto searchDto, CancellationToken cancellationToken = default)
    {
        var query = db.MembersOdooView
            .AsNoTracking()
            .Where(member => member.Arrears > 0 || member.AnnualSub > 0);

        if (!string.IsNullOrEmpty(searchDto.MemberId))
        {
            var memberId = QueryParsing.ParseId(searchDto.MemberId, "memberId");
            query = query.Where(member => member.MemberId == memberId);
        }

        // An empty start date means "no date filter". Otherwise the range is inclusive on both ends.
        if (searchDto.StartDate != string.Empty)
        {
            var start = QueryParsing.ParseUtcDate(searchDto.StartDate, "startDate");
            var end = QueryParsing.ParseUtcDate(searchDto.EndDate, "endDate");
            query = query.Where(member => member.BillingDate >= start && member.BillingDate <= end);
        }

        var outstandings = await query
            .OrderByDirection(member => member.MemberId, searchDto.Sort)
            .Skip(QueryParsing.Offset(searchDto.Page, searchDto.Limit))
            .Take(searchDto.Limit)
            .ToListAsync(cancellationToken);
        var total = await query.TotalAsync(searchDto.Page, searchDto.Limit, outstandings.Count, cancellationToken);

        await FillStateCodesAsync(outstandings, cancellationToken);
        return new Paged<VwOutstandingsDto>(outstandings.Select(ToOutstandingDto).ToList(), total, searchDto.Page, searchDto.Limit);
    }

    public async Task<MembersOdooView?> GetByMemberIdAsync(int memberId, CancellationToken cancellationToken = default)
    {
        var member = await db.MembersOdooView.AsNoTracking().FirstOrDefaultAsync(row => row.MemberId == memberId, cancellationToken);
        if (member is not null)
        {
            await FillStateCodesAsync([member], cancellationToken);
        }

        return member;
    }

    public Task<List<MembersOdooView>> GetActiveMembersAsync(CancellationToken cancellationToken = default) =>
        db.MembersOdooView.AsNoTracking().Where(member => member.Status == "Active").ToListAsync(cancellationToken);

    public Task<List<MembersOdooView>> SearchByNameAsync(string name, CancellationToken cancellationToken = default)
    {
        var pattern = QueryParsing.Contains(name);
        return db.MembersOdooView
            .AsNoTracking()
            .Where(member => EF.Functions.Like(member.Surname!, pattern)
                             || EF.Functions.Like(member.FirstName!, pattern)
                             || EF.Functions.Like(member.OtherName!, pattern))
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Copies the member's own fields across and folds every product amount into <c>products</c>. A product is listed
    /// when its amount is zero or positive, or unknown (<c>null</c>) — <c>null</c> passes the original's
    /// <c>amount &gt;= 0</c> test, because JavaScript treats <c>null</c> as 0 — so the AnnualSub and Arrears entries are
    /// present for every row.
    /// </summary>
    internal static VwOutstandingsDto ToOutstandingDto(MembersOdooView member) => new()
    {
        MemberId = member.MemberId,
        Surname = member.Surname,
        FirstName = member.FirstName,
        OtherName = member.OtherName,
        Gender = member.Gender,
        Address = member.Address,
        Email = member.Email,
        Mobile = member.Mobile,
        Category = member.Category,
        Status = member.Status,
        Dob = member.Dob,
        Title = member.Title,
        BankName = member.BankName,
        RegDate = member.RegDate,
        YearElected = member.YearElected,
        PaymentStatus = member.PaymentStatus,
        DCountry = member.DCountry,
        State = member.State,
        StateId = member.StateId,
        BillingDate = member.BillingDate,
        Products = ProductColumns
            .Select(pair => (pair.Field, Amount: (decimal?)pair.Column.GetValue(member)))
            .Where(pair => pair.Amount is null or >= 0)
            .Select(pair => new OutstandingProductDto
            {
                Id = pair.Field.Id,
                KeyName = pair.Field.Key,
                Description = pair.Field.Description,
                Amount = pair.Amount,
            })
            .ToList(),
    };
}
