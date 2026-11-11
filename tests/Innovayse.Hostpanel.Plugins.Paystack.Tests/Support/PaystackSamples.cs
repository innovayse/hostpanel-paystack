namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Support;

/// <summary>
/// JSON documents shaped like Paystack's answers, built from the field names of its Transactions and Refunds APIs.
/// </summary>
internal static class PaystackSamples
{
    /// <summary>
    /// The transaction reference used by the samples. The plugin uses the host order number as the reference, so this
    /// is an order number.
    /// </summary>
    public const string Reference = "INV-1001";

    /// <summary>
    /// The checkout address of the sample transaction, as Paystack writes it.
    /// </summary>
    public const string CheckoutUrl = "https://checkout.paystack.com/0peioxfhpn";

    /// <summary>
    /// The refund id used by the samples, as the text the plugin hands back.
    /// </summary>
    public const string RefundId = "3053";

    /// <summary>
    /// The merchant note the plugin writes for the host refund id <c>refund-1</c>, which the first refund of the tests
    /// uses.
    /// </summary>
    public const string RefundNote = "Hostpanel refund, reference refund-1";

    /// <summary>
    /// The path that creates a transaction.
    /// </summary>
    public const string InitializePath = "/transaction/initialize";

    /// <summary>
    /// The path of the refunds collection.
    /// </summary>
    public const string RefundsPath = "/refund";

    /// <summary>
    /// The path that reads the sample transaction.
    /// </summary>
    public const string VerifyPath = "/transaction/verify/" + Reference;

    /// <summary>
    /// Builds the answer to creating a transaction.
    /// </summary>
    /// <param name="reference">The reference, or <see langword="null"/> for none.</param>
    /// <param name="checkoutUrl">The checkout address, or <see langword="null"/> for none.</param>
    /// <returns>The JSON.</returns>
    public static string Created(string? reference = Reference, string? checkoutUrl = CheckoutUrl)
    {
        var data = new List<string>();
        if (checkoutUrl is not null)
        {
            data.Add("\"authorization_url\":\"" + checkoutUrl + "\"");
        }

        data.Add("\"access_code\":\"0peioxfhpn\"");
        if (reference is not null)
        {
            data.Add("\"reference\":\"" + reference + "\"");
        }

        return "{\"status\":true,\"message\":\"Authorization URL created\",\"data\":{" + string.Join(",", data) + "}}";
    }

    /// <summary>
    /// Builds a transaction in a given state. A null argument leaves that member out of the answer, as Paystack may.
    /// </summary>
    /// <param name="status">The status word.</param>
    /// <param name="amount">
    /// The amount as the JSON number text of the lowest unit, or <see langword="null"/> for none.
    /// </param>
    /// <param name="currency">The alphabetic currency code, or <see langword="null"/> for none.</param>
    /// <param name="reference">The transaction reference, or <see langword="null"/> for none.</param>
    /// <returns>The JSON.</returns>
    public static string Transaction(
        string status, string? amount = "1050000", string? currency = "NGN", string? reference = Reference)
    {
        var data = new List<string> { "\"id\":4099260516", "\"status\":\"" + status + "\"" };
        if (reference is not null)
        {
            data.Add("\"reference\":\"" + reference + "\"");
        }

        if (amount is not null)
        {
            data.Add("\"amount\":" + amount);
        }

        if (currency is not null)
        {
            data.Add("\"currency\":\"" + currency + "\"");
        }

        return "{\"status\":true,\"message\":\"Verification successful\",\"data\":{" + string.Join(",", data) + "}}";
    }

    /// <summary>
    /// Builds one refund object.
    /// </summary>
    /// <param name="id">The refund id as JSON number text.</param>
    /// <param name="status">The status word, or <see langword="null"/> for none.</param>
    /// <param name="note">The merchant note recorded on the refund.</param>
    /// <returns>The JSON object.</returns>
    public static string RefundObject(string id = RefundId, string? status = "pending", string note = RefundNote)
    {
        var members = new List<string> { "\"id\":" + id, "\"merchant_note\":\"" + note + "\"" };
        if (status is not null)
        {
            members.Add("\"status\":\"" + status + "\"");
        }

        return "{" + string.Join(",", members) + "}";
    }

    /// <summary>
    /// Builds the answer to creating a refund.
    /// </summary>
    /// <param name="status">The status word.</param>
    /// <returns>The JSON.</returns>
    public static string Refund(string status = "pending")
    {
        return "{\"status\":true,\"message\":\"Refund has been queued for processing\",\"data\":"
            + RefundObject(status: status) + "}";
    }

    /// <summary>
    /// Builds the answer to listing refunds.
    /// </summary>
    /// <param name="pageCount">How many pages Paystack says the whole list has.</param>
    /// <param name="objects">The refund objects, in the order the list holds them.</param>
    /// <returns>The JSON.</returns>
    public static string RefundList(int pageCount, params string[] objects)
    {
        return "{\"status\":true,\"message\":\"Refunds retrieved\",\"data\":[" + string.Join(",", objects)
            + "],\"meta\":{\"total\":" + objects.Length + ",\"perPage\":100,\"page\":1,\"pageCount\":"
            + pageCount + "}}";
    }

    /// <summary>
    /// Builds a Paystack error body.
    /// </summary>
    /// <param name="code">The error code.</param>
    /// <returns>The JSON, including a message the plugin must not repeat.</returns>
    public static string Error(string code)
    {
        return "{\"status\":false,\"message\":\"SECRET-MESSAGE-THAT-MUST-NOT-LEAK\",\"type\":\"api_error\",\"code\":\""
            + code + "\"}";
    }
}
