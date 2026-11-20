using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Paystack.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Application;

/// <summary>
/// Starting a payment: the request sent to Paystack and the session handed back to the host.
/// </summary>
public sealed class PaystackCreatePaymentTests
{
    /// <summary>
    /// The payment of 10,500.00 the tests start, with the amount in kobo.
    /// </summary>
    private static readonly PaymentInstruction Instruction = new(
        "INV-1001", 1050000, "https://panel.example/invoices/1001", "Hosting plan, one month", "en");

    /// <summary>
    /// A payment is started with the amount in minor units unchanged, the configured currency and customer email, the
    /// return address and the order number as the reference, and the host gets that reference and the checkout address
    /// Paystack named. The body holds exactly those members.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ValidInstruction_SendsTheAmountUnchangedAndReturnsTheSession()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Post, PaystackSamples.InitializePath, HttpStatusCode.OK, PaystackSamples.Created());

        var session = await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        Assert.Equal("INV-1001", session.GatewayOrderId);
        Assert.Equal(PaystackSamples.CheckoutUrl, session.RedirectUrl);
        var sent = Assert.Single(harness.Handler.Requests);
        Assert.Equal("api.paystack.co", sent.Host);
        Assert.Equal("Bearer " + GatewayHarness.ApiKey, sent.Headers["Authorization"]);
        using var body = JsonDocument.Parse(sent.Body);
        var root = body.RootElement;
        Assert.Equal(JsonValueKind.Number, root.GetProperty("amount").ValueKind);
        Assert.Equal(1050000L, root.GetProperty("amount").GetInt64());
        Assert.Equal("NGN", root.GetProperty("currency").GetString());
        Assert.Equal(GatewayHarness.PayerEmail, root.GetProperty("email").GetString());
        Assert.Equal("https://panel.example/invoices/1001", root.GetProperty("callback_url").GetString());
        Assert.Equal("INV-1001", root.GetProperty("reference").GetString());
        Assert.Equal(
            new[] { "amount", "callback_url", "currency", "email", "metadata", "reference" },
            root.EnumerateObject().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray());
        Assert.Empty(harness.Logger.Entries);
    }

    /// <summary>
    /// The order number and the description go to Paystack as custom fields of the metadata, so the payment can be
    /// matched with its invoice in the dashboard.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_ValidInstruction_SendsTheOrderNumberAndDescriptionAsCustomFields()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Post, PaystackSamples.InitializePath, HttpStatusCode.OK, PaystackSamples.Created());

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);

        using var body = JsonDocument.Parse(harness.Handler.Requests.Single().Body);
        var fields = body.RootElement.GetProperty("metadata").GetProperty("custom_fields").EnumerateArray().ToArray();
        Assert.Equal(2, fields.Length);
        Assert.Equal("Order number", fields[0].GetProperty("display_name").GetString());
        Assert.Equal("order_number", fields[0].GetProperty("variable_name").GetString());
        Assert.Equal("INV-1001", fields[0].GetProperty("value").GetString());
        Assert.Equal("Description", fields[1].GetProperty("display_name").GetString());
        Assert.Equal("description", fields[1].GetProperty("variable_name").GetString());
        Assert.Equal("Hosting plan, one month", fields[1].GetProperty("value").GetString());
    }

    /// <summary>
    /// A host that sends no description, or a blank one, leaves the description field out; a real one is sent.
    /// </summary>
    /// <param name="description">The description the host sent.</param>
    /// <param name="expectedFields">How many custom fields the request carries.</param>
    /// <param name="expectedLength">The length of the description value, or zero when it is left out.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null, 1, 0)]
    [InlineData("  ", 1, 0)]
    [InlineData("short", 2, 5)]
    public async Task CreatePaymentAsync_DescriptionVaries_ShapesTheCustomFields(
        string? description, int expectedFields, int expectedLength)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Post, PaystackSamples.InitializePath, HttpStatusCode.OK, PaystackSamples.Created());

        await harness.Gateway.CreatePaymentAsync(Instruction with { Description = description }, CancellationToken.None);

        using var body = JsonDocument.Parse(harness.Handler.Requests.Single().Body);
        var fields = body.RootElement.GetProperty("metadata").GetProperty("custom_fields").EnumerateArray().ToArray();
        Assert.Equal(expectedFields, fields.Length);
        if (expectedLength > 0)
        {
            Assert.Equal(expectedLength, fields[1].GetProperty("value").GetString()!.Length);
        }
    }

    /// <summary>
    /// A description longer than the cap is cut to it, never sent whole.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_VeryLongDescription_IsCutToTheCap()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Post, PaystackSamples.InitializePath, HttpStatusCode.OK, PaystackSamples.Created());

        await harness.Gateway.CreatePaymentAsync(
            Instruction with { Description = new string('d', 1000) }, CancellationToken.None);

        using var body = JsonDocument.Parse(harness.Handler.Requests.Single().Body);
        var fields = body.RootElement.GetProperty("metadata").GetProperty("custom_fields").EnumerateArray().ToArray();
        Assert.Equal(255, fields[1].GetProperty("value").GetString()!.Length);
    }

    /// <summary>
    /// An amount that is not above zero is refused before Paystack is called.
    /// </summary>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    public async Task CreatePaymentAsync_AmountNotPositive_ThrowsBeforeAnyCall(long amountMinor)
    {
        var harness = new GatewayHarness();

        var instruction = Instruction with { AmountMinor = amountMinor };

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => harness.Gateway.CreatePaymentAsync(instruction, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// An order number that Paystack would not accept as a reference is refused before Paystack is called.
    /// </summary>
    /// <param name="orderNumber">The order number.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("")]
    [InlineData("INV 1001")]
    [InlineData("INV/1001")]
    [InlineData("INV_1001")]
    public async Task CreatePaymentAsync_OrderNumberNotUsableAsAReference_ThrowsBeforeAnyCall(string orderNumber)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction with { OrderNumber = orderNumber }, default));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A second call for an order Paystack already holds is refused by Paystack as a duplicate reference, so it raises
    /// instead of opening a second transaction, and the same reference is sent both times.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_RepeatForTheSameOrder_IsRefusedAsADuplicateReference()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Post, PaystackSamples.InitializePath, HttpStatusCode.OK, PaystackSamples.Created());
        harness.Handler.Reply(
            HttpMethod.Post,
            PaystackSamples.InitializePath,
            HttpStatusCode.BadRequest,
            PaystackSamples.Error("duplicate_reference"));

        await harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None);
        var ex = await Assert.ThrowsAsync<PaystackApiException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Equal(PaystackFailureKind.Refused, ex.Kind);
        Assert.Equal("Paystack initialize transaction failed: HTTP 400 duplicate_reference.", ex.Message);
        Assert.Equal(2, harness.Handler.Requests.Count);
        Assert.All(
            harness.Handler.Requests,
            r => Assert.Contains("\"reference\":\"INV-1001\"", r.Body, StringComparison.Ordinal));
    }

    /// <summary>
    /// The address of the payer the host passes is the customer Paystack records, ahead of the setting, and it is
    /// never written to the log.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_InstructionCarriesPayerEmail_UsesItInsteadOfTheSetting()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Post, PaystackSamples.InitializePath, HttpStatusCode.OK, PaystackSamples.Created());

        await harness.Gateway.CreatePaymentAsync(
            Instruction with { PayerEmail = "payer@example.org" }, CancellationToken.None);

        var sent = Assert.Single(harness.Handler.Requests);
        using var body = JsonDocument.Parse(sent.Body);
        Assert.Equal("payer@example.org", body.RootElement.GetProperty("email").GetString());
        Assert.All(
            harness.Logger.Entries,
            e => Assert.DoesNotContain("payer@example.org", e.Message, StringComparison.Ordinal));
    }

    /// <summary>
    /// A payer the host knows no address for, or whose address is not a plain one, is recorded under the configured
    /// customer email.
    /// </summary>
    /// <param name="payerEmail">The address on the instruction, or <see langword="null"/> for none.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Payer <payer@example.org>")]
    public async Task CreatePaymentAsync_NoUsablePayerEmailOnInstruction_FallsBackToTheSetting(string? payerEmail)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Post, PaystackSamples.InitializePath, HttpStatusCode.OK, PaystackSamples.Created());

        await harness.Gateway.CreatePaymentAsync(Instruction with { PayerEmail = payerEmail }, CancellationToken.None);

        var sent = Assert.Single(harness.Handler.Requests);
        using var body = JsonDocument.Parse(sent.Body);
        Assert.Equal(GatewayHarness.PayerEmail, body.RootElement.GetProperty("email").GetString());
    }

    /// <summary>
    /// A payment with no payer address on the instruction and a customer email setting that is missing or is not a
    /// plain address is refused before Paystack is called.
    /// </summary>
    /// <param name="email">The setting value, or <see langword="null"/> for none.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("billing")]
    [InlineData("Billing <billing@example.com>")]
    public async Task CreatePaymentAsync_NoPayerEmailAnywhere_ThrowsBeforeAnyCall(string? email)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [PaystackConfigKeys.PayerEmail] = email });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Contains(PaystackConfigKeys.PayerEmail, ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A checkout address that is missing, is plain http, or is not on a Paystack host is never handed to the payer.
    /// </summary>
    /// <param name="checkoutUrl">The address in the answer, or <see langword="null"/> for none.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("http://checkout.paystack.com/0peioxfhpn")]
    [InlineData("https://checkout.paystack.com.evil.example/0peioxfhpn")]
    [InlineData("https://evil.example/pay")]
    public async Task CreatePaymentAsync_CheckoutAddressNotPaystack_Throws(string? checkoutUrl)
    {
        var harness = new GatewayHarness();
        var answer = PaystackSamples.Created(checkoutUrl: checkoutUrl);
        harness.Handler.Reply(HttpMethod.Post, PaystackSamples.InitializePath, HttpStatusCode.OK, answer);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));
    }

    /// <summary>
    /// An answer that names no transaction, or another one than the one asked for, is refused, because the payment
    /// could never be read back.
    /// </summary>
    /// <param name="reference">The reference in the answer, or <see langword="null"/> for none.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("INV-2002")]
    [InlineData("inv-1001")]
    public async Task CreatePaymentAsync_AnswerWithoutTheRequestedReference_Throws(string? reference)
    {
        var harness = new GatewayHarness();
        var answer = PaystackSamples.Created(reference: reference);
        harness.Handler.Reply(HttpMethod.Post, PaystackSamples.InitializePath, HttpStatusCode.OK, answer);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));
    }

    /// <summary>
    /// A refusal by Paystack is raised with its status and code, and without the key or Paystack's message.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_PaystackRefuses_ThrowsWithoutSecrets()
    {
        var harness = new GatewayHarness();
        var answer = PaystackSamples.Error("invalid_params");
        harness.Handler.Reply(HttpMethod.Post, PaystackSamples.InitializePath, HttpStatusCode.BadRequest, answer);

        var ex = await Assert.ThrowsAsync<PaystackApiException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));

        Assert.Equal(PaystackFailureKind.Refused, ex.Kind);
        Assert.Equal("Paystack initialize transaction failed: HTTP 400 invalid_params.", ex.Message);
        Assert.DoesNotContain(GatewayHarness.ApiKey, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET-MESSAGE", ex.ToString(), StringComparison.Ordinal);
        Assert.All(
            harness.Logger.Entries, e => Assert.DoesNotContain("SECRET-MESSAGE", e.Message, StringComparison.Ordinal));
    }

    /// <summary>
    /// A null instruction is refused.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task CreatePaymentAsync_NullInstruction_Throws()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentNullException>(
            () => harness.Gateway.CreatePaymentAsync(null!, CancellationToken.None));
    }
}
