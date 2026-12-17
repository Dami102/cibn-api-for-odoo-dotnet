using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Cibn.Api.Entities;

/// <summary>
/// Maps <c>refresh_tokens</c>. The table is not created by this application (the original ran TypeORM with
/// <c>synchronize: false</c>); see <c>docs/refresh_tokens.sql</c> if you need to create it.
/// </summary>
[Table("refresh_tokens")]
public class RefreshToken
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    [Column("id")]
    public int Id { get; set; }

    [Column("memberId")]
    public long MemberId { get; set; }

    public Member? Member { get; set; }

    /// <summary>bcrypt hash of the issued refresh token.</summary>
    [Column("token")]
    public string Token { get; set; } = string.Empty;

    [Column("expiresAt", TypeName = "datetime2")]
    public DateTime ExpiresAt { get; set; }

    [Column("revoked")]
    public bool Revoked { get; set; }

    [Column("createdAt", TypeName = "datetime2")]
    public DateTime CreatedAt { get; set; }

    [Column("updatedAt", TypeName = "datetime2")]
    public DateTime UpdatedAt { get; set; }
}
