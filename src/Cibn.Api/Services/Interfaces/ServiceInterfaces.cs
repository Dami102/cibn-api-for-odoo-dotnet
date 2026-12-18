using Cibn.Api.Dtos;
using Cibn.Api.Dtos.Responses;
using Cibn.Api.Entities;

namespace Cibn.Api.Services.Interfaces;

public interface ICibnAuthService
{
    Task<LoginResponseDto> LoginAsync(LoginDto details, CancellationToken cancellationToken = default);
    Task<RegisterResponseDto> RegisterAsync(RegisterDto details, CancellationToken cancellationToken = default);
    Task<LoginResponseDto> RefreshTokenAsync(RefreshTokenDto details, CancellationToken cancellationToken = default);
}

public interface ICibnMemberService
{
    Task<Paged<MemberResponseDto>> GetAllMembersAsync(MemberSearchDto searchDto, CancellationToken cancellationToken = default);

    /// <exception cref="Exceptions.HttpException">404 when the member does not exist.</exception>
    Task<MemberDetailedResponseDto> GetMemberByIdAsync(long id, CancellationToken cancellationToken = default);

    Task<Paged<MemberResponseDto>> SearchMembersAsync(string term, int page, int limit, SortOrder sort = SortOrder.Desc, CancellationToken cancellationToken = default);
}

public interface ICibnJournalService
{
    Task<Paged<JournalResponseDto>> GetAllJournalsAsync(JournalSearchDto searchDto, CancellationToken cancellationToken = default);

    /// <exception cref="Exceptions.HttpException">404 when the journal does not exist.</exception>
    Task<JournalDetailedResponseDto> GetJournalBySeqnoAsync(string seqno, CancellationToken cancellationToken = default);

    Task<Paged<JournalResponseDto>> SearchJournalsAsync(string term, int page, int limit, SortOrder sort = SortOrder.Desc, CancellationToken cancellationToken = default);
}

public interface ICibnPaymentService
{
    Task<Paged<PaymentResponseDto>> GetAllPaymentsAsync(PaymentSearchDto searchDto, CancellationToken cancellationToken = default);

    /// <exception cref="Exceptions.HttpException">404 when the payment does not exist.</exception>
    Task<PaymentResponseDto> GetPaymentByTransactionIdAsync(string transactionId, CancellationToken cancellationToken = default);

    Task<Paged<PaymentResponseDto>> SearchPaymentsAsync(string term, int page, int limit, SortOrder sort = SortOrder.Desc, CancellationToken cancellationToken = default);
}

public interface ICibnOutstandingService
{
    Task<Paged<Outstanding>> GetAllAsync(OutstandingSearchDto searchDto, CancellationToken cancellationToken = default);
    Task<Outstanding?> GetByMemberIdAsync(int memberId, CancellationToken cancellationToken = default);
    Task<List<Outstanding>> GetPaidOutstandingAsync(CancellationToken cancellationToken = default);
}

public interface ICibnPaymentCategoryService
{
    /// <summary>Pages only when <paramref name="page"/> or <paramref name="limit"/> is given; otherwise every category.</summary>
    Task<Paged<PaymentCategory>> GetAllAsync(int? page, int? limit, SortOrder sort = SortOrder.Desc, CancellationToken cancellationToken = default);
}

public interface ICibnAccountCodeService
{
    Task<Paged<AccountCode>> GetAllAsync(AccountCodeSearchDto searchDto, CancellationToken cancellationToken = default);
}

public interface IMembersOdooViewService
{
    Task<Paged<MembersOdooView>> GetAllAsync(MemberOdooViewSearchDto searchDto, CancellationToken cancellationToken = default);
    Task<Paged<VwOutstandingsDto>> GetOutstandingAsync(MemberOdooViewSearchDto searchDto, CancellationToken cancellationToken = default);
    Task<MembersOdooView?> GetByMemberIdAsync(int memberId, CancellationToken cancellationToken = default);
    Task<List<MembersOdooView>> GetActiveMembersAsync(CancellationToken cancellationToken = default);
    Task<List<MembersOdooView>> SearchByNameAsync(string name, CancellationToken cancellationToken = default);
}
