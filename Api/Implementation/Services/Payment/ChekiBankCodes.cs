using RestaurantManagement.Infrustructure.Enums.Billing;

namespace RestaurantManagement.Implementation.Services.Payment;

public static class ChekiBankCodes
{
    public const string VerificationUrl = "https://cheki.et/api/verify";

    private static readonly IReadOnlyDictionary<string, string> ApiCodes = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["BOA"] = "boa",
        ["DASHEN"] = "dashen",
        ["AWASH"] = "awash",
        ["ZEMEN"] = "zemen",
        ["CBE_BIRR"] = "cbebirr",
        ["SIINQEE"] = "siinqee",
        ["EBIRR"] = "ebirr",
        ["WEGAGEN"] = "wegagen",
        ["KAAFI"] = "kaafi",
        ["ABAY"] = "abay",
        ["AMHARA"] = "amhara",
        ["BUNNA"] = "bunna",
        ["ZAMZAM"] = "zamzam",
        ["HIJRA"] = "hijra"
    };

    private static readonly IReadOnlyDictionary<string, string> BankNames = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["BOA"] = "Bank of Abyssinia",
        ["DASHEN"] = "Dashen Bank",
        ["AWASH"] = "Awash Bank",
        ["ZEMEN"] = "Zemen Bank",
        ["CBE_BIRR"] = "CBE Birr",
        ["SIINQEE"] = "Siinqee Bank",
        ["EBIRR"] = "eBirr",
        ["WEGAGEN"] = "Wegagen Bank",
        ["KAAFI"] = "KAAFI Microfinance",
        ["ABAY"] = "Abay Bank",
        ["AMHARA"] = "Amhara Bank",
        ["BUNNA"] = "Bunna International Bank",
        ["ZAMZAM"] = "ZamZam Bank",
        ["HIJRA"] = "Hijra Bank"
    };

    private static readonly IReadOnlyDictionary<string, string[]> ReceiptHosts = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["BOA"] = ["cs.bankofabyssinia.com"],
        ["DASHEN"] = ["receipts.dashenbanksc.com"],
        ["AWASH"] = ["awashpay.awashbank.com"],
        ["ZEMEN"] = ["share.zemenbank.com"],
        ["CBE_BIRR"] = ["cbepay1.cbe.com.et"],
        ["SIINQEE"] = ["receipts.siinqeebank.com", "receipt.ebirr.com"],
        ["EBIRR"] = ["receipt.ebirr.com"],
        ["WEGAGEN"] = ["transinfo.wegagenbanksc.com.et"],
        ["KAAFI"] = ["receipt.ebirr.com"],
        ["ABAY"] = ["abaymobile.com.et"],
        ["AMHARA"] = ["transaction.amharabank.com.et"],
        ["BUNNA"] = ["online.bunnabanksc.com"],
        ["ZAMZAM"] = ["receipt-backend.zamzambank.com.et"],
        ["HIJRA"] = ["receipt.hijradigital.com"]
    };

    public static IEnumerable<string> PaymentCodes => ApiCodes.Keys;

    public static bool TryGetApiCode(string paymentCode, out string apiCode)
        => ApiCodes.TryGetValue(paymentCode, out apiCode!);

    public static bool TryGetBankName(string paymentCode, out string bankName)
        => BankNames.TryGetValue(paymentCode, out bankName!);

    public static bool IsAllowedReceiptUrl(string paymentCode, Uri uri)
        => uri.Scheme == Uri.UriSchemeHttps && uri.IsDefaultPort && uri.UserInfo.Length == 0 &&
            ReceiptHosts.TryGetValue(paymentCode, out var hosts) &&
            hosts.Contains(uri.Host, StringComparer.OrdinalIgnoreCase);

    public static bool TryGetPaymentMethod(string paymentCode, out PaymentMethod method)
    {
        method = paymentCode switch
        {
            "BOA" => PaymentMethod.Boa,
            "DASHEN" => PaymentMethod.Dashen,
            "AWASH" => PaymentMethod.Awash,
            "ZEMEN" => PaymentMethod.Zemen,
            "CBE_BIRR" => PaymentMethod.CbeBirr,
            "SIINQEE" => PaymentMethod.Siinqee,
            "EBIRR" => PaymentMethod.Ebirr,
            "WEGAGEN" => PaymentMethod.Wegagen,
            "KAAFI" => PaymentMethod.Kaafi,
            "ABAY" => PaymentMethod.Abay,
            "AMHARA" => PaymentMethod.Amhara,
            "BUNNA" => PaymentMethod.Bunna,
            "ZAMZAM" => PaymentMethod.Zamzam,
            "HIJRA" => PaymentMethod.Hijra,
            _ => default
        };
        return ApiCodes.ContainsKey(paymentCode);
    }
}
