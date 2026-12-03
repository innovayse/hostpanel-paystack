using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.StoredCredentials;
using Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Paystack.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Application;

/// <summary>
/// Cards kept at Paystack: the customer, the saved method a payment reports, listing, the default, removing, and charging
/// a saved card without the payer.
/// </summary>
public sealed class PaystackStoredCredentialTests
{
    /// <summary>
    /// The charge the tests make: 10,500.00 in naira on the sample customer and card.
    /// </summary>
    private static readonly StoredChargeInstruction Charge = new(
        PaystackStoredSamples.CustomerCode,
        PaystackStoredSamples.AuthorizationCode,
        1050000,
        "566",
        "INV-1001",
        PaystackStoredSamples.IdempotencyKey,
        null);

    /// <summary>
    /// Sets up the fake so reading the sample customer answers the given cards.
    /// </summary>
    /// <param name="harness">The harness.</param>
    /// <param name="authorizations">The authorization objects the customer holds.</param>
    private static void CustomerHolds(GatewayHarness harness, params string[] authorizations)
    {
        harness.Handler.Reply(
            HttpMethod.Get,
            PaystackStoredSamples.CustomerPath,
            HttpStatusCode.OK,
            PaystackStoredSamples.Customer(PaystackStoredSamples.CustomerCode, authorizations));
    }

    /// <summary>
    /// Sets up the fake so the lookup of the sample charge reference finds nothing.
    /// </summary>
    /// <param name="harness">The harness.</param>
    private static void NoChargeYet(GatewayHarness harness)
    {
        harness.Handler.Reply(
            HttpMethod.Get,
            PaystackStoredSamples.ChargeVerifyPath,
            HttpStatusCode.NotFound,
            PaystackSamples.Error("transaction_not_found"));
    }

