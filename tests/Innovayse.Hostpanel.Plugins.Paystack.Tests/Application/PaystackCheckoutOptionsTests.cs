using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Paystack.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Application;

/// <summary>
/// What the settings and the payer's choice add to a new transaction: the channels, the split, the customer to keep the
/// card for, and the currency of the invoice.
/// </summary>
public sealed class PaystackCheckoutOptionsTests
{
    /// <summary>
    /// The payment the tests start.
    /// </summary>
    private static readonly PaymentInstruction Instruction = new(
        "INV-1001",
        1050000,
        "https://panel.example/invoices/1001",
        null,
        null,
        PayerEmail: GatewayHarness.PayerEmail);

    /// <summary>
    /// Starts a payment on a harness that answers the initialize call, and returns the JSON body that was sent.
    /// </summary>
    /// <param name="harness">The harness.</param>
    /// <param name="instruction">The payment.</param>
    /// <returns>The request body.</returns>
    private static async Task<JsonDocument> SendAsync(GatewayHarness harness, PaymentInstruction instruction)
    {
        harness.Handler.Reply(
            HttpMethod.Post, PaystackSamples.InitializePath, HttpStatusCode.OK, PaystackSamples.Created());

        await harness.Gateway.CreatePaymentAsync(instruction, CancellationToken.None);

        return JsonDocument.Parse(Assert.Single(harness.Handler.Requests).Body);
    }

    /// <summary>
    /// Without the optional settings the body holds no channels, split code or subaccount.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_NoOptionalSettings_SendsNoChannelsOrSplit()
    {
        using var body = await SendAsync(new GatewayHarness(), Instruction);

        Assert.False(body.RootElement.TryGetProperty("channels", out _));
        Assert.False(body.RootElement.TryGetProperty("split_code", out _));
        Assert.False(body.RootElement.TryGetProperty("subaccount", out _));
    }

    /// <summary>
    /// The listed channels are sent as the words Paystack uses, and only those that work in the currency of the payment.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ChannelsSetting_SendsOnlyTheChannelsThatWorkInTheCurrency()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [PaystackConfigKeys.Channels] = "card, ussd, mobile_money, eft" });

        using var body = await SendAsync(harness, Instruction);

        var channels = body.RootElement.GetProperty("channels").EnumerateArray().Select(c => c.GetString()).ToArray();
        Assert.Equal(new[] { "card", "ussd" }, channels);
    }

    /// <summary>
    /// When no listed channel works in the currency the body holds no list, so Paystack offers what the account has.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_NoListedChannelWorksInTheCurrency_SendsNoChannels()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [PaystackConfigKeys.Channels] = "mobile_money" });

        using var body = await SendAsync(harness, Instruction);

        Assert.False(body.RootElement.TryGetProperty("channels", out _));
    }

    /// <summary>
    /// A channel Paystack does not offer is refused before any call.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_UnknownChannel_ThrowsBeforeAnyCall()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [PaystackConfigKeys.Channels] = "card,cheque" });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Contains(PaystackConfigKeys.Channels, ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A split code or a subaccount is sent as the member Paystack names it.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_SplitCodeOrSubaccount_IsSent()
    {
        var withSplit = new GatewayHarness(
            new Dictionary<string, string?> { [PaystackConfigKeys.SplitCode] = "SPL_abc123" });
        var withAccount = new GatewayHarness(
            new Dictionary<string, string?> { [PaystackConfigKeys.Subaccount] = "ACCT_abc123" });

        using var first = await SendAsync(withSplit, Instruction);
        using var second = await SendAsync(withAccount, Instruction);

        Assert.Equal("SPL_abc123", first.RootElement.GetProperty("split_code").GetString());
        Assert.False(first.RootElement.TryGetProperty("subaccount", out _));
        Assert.Equal("ACCT_abc123", second.RootElement.GetProperty("subaccount").GetString());
        Assert.False(second.RootElement.TryGetProperty("split_code", out _));
    }

    /// <summary>
    /// Both set, or one that is not a code of its kind, is refused before any call.
    /// </summary>
    /// <param name="split">The split code setting.</param>
    /// <param name="subaccount">The subaccount setting.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("SPL_abc123", "ACCT_abc123")]
    [InlineData("nonsense", null)]
    [InlineData(null, "SPL_abc123")]
    public async Task CreatePaymentAsync_BadSplitSettings_ThrowsBeforeAnyCall(string? split, string? subaccount)
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?>
            {
                [PaystackConfigKeys.SplitCode] = split,
                [PaystackConfigKeys.Subaccount] = subaccount,
            });

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A payment the host asks to save the card of is marked in the metadata with the customer it belongs to.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_SaveMethodForACustomer_MarksTheMetadata()
    {
        var instruction = Instruction with
        {
            SavePaymentMethod = true,
            CustomerRef = PaystackStoredSamples.CustomerCode,
        };

        using var body = await SendAsync(new GatewayHarness(), instruction);

        var metadata = body.RootElement.GetProperty("metadata");
        Assert.Equal(PaystackStoredSamples.CustomerCode, metadata.GetProperty("hostpanel_save_for").GetString());
        Assert.True(metadata.TryGetProperty("custom_fields", out _));
    }

    /// <summary>
    /// A card is not kept when the payer did not ask, or when the customer reference is not a Paystack customer code.
    /// </summary>
    /// <param name="save">Whether the host asks to save the method.</param>
    /// <param name="customerRef">The customer reference.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(false, PaystackStoredSamples.CustomerCode)]
    [InlineData(true, null)]
    [InlineData(true, "not-a-customer")]
    public async Task CreatePaymentAsync_NothingToSave_LeavesTheMetadataUnmarked(bool save, string? customerRef)
    {
        var instruction = Instruction with { SavePaymentMethod = save, CustomerRef = customerRef };

        using var body = await SendAsync(new GatewayHarness(), instruction);

        Assert.False(body.RootElement.GetProperty("metadata").TryGetProperty("hostpanel_save_for", out _));
    }

    /// <summary>
    /// With every currency accepted, an invoice in another supported currency is charged in that currency, and the
    /// plugin says it accepts it.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_AllCurrenciesAccepted_ChargesInTheCurrencyOfTheInvoice()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [PaystackConfigKeys.AllCurrencies] = "true" });

        using var body = await SendAsync(harness, Instruction with { Currency = "840" });

        Assert.Equal("USD", body.RootElement.GetProperty("currency").GetString());
        Assert.True(harness.Gateway.AcceptsCurrency("840"));
        Assert.True(harness.Gateway.AcceptsCurrency("566"));
        Assert.False(harness.Gateway.AcceptsCurrency("978"));
    }

    /// <summary>
    /// Without it, only the configured currency is accepted, and an instruction in another one is refused before any
    /// call.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_OnlyTheConfiguredCurrency_RefusesAnotherCurrency()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction with { Currency = "840" }, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
        Assert.True(harness.Gateway.AcceptsCurrency("566"));
        Assert.False(harness.Gateway.AcceptsCurrency("840"));
    }

    /// <summary>
    /// A paid status in another supported currency is trusted when every currency is accepted, and reports the numeric
    /// code of that currency.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task GetStatusAsync_PaidInAnotherAcceptedCurrency_ReportsThatCurrency()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [PaystackConfigKeys.AllCurrencies] = "true" });
        harness.Handler.Reply(
            HttpMethod.Get,
            PaystackSamples.VerifyPath,
            HttpStatusCode.OK,
            PaystackSamples.Transaction("success", "5000", "USD"));

        var status = await harness.Gateway.GetStatusAsync(PaystackSamples.Reference, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Equal("840", status.Currency);
    }
}
