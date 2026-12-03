using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Store;
using Hostpanel.Sdk.Plugins.StoredCredentials;
using Innovayse.Hostpanel.Plugins.Paystack.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.Paystack.Domain;
using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Paystack.Application;

/// <summary>
/// The payment methods a customer has stored at Paystack, which are its reusable card authorizations: finding the
/// customer of a client, listing, choosing the default, removing, and charging one without the payer. Paystack keeps
/// the authorizations on the customer, so every method is read live through the customer it belongs to, and a method
/// reference of one client can never act on another's. Paystack has no default method, so the choice is kept in the
/// plugin store.
/// </summary>
internal sealed class PaystackStoredCredentials
{
    /// <summary>
    /// The prefix of the store key under which the default method of a customer is kept.
    /// </summary>
    private const string DefaultKeyPrefix = "default:";

    /// <summary>
    /// The longest name recorded on a customer, in characters; the plugin's own cap.
    /// </summary>
    private const int MaxNameLength = 100;

    /// <summary>
    /// The calls to Paystack.
    /// </summary>
    private readonly IPaystackApi _api;

    /// <summary>
    /// The plugin store the host provides, which keeps the default method of each customer.
    /// </summary>
    private readonly IPluginStore _store;

    /// <summary>
    /// The clock that tells whether a card has expired.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Structured logger; it never receives a customer, a method or an email address.
    /// </summary>
    private readonly ILogger _logger;

    /// <summary>
    /// Initializes the stored credentials.
    /// </summary>
    /// <param name="api">The calls to Paystack.</param>
    /// <param name="store">The plugin store the host provides.</param>
    /// <param name="time">The clock that tells whether a card has expired.</param>
    /// <param name="logger">Structured logger.</param>
    public PaystackStoredCredentials(IPaystackApi api, IPluginStore store, TimeProvider time, ILogger logger)
    {
        _api = api;
        _store = store;
        _time = time;
        _logger = logger;
    }

    /// <summary>
    /// Finds or creates the Paystack customer of a client. Paystack identifies a customer by its email address, so the
    /// customer is looked up by it first and created only when Paystack does not know it, which makes asking again
    /// answer the same customer.
    /// </summary>
    /// <param name="context">The host's client reference and contact details.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The customer reference, which is the Paystack customer code.</returns>
    /// <exception cref="ArgumentException">The context carries no usable email address.</exception>
    /// <exception cref="InvalidOperationException">Paystack answered with no customer code.</exception>
    public async Task<CredentialCustomerResult> EnsureCustomerAsync(
        CredentialCustomerContext context, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!PaystackPayerEmails.IsValid(context.Email))
        {
            throw new ArgumentException("Paystack identifies a customer by email address, and none was given.", nameof(context));
        }

        var customer = await _api.FindCustomerAsync(context.Email, ct);
        if (customer is null)
        {
            var name = string.IsNullOrWhiteSpace(context.Name)
                ? null
                : PaystackTexts.Truncate(context.Name.Trim(), MaxNameLength);
            customer = await _api.CreateCustomerAsync(context.Email, name, ct);
        }

