using Cibn.Api.Infrastructure;
using Cibn.Api.Services;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Cibn.Api.Dtos;

// Search / query DTOs. Defaults match the original (page 1, 10 per page).

public class AccountCodeSearchDto
{
    public int Page { get; set; } = 1;
    public int Limit { get; set; } = 10;

    /// <summary>Set from the <c>sort</c> query parameter by the controller, so a bad value can answer 400.</summary>
    [BindNever]
    public SortOrder Sort { get; set; } = SortOrder.Desc;
}

public class MemberSearchDto
{
    public string? SearchTerm { get; set; }
    public string? Category { get; set; }
    public string? Status { get; set; }
    public string? State { get; set; }
    public string? Branch { get; set; }
    public int Page { get; set; } = 1;
    public int Limit { get; set; } = 10;

    /// <summary>Set from the <c>sort</c> query parameter by the controller, so a bad value can answer 400.</summary>
    [BindNever]
    public SortOrder Sort { get; set; } = SortOrder.Desc;
}

public class JournalSearchDto
{
    public string? SearchTerm { get; set; }
    public string? JournalId { get; set; }
    public string? MemberNo { get; set; }
    public string? Dc { get; set; }
    public string? PayMethod { get; set; }
    public string? PostFlag { get; set; }
    public string? StartDate { get; set; }
    public string? EndDate { get; set; }
    public int Page { get; set; } = 1;
    public int Limit { get; set; } = 10;

    /// <summary>Set from the <c>sort</c> query parameter by the controller, so a bad value can answer 400.</summary>
    [BindNever]
    public SortOrder Sort { get; set; } = SortOrder.Desc;
}

public class PaymentSearchDto
{
    public int Page { get; set; } = 1;
    public int Limit { get; set; } = 10;

    /// <summary>Set from the <c>sort</c> query parameter by the controller, so a bad value can answer 400.</summary>
    [BindNever]
    public SortOrder Sort { get; set; } = SortOrder.Desc;
    public string? MemberNo { get; set; }
    public string? PaymentId { get; set; }
    public string? CYear { get; set; }
    public string? PaymentOption { get; set; }
    public string? TransactionId { get; set; }
    public string? PayStackRef { get; set; }

    /// <summary>Empty means "no date filter".</summary>
    public string StartDate { get; set; } = string.Empty;

    /// <summary>Defaults to now (ISO-8601) when the caller doesn't supply one.</summary>
    public string EndDate { get; set; } = IsoDates.NowIso();
}

public class OutstandingSearchDto
{
    public int Page { get; set; } = 1;
    public int Limit { get; set; } = 10;

    /// <summary>Set from the <c>sort</c> query parameter by the controller, so a bad value can answer 400.</summary>
    [BindNever]
    public SortOrder Sort { get; set; } = SortOrder.Desc;
    public string? MemberId { get; set; }
    public string? PaymentOption { get; set; }
    public string? TransactionId { get; set; }
}

public class MemberOdooViewSearchDto
{
    public int Page { get; set; } = 1;
    public int Limit { get; set; } = 10;

    /// <summary>Set from the <c>sort</c> query parameter by the controller, so a bad value can answer 400.</summary>
    [BindNever]
    public SortOrder Sort { get; set; } = SortOrder.Desc;
    public string? MemberId { get; set; }

    /// <summary>Empty means "no date filter".</summary>
    public string StartDate { get; set; } = string.Empty;

    public string EndDate { get; set; } = IsoDates.Today();
}
