using System.ComponentModel.DataAnnotations;

namespace RestaurantManagement.Implementation.Dtos.Payment;

/// <summary>
/// Records a customer transfer to a configured bank or wallet account. The server
/// confirms the receipt with the provider before marking the bill paid.
/// </summary>
public class RecordDigitalPaymentRequest
{
    public Guid? BillId { get; set; }

    public Guid? OrderId { get; set; }

    [MaxLength(4096)]
    public string? QrData { get; set; }

    [RegularExpression("^(TELEBIRR|CBE|BOA|DASHEN|AWASH|ZEMEN|CBE_BIRR|SIINQEE|EBIRR|WEGAGEN|KAAFI|ABAY|AMHARA|BUNNA|ZAMZAM|HIJRA)$")]
    public string? Method { get; set; }

    /// <summary>Receipt link decoded from the customer's transaction QR.</summary>
    [MaxLength(500)]
    public string? ReceiptUrl { get; set; }

    /// <summary>Bank transaction number when the receipt link is not available.</summary>
    [MaxLength(120)]
    public string? TransactionNumber { get; set; }

    /// <summary>
    /// Deprecated compatibility field. Only the bank-confirmed amount is used;
    /// anything above the bill is recorded as the waiter's tip.
    /// </summary>
    [Range(0, 1000000.0, ErrorMessage = "AmountPaid cannot be negative.")]
    public decimal? AmountPaid { get; set; }

    [MaxLength(120)]
    public string? PayerName { get; set; }

    [MaxLength(30)]
    public string? AccountNumber { get; set; }

    [MaxLength(30)]
    public string? PhoneNumber { get; set; }
}
