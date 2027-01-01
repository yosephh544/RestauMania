namespace RestaurantManagement.Infrustructure.Enums.Billing;

public enum PaymentMethod
{
    PhonePush,
    QrScan , 
    Cash,

    /// <summary>Customer-to-restaurant Telebirr transfer confirmed with a bank receipt.</summary>
    Telebirr,

    /// <summary>Customer-to-restaurant CBE transfer confirmed with a bank receipt.</summary>
    Cbe,
    Boa,
    Dashen,
    Awash,
    Zemen,
    CbeBirr,
    Siinqee,
    Ebirr,
    Wegagen,
    Kaafi,
    Abay,
    Amhara,
    Bunna,
    Zamzam,
    Hijra
}