        return PaystackIdentifiers.IsCustomerCode(customer.Code)
            ? new CredentialCustomerResult(customer.Code)
            : throw new InvalidOperationException("Paystack: the answer names no customer code.");
    }

    /// <summary>
    /// Lists the methods of a customer: the reusable cards that have not expired. The default is the method the host
    /// chose, or the first one when none was chosen or the chosen one is gone.
    /// </summary>
    /// <param name="customerRef">The Paystack customer code.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The methods; empty when the customer has none.</returns>
    /// <exception cref="ArgumentException">The customer reference is not a customer code.</exception>
    /// <exception cref="InvalidOperationException">Paystack does not know the customer, or the answer is for another.</exception>
    public async Task<IReadOnlyList<SavedMethod>> ListAsync(string customerRef, CancellationToken ct)
    {
        var customer = await FetchCustomerAsync(customerRef, ct);
        var usable = ChargeableOf(customer);
        if (usable.Count == 0)
        {
            return [];
        }

        var chosen = await _store.GetAsync(DefaultKeyPrefix + customerRef, ct);
        var defaultCode = usable.Any(a => a.Code == chosen) ? chosen : usable[0].Code;
        return usable.Select(a => ToMethod(a, a.Code == defaultCode)).ToList();
    }

    /// <summary>
    /// Makes a method the default of its customer.
    /// </summary>
    /// <param name="customerRef">The Paystack customer code.</param>
    /// <param name="methodRef">The authorization code.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the default is recorded.</returns>
    /// <exception cref="ArgumentException">A reference is not of the shape Paystack uses.</exception>
    /// <exception cref="InvalidOperationException">
    /// The method is not the customer's or cannot be charged, so it is never made the default.
    /// </exception>
    public async Task SetDefaultAsync(string customerRef, string methodRef, CancellationToken ct)
    {
        RequireAuthorizationCode(methodRef);
        var customer = await FetchCustomerAsync(customerRef, ct);
        if (!ChargeableOf(customer).Any(a => a.Code == methodRef))
        {
            throw new InvalidOperationException(
                "Paystack: the method is not the customer's or cannot be charged, so it is not made the default.");
        }

        await _store.SetAsync(DefaultKeyPrefix + customerRef, methodRef, ct);
    }

    /// <summary>
    /// Deactivates a method. A method that is not among the customer's authorizations is already gone, or belongs to
    /// someone else, so nothing is sent for it. The record of the default is dropped when it pointed at the method.
    /// </summary>
    /// <param name="customerRef">The Paystack customer code.</param>
    /// <param name="methodRef">The authorization code.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the method is deactivated.</returns>
    /// <exception cref="ArgumentException">A reference is not of the shape Paystack uses.</exception>
    /// <exception cref="InvalidOperationException">Paystack does not know the customer, or the answer is for another.</exception>
    public async Task RemoveAsync(string customerRef, string methodRef, CancellationToken ct)
    {
        RequireAuthorizationCode(methodRef);
        var customer = await FetchCustomerAsync(customerRef, ct);
        if (customer.Authorizations.Any(a => string.Equals(a.Code, methodRef, StringComparison.Ordinal)))
        {
            await _api.DeactivateAuthorizationAsync(methodRef, ct);
        }

        var defaultKey = DefaultKeyPrefix + customerRef;
        if (string.Equals(await _store.GetAsync(defaultKey, ct), methodRef, StringComparison.Ordinal))
        {
            await _store.RemoveAsync(defaultKey, ct);
        }
    }

    /// <summary>
    /// Charges a stored method. The reference of the Paystack transaction is made from the idempotency key, so the
    /// transaction is read first: one that exists is the answer of an earlier call of the same attempt, and nothing is
    /// sent twice. A method that is not the customer's, cannot be charged or is refused by Paystack is declined.
    /// </summary>
    /// <param name="instruction">The charge to make.</param>
    /// <param name="currency">The currency of the charge, already checked to be one the plugin charges in.</param>
    /// <param name="split">How the payment is shared.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>How the charge ended.</returns>
    /// <exception cref="ArgumentException">A reference or the idempotency key is not of the shape Paystack uses.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The amount is not above zero.</exception>
    /// <exception cref="InvalidOperationException">Paystack does not know the customer, or an answer is for another.</exception>
    public async Task<StoredChargeResult> ChargeAsync(
        StoredChargeInstruction instruction, PaystackCurrency currency, PaystackSplit split, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(instruction.AmountMinor);
        RequireAuthorizationCode(instruction.MethodRef);
        var reference = PaystackReferences.ForStoredCharge(instruction.IdempotencyKey);

        var earlier = await FindTransactionAsync(reference, ct);
        if (earlier is not null)
        {
            return ResultOf(earlier, reference);
        }

        var customer = await FetchCustomerAsync(instruction.CustomerRef, ct);
        var authorization = ChargeableOf(customer).FirstOrDefault(a => a.Code == instruction.MethodRef);
        if (authorization is null || !PaystackPayerEmails.IsValid(customer.Email))
        {
            return Declined;
        }

        var transaction = await _api.ChargeAuthorizationAsync(
            customer.Email, instruction.AmountMinor, instruction.MethodRef, reference, currency, split, ct);
        if (transaction is null)
        {
            _logger.LogWarning("Paystack refused the charge of a stored method");
            return Declined;
        }

        return ResultOf(transaction, reference);
    }

    /// <summary>
    /// Answers whether an idempotency key ever charged, and how that charge stands now.
    /// </summary>
    /// <param name="customerRef">The customer reference the charge was made for.</param>
    /// <param name="idempotencyKey">The key the charge was made with.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The lookup; not found only when Paystack does not know the reference.</returns>
    /// <exception cref="ArgumentException">The customer reference or the key is not of the shape Paystack uses.</exception>
    public async Task<StoredChargeLookup> FindChargeAsync(string customerRef, string idempotencyKey, CancellationToken ct)
    {
        if (!PaystackIdentifiers.IsCustomerCode(customerRef))
        {
            throw new ArgumentException("The customer reference is not a Paystack customer code.", nameof(customerRef));
        }

        var reference = PaystackReferences.ForStoredCharge(idempotencyKey);
        var transaction = await FindTransactionAsync(reference, ct);
        if (transaction is null)
        {
            return new StoredChargeLookup(false, null, null, null, null, null);
        }

        var result = ResultOf(transaction, reference);
        return new StoredChargeLookup(
            true, result.Outcome, result.TransactionId, result.AmountMinor, result.Currency, null);
    }

    /// <summary>
    /// Gets the answer for a charge Paystack refused.
    /// </summary>
    private static StoredChargeResult Declined { get; } = new(StoredChargeOutcome.Declined, null, null, null, null);

    /// <summary>
    /// Reads a transaction by reference, and checks it is the one asked for.
    /// </summary>
    /// <param name="reference">The transaction reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The transaction, or <see langword="null"/> when Paystack does not know the reference.</returns>
    /// <exception cref="InvalidOperationException">The answer is for another transaction.</exception>
    private async Task<PaystackTransaction?> FindTransactionAsync(string reference, CancellationToken ct)
    {
        var transaction = await _api.FindTransactionAsync(reference, ct);
        if (transaction is null)
        {
            return null;
        }

        return transaction.IsFor(reference)
            ? transaction
            : throw new InvalidOperationException("Paystack: the answer is not for the transaction that was asked for.");
    }

    /// <summary>
    /// Turns a transaction into the outcome of a charge. Only <c>success</c> with a known amount and currency is
    /// money taken; a failed or reversed charge is declined; anything else, including a success whose answer cannot be
    /// trusted, stays pending so the host asks again and never credits an unknown amount.
    /// </summary>
    /// <param name="transaction">The transaction as Paystack reports it.</param>
    /// <param name="reference">The reference that was asked for.</param>
    /// <returns>The result.</returns>
    private StoredChargeResult ResultOf(PaystackTransaction transaction, string reference)
    {
        switch (transaction.Status)
        {
            case PaystackTransactionStatus.Success:
                var amount = PaystackAmounts.ToMinor(transaction.Amount);
                var currency = PaystackCurrencies.FromAlpha(transaction.Currency);
                if (amount is null || currency is null || !string.Equals(currency.Alpha, transaction.Currency, StringComparison.Ordinal))
                {
                    _logger.LogWarning(
                        "Paystack reports charge {Reference} as successful, but the answer carries no usable amount "
                        + "or currency, so it is kept pending",
                        reference);
                    return new StoredChargeResult(StoredChargeOutcome.Pending, null, null, null, null);
                }

                return new StoredChargeResult(
                    StoredChargeOutcome.Succeeded, reference, amount, currency.Numeric, null);
            case PaystackTransactionStatus.Failed:
            case PaystackTransactionStatus.Reversed:
                return Declined;
            default:
                return new StoredChargeResult(StoredChargeOutcome.Pending, null, null, null, null);
        }
    }

    /// <summary>
    /// Reads a customer and checks it is the one asked for.
    /// </summary>
    /// <param name="customerRef">The customer code.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The customer.</returns>
    /// <exception cref="ArgumentException">The reference is not a customer code.</exception>
    /// <exception cref="InvalidOperationException">The answer is for another customer.</exception>
    private async Task<PaystackCustomer> FetchCustomerAsync(string customerRef, CancellationToken ct)
    {
        if (!PaystackIdentifiers.IsCustomerCode(customerRef))
        {
            throw new ArgumentException("The customer reference is not a Paystack customer code.", nameof(customerRef));
        }

        var customer = await _api.FindCustomerAsync(customerRef, ct)
            ?? throw new InvalidOperationException("Paystack does not know the customer.");
        return customer.IsFor(customerRef)
            ? customer
            : throw new InvalidOperationException("Paystack: the answer is not for the customer that was asked for.");
    }

    /// <summary>
    /// Keeps the authorizations of a customer that can be charged now.
    /// </summary>
    /// <param name="customer">The customer.</param>
    /// <returns>The chargeable authorizations, in the order Paystack gives them.</returns>
    private List<PaystackAuthorization> ChargeableOf(PaystackCustomer customer)
    {
        var now = _time.GetUtcNow();
        return customer.Authorizations.Where(a => a.IsChargeable(now)).ToList();
    }

    /// <summary>
    /// Builds the stored method of an authorization.
    /// </summary>
    /// <param name="authorization">A chargeable authorization.</param>
    /// <param name="isDefault">Whether this is the customer's default method.</param>
    /// <returns>The method.</returns>
    private static SavedMethod ToMethod(PaystackAuthorization authorization, bool isDefault)
    {
        return new SavedMethod(
            authorization.Code!,
            authorization.Brand,
            authorization.Last4,
            authorization.ExpiryMonth,
            authorization.ExpiryYear,
            isDefault)
        {
            Kind = SavedMethodKind.Card,
        };
    }

    /// <summary>
    /// Refuses a method reference that is not an authorization code.
    /// </summary>
    /// <param name="methodRef">The method reference.</param>
    /// <exception cref="ArgumentException">The reference is not an authorization code.</exception>
    private static void RequireAuthorizationCode(string methodRef)
    {
        if (!PaystackIdentifiers.IsAuthorizationCode(methodRef))
        {
            throw new ArgumentException("The method reference is not a Paystack authorization code.", nameof(methodRef));
        }
    }
}
