using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cibn.Api.Dtos;

// Payloads exchanged with the eBills (bank) side. They travel AES-encrypted, and the property names are part of
// that contract, so they are serialized with CibnJson.Payload (names written exactly as declared here).

/// <summary>Decrypted body of a validation request (<c>POST /api/validate</c>).</summary>
public class ValidationRequestPayload
{
    public string? SourceBankCode { get; set; }
    public string? SourceBankName { get; set; }
    public string? InstitutionCode { get; set; }
    public string? ChannelCode { get; set; }
    public string? BillerId { get; set; }
    public string? BillerName { get; set; }
    public string? ProductID { get; set; }
    public string? ProductName { get; set; }

    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public double? Amount { get; set; }

    public string? ValidationEndpoint { get; set; }

    /// <summary>Must contain <c>"Membership No"</c>; may contain <c>Phone</c> and anything else the bank sends.</summary>
    public Dictionary<string, JsonElement> Params { get; set; } = new();
}

public class ValidationResponsePayload
{
    public string Message { get; set; } = string.Empty;

    /// <summary>Amount to be paid if not configured on the portal.</summary>
    public double? Amount { get; set; }

    public bool HasError { get; set; }
    public Dictionary<string, JsonElement> Params { get; set; } = new();
    public List<string> ErrorMessages { get; set; } = [];
}

public class NotificationParams
{
    public string? ReferenceNumber { get; set; }
    public string? Phone { get; set; }

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Extra { get; set; }
}

/// <summary>Decrypted body of a payment notification (<c>POST /api/notification</c>).</summary>
public class NotificationPayload
{
    public string? SessionId { get; set; }
    public string? TransactionDate { get; set; }
    public string? TransactionTime { get; set; }

    [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
    public double? Amount { get; set; }

    public string? ChannelCode { get; set; }
    public string? BankName { get; set; }
    public string? BranchName { get; set; }
    public string? BillerName { get; set; }
    public string? NotificationEndPoint { get; set; }
    public string? ProductID { get; set; }
    public string? DestinationInstitutionCode { get; set; }
    public NotificationParams? Params { get; set; }
}

public class NotificationResponsePayload
{
    public string Message { get; set; } = string.Empty;
    public bool HasError { get; set; }
    public List<string> ErrorMessages { get; set; } = [];
}

/// <summary>Shape kept from the original contract (lowercase wire names). Not used by any endpoint yet.</summary>
public class DebtRecord
{
    [JsonPropertyName("paymentId")] public string PaymentId { get; set; } = string.Empty;
    [JsonPropertyName("paymentname")] public string PaymentName { get; set; } = string.Empty;
    [JsonPropertyName("amount")] public string Amount { get; set; } = string.Empty;
}

/// <summary>Shape kept from the original contract (lowercase wire names). Not used by any endpoint yet.</summary>
public class MemberValidationResponse
{
    [JsonPropertyName("respCode")] public string RespCode { get; set; } = string.Empty;
    [JsonPropertyName("memberid")] public int MemberId { get; set; }
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("memcategory")] public string MemCategory { get; set; } = string.Empty;
    [JsonPropertyName("email")] public string Email { get; set; } = string.Empty;
    [JsonPropertyName("phone")] public string Phone { get; set; } = string.Empty;
    [JsonPropertyName("debt")] public List<DebtRecord> Debt { get; set; } = [];
}
