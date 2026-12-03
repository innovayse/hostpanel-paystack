namespace Innovayse.Hostpanel.Plugins.Paystack.Domain;

/// <summary>
/// The names of the operations this plugin performs against Paystack, written once so a log line, an exception message
/// and a caller agree on them.
/// </summary>
internal static class PaystackOperations
{
    /// <summary>
    /// Creating the transaction the payer pays.
    /// </summary>
    public const string Initialize = "initialize transaction";

    /// <summary>
    /// Reading a transaction by its reference.
    /// </summary>
    public const string Verify = "verify transaction";

    /// <summary>
    /// Listing the refunds of a transaction.
    /// </summary>
    public const string ListRefunds = "list refunds";

    /// <summary>
    /// Creating a refund.
    /// </summary>
    public const string CreateRefund = "create refund";

    /// <summary>
    /// Reading one refund by its id.
    /// </summary>
    public const string FetchRefund = "fetch refund";

    /// <summary>
    /// Reading a customer by its code or email address.
    /// </summary>
    public const string FetchCustomer = "fetch customer";

    /// <summary>
    /// Creating a customer.
    /// </summary>
    public const string CreateCustomer = "create customer";

    /// <summary>
    /// Charging an authorization the payer made earlier.
    /// </summary>
    public const string ChargeAuthorization = "charge authorization";

    /// <summary>
    /// Deactivating an authorization.
    /// </summary>
    public const string DeactivateAuthorization = "deactivate authorization";
}
