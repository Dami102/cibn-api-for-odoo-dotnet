using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Cibn.Api.Entities;

[Table("PaymentCategory")]
public class PaymentCategory
{
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    [Column("PaymentId")]
    public int Id { get; set; }

    [Column("Description", TypeName = "nvarchar(255)")]
    public string? Description { get; set; }
}