    /// <summary>
    /// A customer Paystack already knows by email is found, and nothing is created.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task EnsureCustomerAsync_KnownEmail_ReturnsTheCodeWithoutCreating()
    {
        var harness = new GatewayHarness();
        var body = PaystackStoredSamples.Customer();
        harness.Handler.Reply(HttpMethod.Get, "/customer/billing%40example.com", HttpStatusCode.OK, body);
        harness.Handler.Reply(HttpMethod.Get, "/customer/billing@example.com", HttpStatusCode.OK, body);

        var result = await harness.Gateway.EnsureCustomerAsync(
            new CredentialCustomerContext("client-1", PaystackStoredSamples.CustomerEmail, "Ada"), CancellationToken.None);

        Assert.Equal(PaystackStoredSamples.CustomerCode, result.CustomerRef);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, "/customer"));
    }

    /// <summary>
    /// A customer Paystack does not know is created with the email and the name, once.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task EnsureCustomerAsync_UnknownEmail_CreatesTheCustomer()
    {
        var harness = new GatewayHarness();
        var missing = PaystackSamples.Error("customer_not_found");
        harness.Handler.Reply(HttpMethod.Get, "/customer/billing%40example.com", HttpStatusCode.NotFound, missing);
        harness.Handler.Reply(HttpMethod.Get, "/customer/billing@example.com", HttpStatusCode.NotFound, missing);
        harness.Handler.Reply(HttpMethod.Post, "/customer", HttpStatusCode.OK, PaystackStoredSamples.Customer());

        var result = await harness.Gateway.EnsureCustomerAsync(
            new CredentialCustomerContext("client-1", PaystackStoredSamples.CustomerEmail, "Ada"), CancellationToken.None);

        Assert.Equal(PaystackStoredSamples.CustomerCode, result.CustomerRef);
        var created = Assert.Single(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
        using var body = JsonDocument.Parse(created.Body);
        Assert.Equal(PaystackStoredSamples.CustomerEmail, body.RootElement.GetProperty("email").GetString());
        Assert.Equal("Ada", body.RootElement.GetProperty("first_name").GetString());
    }

    /// <summary>
    /// A client with no usable email address cannot be a Paystack customer, and nothing is sent.
    /// </summary>
    /// <param name="email">The email on the context.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("not an email")]
    public async Task EnsureCustomerAsync_NoUsableEmail_ThrowsBeforeAnyCall(string? email)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.EnsureCustomerAsync(
                new CredentialCustomerContext("client-1", email, null), CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A payment the payer asked to keep the card of reports the card as the saved method, with the details a statement
    /// shows and no secret.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_PaidAndKeptForTheCustomer_ReportsTheSavedMethod()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            PaystackSamples.VerifyPath,
            HttpStatusCode.OK,
            PaystackStoredSamples.Transaction(
                "success",
                PaystackSamples.Reference,
                saveFor: PaystackStoredSamples.CustomerCode,
                authorization: PaystackStoredSamples.Authorization()));

        var status = await harness.Gateway.GetStatusAsync(PaystackSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        var method = Assert.IsType<SavedMethod>(status.SavedMethod);
        Assert.Equal(PaystackStoredSamples.AuthorizationCode, method.MethodRef);
        Assert.Equal("visa", method.Brand);
        Assert.Equal("4081", method.Last4);
        Assert.Equal(12, method.ExpiryMonth);
        Assert.Equal(2099, method.ExpiryYear);
        Assert.Equal(SavedMethodKind.Card, method.Kind);
    }

    /// <summary>
    /// A card is not reported when the payer did not ask, when Paystack recorded the payment for another customer, or when
    /// the authorization cannot be charged again; the payment is still paid.
    /// </summary>
    /// <param name="saveFor">The customer code in the metadata, or <see langword="null"/> for none.</param>
    /// <param name="customerCode">The customer Paystack recorded.</param>
    /// <param name="reusable">Whether Paystack allows a repeat charge.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null, PaystackStoredSamples.CustomerCode, true)]
    [InlineData(PaystackStoredSamples.CustomerCode, "CUS_someoneelse", true)]
    [InlineData(PaystackStoredSamples.CustomerCode, PaystackStoredSamples.CustomerCode, false)]
    public async Task GetStatusAsync_PaidButNotToBeKept_ReportsNoSavedMethod(
        string? saveFor, string customerCode, bool reusable)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            PaystackSamples.VerifyPath,
            HttpStatusCode.OK,
            PaystackStoredSamples.Transaction(
                "success",
                PaystackSamples.Reference,
                saveFor,
                customerCode,
                PaystackStoredSamples.Authorization(reusable: reusable)));

        var status = await harness.Gateway.GetStatusAsync(PaystackSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Null(status.SavedMethod);
    }

    /// <summary>
    /// Paystack keeps a card only within a payment, so a standalone save is refused and a session is never saved.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task BeginSaveMethodAsync_Always_IsNotSupported()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<NotSupportedException>(
            () => harness.Gateway.BeginSaveMethodAsync(
                new SaveMethodContext(PaystackStoredSamples.CustomerCode, "https://panel.example/return"),
                CancellationToken.None));
        var result = await harness.Gateway.CompleteSaveMethodAsync("any", CancellationToken.None);

        Assert.False(result.Saved);
        Assert.Null(result.Method);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// Listing shows only reusable cards that have not expired, the first as the default.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ListMethodsAsync_MixedAuthorizations_ListsOnlyChargeableCards()
    {
        var harness = new GatewayHarness();
        CustomerHolds(
            harness,
            PaystackStoredSamples.Authorization("AUTH_good1"),
            PaystackStoredSamples.Authorization("AUTH_notreusable", reusable: false),
            PaystackStoredSamples.Authorization("AUTH_expired", expMonth: "01", expYear: "2020"),
            PaystackStoredSamples.Authorization("AUTH_bank", channel: "bank"),
            PaystackStoredSamples.Authorization("AUTH_good2"));

        var methods = await harness.Gateway.ListMethodsAsync(PaystackStoredSamples.CustomerCode, CancellationToken.None);

        Assert.Equal(new[] { "AUTH_good1", "AUTH_good2" }, methods.Select(m => m.MethodRef).ToArray());
        Assert.True(methods[0].IsDefault);
        Assert.False(methods[1].IsDefault);
    }

    /// <summary>
    /// A reference that is not a customer code is refused before any call, and an answer for another customer is never
    /// listed.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ListMethodsAsync_BadReferenceOrAnotherCustomer_Throws()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            PaystackStoredSamples.CustomerPath,
            HttpStatusCode.OK,
            PaystackStoredSamples.Customer("CUS_other", PaystackStoredSamples.Authorization()));

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.ListMethodsAsync("../customer", CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.ListMethodsAsync(PaystackStoredSamples.CustomerCode, CancellationToken.None));
    }

    /// <summary>
    /// The default the host chooses is remembered and listed, and one that is not the customer's card is refused.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task SetDefaultMethodAsync_OwnCard_IsListedAsTheDefault()
    {
        var harness = new GatewayHarness();
        CustomerHolds(
            harness,
            PaystackStoredSamples.Authorization("AUTH_good1"),
            PaystackStoredSamples.Authorization("AUTH_good2"));

        await harness.Gateway.SetDefaultMethodAsync(
            PaystackStoredSamples.CustomerCode, "AUTH_good2", CancellationToken.None);
        var methods = await harness.Gateway.ListMethodsAsync(PaystackStoredSamples.CustomerCode, CancellationToken.None);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.SetDefaultMethodAsync(
                PaystackStoredSamples.CustomerCode, "AUTH_stranger", CancellationToken.None));

        Assert.Equal("AUTH_good2", Assert.Single(methods, m => m.IsDefault).MethodRef);
    }

    /// <summary>
    /// Removing the customer's card deactivates it at Paystack and drops it as the default.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RemoveMethodAsync_OwnCard_DeactivatesItAndForgetsTheDefault()
    {
        var harness = new GatewayHarness();
        CustomerHolds(harness, PaystackStoredSamples.Authorization("AUTH_good1"));
        harness.Handler.Reply(
            HttpMethod.Post,
            PaystackStoredSamples.DeactivatePath,
            HttpStatusCode.OK,
            "{\"status\":true,\"message\":\"ok\"}");
        await harness.Gateway.SetDefaultMethodAsync(
            PaystackStoredSamples.CustomerCode, "AUTH_good1", CancellationToken.None);

        await harness.Gateway.RemoveMethodAsync(
            PaystackStoredSamples.CustomerCode, "AUTH_good1", CancellationToken.None);

        var sent = Assert.Single(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
        using var body = JsonDocument.Parse(sent.Body);
        Assert.Equal("AUTH_good1", body.RootElement.GetProperty("authorization_code").GetString());
        Assert.Null(
            await harness.Store.GetAsync("default:" + PaystackStoredSamples.CustomerCode, CancellationToken.None));
    }

    /// <summary>
    /// A card that is not among the customer's authorizations is not deactivated, so one client can never remove
    /// another's card.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RemoveMethodAsync_CardOfSomeoneElse_SendsNothing()
    {
        var harness = new GatewayHarness();
        CustomerHolds(harness, PaystackStoredSamples.Authorization("AUTH_good1"));

        await harness.Gateway.RemoveMethodAsync(
            PaystackStoredSamples.CustomerCode, "AUTH_stranger", CancellationToken.None);

        Assert.DoesNotContain(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
    }

    /// <summary>
    /// A charge of the customer's card is sent with the authorization, the customer's email, the amount in minor units
    /// and a reference made from the idempotency key, and a success is reported with the amount and numeric currency.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ChargeAsync_OwnCard_ChargesAndReportsTheMoneyTaken()
    {
        var harness = new GatewayHarness();
        NoChargeYet(harness);
        CustomerHolds(harness, PaystackStoredSamples.Authorization());
        harness.Handler.Reply(
            HttpMethod.Post,
            PaystackStoredSamples.ChargePath,
            HttpStatusCode.OK,
            PaystackStoredSamples.Transaction("success", PaystackStoredSamples.ChargeReference));

        var result = await harness.Gateway.ChargeAsync(Charge, CancellationToken.None);

        Assert.Equal(StoredChargeOutcome.Succeeded, result.Outcome);
        Assert.Equal(PaystackStoredSamples.ChargeReference, result.TransactionId);
        Assert.Equal(1050000L, result.AmountMinor);
        Assert.Equal("566", result.Currency);
        var sent = Assert.Single(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
        using var body = JsonDocument.Parse(sent.Body);
        var root = body.RootElement;
        Assert.Equal(PaystackStoredSamples.AuthorizationCode, root.GetProperty("authorization_code").GetString());
        Assert.Equal(PaystackStoredSamples.CustomerEmail, root.GetProperty("email").GetString());
        Assert.Equal(1050000L, root.GetProperty("amount").GetInt64());
        Assert.Equal("NGN", root.GetProperty("currency").GetString());
        Assert.Equal(PaystackStoredSamples.ChargeReference, root.GetProperty("reference").GetString());
        Assert.False(root.TryGetProperty("split_code", out _));
        Assert.Empty(harness.Logger.Entries);
    }

    /// <summary>
    /// A retry of the same attempt finds the transaction the first call made and answers it without charging again.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ChargeAsync_RetryOfTheSameAttempt_AnswersTheEarlierChargeAndSendsNothing()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get,
            PaystackStoredSamples.ChargeVerifyPath,
            HttpStatusCode.OK,
            PaystackStoredSamples.Transaction("success", PaystackStoredSamples.ChargeReference));

        var result = await harness.Gateway.ChargeAsync(Charge, CancellationToken.None);

        Assert.Equal(StoredChargeOutcome.Succeeded, result.Outcome);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
    }

    /// <summary>
    /// A card the customer does not hold, or cannot be charged again, is declined and nothing is charged.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ChargeAsync_CardNotChargeable_IsDeclinedAndSendsNothing()
    {
        var harness = new GatewayHarness();
        NoChargeYet(harness);
        CustomerHolds(harness, PaystackStoredSamples.Authorization(reusable: false));

        var result = await harness.Gateway.ChargeAsync(Charge, CancellationToken.None);

        Assert.Equal(StoredChargeOutcome.Declined, result.Outcome);
        Assert.DoesNotContain(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
    }

    /// <summary>
    /// A failed or reversed charge is declined and any other state stays pending for the host to resolve.
    /// </summary>
    /// <param name="status">The status word of the transaction Paystack answers.</param>
    /// <param name="expected">The outcome.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("failed", StoredChargeOutcome.Declined)]
    [InlineData("reversed", StoredChargeOutcome.Declined)]
    [InlineData("pending", StoredChargeOutcome.Pending)]
    [InlineData("ongoing", StoredChargeOutcome.Pending)]
    [InlineData("something-new", StoredChargeOutcome.Pending)]
    public async Task ChargeAsync_StatusOfTheAnswer_DecidesTheOutcome(string status, StoredChargeOutcome expected)
    {
        var harness = new GatewayHarness();
        NoChargeYet(harness);
        CustomerHolds(harness, PaystackStoredSamples.Authorization());
        harness.Handler.Reply(
            HttpMethod.Post,
            PaystackStoredSamples.ChargePath,
            HttpStatusCode.OK,
            PaystackStoredSamples.Transaction(status, PaystackStoredSamples.ChargeReference));

        var result = await harness.Gateway.ChargeAsync(Charge, CancellationToken.None);

        Assert.Equal(expected, result.Outcome);
        Assert.Null(result.TransactionId);
    }

    /// <summary>
    /// Paystack refusing the request itself with HTTP 400 is a decline, never an exception.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ChargeAsync_PaystackRefusesTheRequest_IsDeclined()
    {
        var harness = new GatewayHarness();
        NoChargeYet(harness);
        CustomerHolds(harness, PaystackStoredSamples.Authorization());
        harness.Handler.Reply(
            HttpMethod.Post,
            PaystackStoredSamples.ChargePath,
            HttpStatusCode.BadRequest,
            PaystackSamples.Error("invalid_params"));

        var result = await harness.Gateway.ChargeAsync(Charge, CancellationToken.None);

        Assert.Equal(StoredChargeOutcome.Declined, result.Outcome);
    }

    /// <summary>
    /// A server failure leaves the outcome unknown, so it is raised and the host asks again with the same key.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ChargeAsync_PaystackFails_RaisesBecauseTheOutcomeIsUnknown()
    {
        var harness = new GatewayHarness();
        NoChargeYet(harness);
        CustomerHolds(harness, PaystackStoredSamples.Authorization());
        harness.Handler.Reply(
            HttpMethod.Post, PaystackStoredSamples.ChargePath, HttpStatusCode.InternalServerError, "{}");

        await Assert.ThrowsAsync<PaystackApiException>(
            () => harness.Gateway.ChargeAsync(Charge, CancellationToken.None));
    }

    /// <summary>
    /// A charge in a currency the plugin does not charge in is refused before any call.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ChargeAsync_CurrencyNotCharged_ThrowsBeforeAnyCall()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.ChargeAsync(Charge with { Currency = "840" }, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A charge is shared the way the split settings say.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ChargeAsync_SubaccountSetting_IsSentWithTheCharge()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [PaystackConfigKeys.Subaccount] = "ACCT_abc123" });
        NoChargeYet(harness);
        CustomerHolds(harness, PaystackStoredSamples.Authorization());
        harness.Handler.Reply(
            HttpMethod.Post,
            PaystackStoredSamples.ChargePath,
            HttpStatusCode.OK,
            PaystackStoredSamples.Transaction("success", PaystackStoredSamples.ChargeReference));

        await harness.Gateway.ChargeAsync(Charge, CancellationToken.None);

        var sent = Assert.Single(harness.Handler.Requests, r => r.Method == HttpMethod.Post);
        using var body = JsonDocument.Parse(sent.Body);
        Assert.Equal("ACCT_abc123", body.RootElement.GetProperty("subaccount").GetString());
    }

    /// <summary>
    /// Looking up a key that never charged says so, and one that did answers its outcome with the money taken.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task FindChargeAsync_UnknownThenKnownKey_AnswersNotFoundThenTheOutcome()
    {
        var unknown = new GatewayHarness();
        NoChargeYet(unknown);
        var known = new GatewayHarness();
        known.Handler.Reply(
            HttpMethod.Get,
            PaystackStoredSamples.ChargeVerifyPath,
            HttpStatusCode.OK,
            PaystackStoredSamples.Transaction("success", PaystackStoredSamples.ChargeReference));

        var none = await unknown.Gateway.FindChargeAsync(
            PaystackStoredSamples.CustomerCode, PaystackStoredSamples.IdempotencyKey, CancellationToken.None);
        var found = await known.Gateway.FindChargeAsync(
            PaystackStoredSamples.CustomerCode, PaystackStoredSamples.IdempotencyKey, CancellationToken.None);

        Assert.False(none.Found);
        Assert.True(found.Found);
        Assert.Equal(StoredChargeOutcome.Succeeded, found.Outcome);
        Assert.Equal(1050000L, found.AmountMinor);
        Assert.Equal("566", found.Currency);
    }
}
