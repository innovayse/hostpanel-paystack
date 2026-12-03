namespace Innovayse.Hostpanel.Plugins.Paystack.Infrastructure;

/// <summary>
/// The Paystack endpoints this plugin calls, from the Transactions, Customers and Refunds documentation. The plugin calls one host
/// in both modes and lets the key choose the environment, which the README lists as an assumption to confirm.
/// </summary>
internal static class PaystackEndpoints
{
    /// <summary>
    /// The host of the Paystack API.
    /// </summary>
    public const string BaseAddress = "https://api.paystack.co";

    /// <summary>
    /// The path that creates a transaction with a POST.
    /// </summary>
    public const string Initialize = "/transaction/initialize";

    /// <summary>
    /// The collection of refunds: create one with a POST, list them with a GET.
    /// </summary>
    public const string Refunds = "/refund";

    /// <summary>
    /// The path that creates a customer with a POST.
    /// </summary>
    public const string Customers = "/customer";

    /// <summary>
    /// The path that charges an authorization with a POST.
    /// </summary>
    public const string ChargeAuthorization = "/transaction/charge_authorization";

    /// <summary>
    /// The path that deactivates an authorization with a POST.
    /// </summary>
    public const string DeactivateAuthorization = "/customer/authorization/deactivate";

    /// <summary>
    /// The most refunds one page of the list holds, and the page size asked for.
    /// </summary>
    public const int MaxRefundsPerPage = 100;

    /// <summary>
    /// The path that reads a transaction by its reference.
    /// </summary>
    private const string VerifyPrefix = "/transaction/verify/";

    /// <summary>
    /// The query key that narrows the list of refunds to one transaction.
    /// </summary>
    private const string ReferenceKey = "reference";

    /// <summary>
    /// The query key that sets the page size of the list.
    /// </summary>
    private const string PerPageKey = "perPage";

    /// <summary>
    /// Gets the path that reads one customer by its code or its email address.
    /// </summary>
    /// <param name="codeOrEmail">The customer code or email; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string Customer(string codeOrEmail)
    {
        return Customers + "/" + Uri.EscapeDataString(codeOrEmail);
    }

    /// <summary>
    /// Gets the path that reads one refund.
    /// </summary>
    /// <param name="refundId">The refund id; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string Refund(string refundId)
    {
        return Refunds + "/" + Uri.EscapeDataString(refundId);
    }

    /// <summary>
    /// Gets the path that reads one transaction.
    /// </summary>
    /// <param name="reference">The Paystack transaction reference; escaped so it can never change the path.</param>
    /// <returns>The path.</returns>
    public static string Verify(string reference)
    {
        return VerifyPrefix + Uri.EscapeDataString(reference);
    }

    /// <summary>
    /// Gets the path and query that list the refunds of a transaction on one page.
    /// </summary>
    /// <param name="reference">The Paystack transaction reference; escaped so it can never change the query.</param>
    /// <returns>The path with its query.</returns>
    public static string RefundsOf(string reference)
    {
        return $"{Refunds}?{ReferenceKey}={Uri.EscapeDataString(reference)}&{PerPageKey}={MaxRefundsPerPage}";
    }
}
