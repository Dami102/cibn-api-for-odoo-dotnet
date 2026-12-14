namespace Cibn.Api.Dtos;

public class LoginDto
{
    /// <example>john@example.com</example>
    public string? Email { get; set; }

    /// <example>password123</example>
    public string? Password { get; set; }
}

public class RefreshTokenDto
{
    public string? RefreshToken { get; set; }
}

/// <summary>Registration request. Only a subset of these fields is persisted; see <c>CibnAuthService</c>.</summary>
public class RegisterDto
{
    public string? Email { get; set; }
    public string? Password { get; set; }
    public string? Status { get; set; }
    public string? PaymentStatus { get; set; }
    public string? BankName { get; set; }
    public string? State { get; set; }
    public string? Gender { get; set; }
    public string? Title { get; set; }
    public string? Surname { get; set; }
    public string? FirstName { get; set; }
    public string? OtherName { get; set; }
    public string? OfficeEmail { get; set; }
    public string? Address { get; set; }
    public string? Mobile { get; set; }
    public string? Telephone { get; set; }
    public string? OfficePhone { get; set; }
    public string? Category { get; set; }
    public DateTime? Dob { get; set; }
    public string? Nin { get; set; }
    public string? Image { get; set; }
    public DateTime? RegDate { get; set; }
    public int? RoomId { get; set; }
    public DateTime? Time { get; set; }
    public string? BankAddress { get; set; }
    public string? BankCode { get; set; }
    public string? ApplicantId { get; set; }
    public string? Country { get; set; }
    public string? StaffId { get; set; }
    public string? Department { get; set; }
    public string? Zone { get; set; }
    public DateTime? McibYear { get; set; }
    public DateTime? FcibYear { get; set; }
}
