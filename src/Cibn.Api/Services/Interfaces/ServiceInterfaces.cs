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
    Task<List<MemberResponseDto>> GetAllMembersAsync(MemberSearchDto searchDto, CancellationToken cancellationToken = default);

    /// <exception cref="Exceptions.HttpException">404 when the member does not exist.</exception>
    Task<MemberDetailedResponseDto> GetMemberByIdAsync(long id, CancellationToken cancellationToken = default);

    Task<List<MemberResponseDto>> SearchMembersAsync(string? searchTerm, CancellationToken cancellationToken = default);
}

public interface ICibnJournalService
{
    Task<List<JournalResponseDto>> GetAllJournalsAsync(JournalSearchDto searchDto, CancellationToken cancellationToken = default);

    /// <exception cref="Exceptions.HttpException">404 when the journal does not exist.</exception>
    Task<JournalDetailedResponseDto> GetJournalBySeqnoAsync(string seqno, CancellationToken cancellationToken = default);

    Task<List<JournalResponseDto>> SearchJournalsAsync(string? searchTerm, CancellationToken cancellationToken = default);
}

public interface ICibnPaymentService
{
    Task<List<PaymentResponseDto>> GetAllPaymentsAsync(PaymentSearchDto searchDto, CancellationToken cancellationToken = default);

    /// <exception cref="Exceptions.HttpException">404 when the payment does not exist.</exception>
    Task<PaymentResponseDto> GetPaymentByTransactionIdAsync(string transactionId, CancellationToken cancellationToken = default);

    Task<List<PaymentResponseDto>> SearchPaymentsAsync(string? searchTerm, CancellationToken cancellationToken = default);
}

public interface ICibnOutstandingService
{
    Task<List<Outstanding>> GetAllAsync(OutstandingSearchDto searchDto, CancellationToken cancellationToken = default);
    Task<Outstanding?> GetByMemberIdAsync(int memberId, CancellationToken cancellationToken = default);
    Task<List<Outstanding>> GetPaidOutstandingAsync(CancellationToken cancellationToken = default);
}

public interface ICibnPaymentCategoryService
{
    Task<List<PaymentCategory>> GetAllAsync(CancellationToken cancellationToken = default);
}

public interface ICibnAccountCodeService
{
    Task<List<AccountCode>> GetAllAsync(AccountCodeSearchDto searchDto, CancellationToken cancellationToken = default);
}

public interface IMembersOdooViewService
{
    Task<List<MembersOdooView>> GetAllAsync(MemberOdooViewSearchDto searchDto, CancellationToken cancellationToken = default);
    Task<List<VwOutstandingsDto>> GetOutstandingAsync(MemberOdooViewSearchDto searchDto, CancellationToken cancellationToken = default);
    Task<MembersOdooView?> GetByMemberIdAsync(int memberId, CancellationToken cancellationToken = default);
    Task<List<MembersOdooView>> GetActiveMembersAsync(CancellationToken cancellationToken = default);
    Task<List<MembersOdooView>> SearchByNameAsync(string name, CancellationToken cancellationToken = default);
}
