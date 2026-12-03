namespace Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

/// <summary>
/// A payment channel of Paystack's checkout, the closed set the <c>channels</c> member of a transaction accepts. The
/// wire word of each member is written once in <see cref="Domain.PaystackChannels"/>. Values start at 1.
/// </summary>
internal enum PaystackChannel
{
    /// <summary>
    /// A debit or credit card.
    /// </summary>
    Card = 1,

    /// <summary>
    /// A pay with bank account flow.
    /// </summary>
    Bank = 2,

    /// <summary>
    /// Apple Pay.
    /// </summary>
    ApplePay = 3,

    /// <summary>
    /// A USSD code the payer dials.
    /// </summary>
    Ussd = 4,

    /// <summary>
    /// A QR code the payer scans.
    /// </summary>
    Qr = 5,

    /// <summary>
    /// A mobile money wallet.
    /// </summary>
    MobileMoney = 6,

    /// <summary>
    /// A transfer to a temporary bank account.
    /// </summary>
    BankTransfer = 7,

    /// <summary>
    /// An instant electronic funds transfer from a South African bank.
    /// </summary>
    Eft = 8,

    /// <summary>
    /// Capitec Pay.
    /// </summary>
    CapitecPay = 9,

    /// <summary>
    /// PayAttitude.
    /// </summary>
    PayAttitude = 10,
}
