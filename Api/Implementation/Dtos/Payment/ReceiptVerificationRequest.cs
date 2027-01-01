using System.ComponentModel.DataAnnotations;

namespace RestaurantManagement.Implementation.Dtos.Payment;

/// <summary>
/// Asks the server to confirm a supported bank or wallet receipt before recording payment.
/// </summary>
public class ReceiptVerificationRequest
{
    [Required(ErrorMessage = "Method is required.")]
    [RegularExpression("^(TELEBIRR|CBE|BOA|DASHEN|AWASH|ZEMEN|CBE_BIRR|SIINQEE|EBIRR|WEGAGEN|KAAFI|ABAY|AMHARA|BUNNA|ZAMZAM|HIJRA)$", ErrorMessage = "Select a supported bank or wallet.")]
    public string Method { get; set; } = default!;

    [MaxLength(500)]
    public string? ReceiptUrl { get; set; }

    [MaxLength(120)]
    public string? TransactionNumber { get; set; }

    [MaxLength(4096)]
    public string? QrData { get; set; }

    [MaxLength(30)]
    public string? AccountNumber { get; set; }

    [MaxLength(30)]
    public string? PhoneNumber { get; set; }
}
