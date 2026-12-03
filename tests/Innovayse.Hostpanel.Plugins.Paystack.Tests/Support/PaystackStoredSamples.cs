using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Support;

/// <summary>
/// JSON documents shaped like Paystack's answers for customers, authorizations, charges of an authorization and single
/// refunds, built from the field names of its Customers, Transactions and Refunds APIs.
/// </summary>
internal static class PaystackStoredSamples
{
    /// <summary>
    /// The customer code used by the samples.
    /// </summary>
    public const string CustomerCode = "CUS_abc123xyz";

    /// <summary>
    /// The email address of the sample customer.
    /// </summary>
    public const string CustomerEmail = "billing@example.com";

    /// <summary>
    /// The authorization code used by the samples.
    /// </summary>
    public const string AuthorizationCode = "AUTH_card1234";

    /// <summary>
    /// The host idempotency key used by the charge tests.
    /// </summary>
    public const string IdempotencyKey = "attempt-0001";

    /// <summary>
    /// The transaction reference the plugin makes from <see cref="IdempotencyKey"/>: a prefix and the first 40 digits of
    /// the SHA-256 of the key, written out here so the tests do not check the code against itself.
    /// </summary>
    public static readonly string ChargeReference = "hp-sc-"
        + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(IdempotencyKey))).ToLowerInvariant()[..40];

    /// <summary>
    /// The path that reads the sample customer.
    /// </summary>
    public const string CustomerPath = "/customer/" + CustomerCode;

    /// <summary>
    /// The path that reads the transaction of the sample charge.
    /// </summary>
    public static readonly string ChargeVerifyPath = "/transaction/verify/" + ChargeReference;

    /// <summary>
    /// The path that charges an authorization.
    /// </summary>
    public const string ChargePath = "/transaction/charge_authorization";

    /// <summary>
    /// The path that deactivates an authorization.
    /// </summary>
    public const string DeactivatePath = "/customer/authorization/deactivate";

    /// <summary>
    /// Builds one authorization object.
    /// </summary>
    /// <param name="code">The authorization code.</param>
    /// <param name="reusable">Whether Paystack allows it to be charged again.</param>
    /// <param name="channel">The channel word.</param>
    /// <param name="expMonth">The expiry month, written as text the way Paystack does.</param>
    /// <param name="expYear">The expiry year, written as text the way Paystack does.</param>
    /// <returns>The JSON object.</returns>
    public static string Authorization(
        string code = AuthorizationCode,
        bool reusable = true,
        string channel = "card",
        string expMonth = "12",
        string expYear = "2099")
    {
        return "{\"authorization_code\":\"" + code + "\",\"bin\":\"408408\",\"last4\":\"4081\",\"exp_month\":\""
            + expMonth + "\",\"exp_year\":\"" + expYear + "\",\"channel\":\"" + channel
            + "\",\"card_type\":\"visa\",\"brand\":\"visa\",\"reusable\":" + (reusable ? "true" : "false")
            + ",\"signature\":\"SIG_x\"}";
    }

    /// <summary>
    /// Builds the answer to fetching or creating a customer.
    /// </summary>
    /// <param name="code">The customer code.</param>
    /// <param name="authorizations">The authorization objects of the customer.</param>
    /// <returns>The JSON.</returns>
    public static string Customer(string code = CustomerCode, params string[] authorizations)
    {
        return "{\"status\":true,\"message\":\"Customer retrieved\",\"data\":{\"customer_code\":\"" + code
            + "\",\"email\":\"" + CustomerEmail + "\",\"authorizations\":[" + string.Join(",", authorizations) + "]}}";
    }

    /// <summary>
    /// Builds a transaction that carries an authorization and a customer, as verify and the charge answer it.
    /// </summary>
    /// <param name="status">The status word.</param>
    /// <param name="reference">The transaction reference.</param>
    /// <param name="saveFor">The customer code in the metadata, or <see langword="null"/> for none.</param>
    /// <param name="customerCode">The customer code Paystack recorded.</param>
    /// <param name="authorization">The authorization object, or <see langword="null"/> for none.</param>
    /// <param name="currency">The alphabetic currency code.</param>
    /// <param name="amount">The amount as JSON number text.</param>
    /// <returns>The JSON.</returns>
    public static string Transaction(
        string status,
        string reference,
        string? saveFor = null,
        string customerCode = CustomerCode,
        string? authorization = null,
        string currency = "NGN",
        string amount = "1050000")
    {
        var data = "\"status\":\"" + status + "\",\"reference\":\"" + reference + "\",\"amount\":" + amount
            + ",\"currency\":\"" + currency + "\",\"customer\":{\"customer_code\":\"" + customerCode + "\"}";
        if (saveFor is not null)
        {
            data += ",\"metadata\":{\"hostpanel_save_for\":\"" + saveFor + "\"}";
        }

        if (authorization is not null)
        {
            data += ",\"authorization\":" + authorization;
        }

        return "{\"status\":true,\"message\":\"ok\",\"data\":{" + data + "}}";
    }

    /// <summary>
    /// Builds the answer to fetching one refund.
    /// </summary>
    /// <param name="id">The refund id as JSON number text.</param>
    /// <param name="status">The status word.</param>
    /// <param name="transactionReference">The reference of the transaction the refund belongs to.</param>
    /// <returns>The JSON.</returns>
    public static string RefundFetch(string id, string status, string transactionReference = PaystackSamples.Reference)
    {
        return "{\"status\":true,\"message\":\"Refund retrieved\",\"data\":{\"id\":" + id + ",\"status\":\"" + status
            + "\",\"transaction\":{\"reference\":\"" + transactionReference + "\"}}}";
    }
}
