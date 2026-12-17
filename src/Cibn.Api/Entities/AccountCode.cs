using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace Cibn.Api.Entities;

/// <remarks>
/// Returned to API clients as-is, so the JSON names are pinned to the PascalCase names the original API emitted.
/// </remarks>
[Table("AccountCode")]
public class AccountCode
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    [Column("DueCode", TypeName = "varchar(50)")]
    [JsonPropertyName("DueCode")]
    public int DueCode { get; set; }

    [Column("ParentCode", TypeName = "nvarchar(255)")]
    [JsonPropertyName("ParentCode")]
    public string? ParentCode { get; set; }

    [Column("Description", TypeName = "nvarchar(255)")]
    [JsonPropertyName("Description")]
    public string? Description { get; set; }

    [Column("Division", TypeName = "nvarchar(255)")]
    [JsonPropertyName("Division")]
    public string? Division { get; set; }
}
