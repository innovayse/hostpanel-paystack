using System.Net;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Paystack.Application;
using Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Paystack.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Application;

/// <summary>
/// How the settings of the plugin choose the mode, the key, the currency and what is required.
/// </summary>
public sealed class PaystackConfigurationTests
{
    /// <summary>
    /// The secret that every wrong key of the tests contains; no message may repeat it.
    /// </summary>
    private const string KeySecret = "secret-VALUE";

    /// <summary>
    /// A payment the tests try to start with a wrong key.
    /// </summary>
    private static readonly PaymentInstruction Instruction = new(
        "INV-1001", 1050000, "https://panel.example/invoices/1001", null, null, PayerEmail: GatewayHarness.PayerEmail);

    /// <summary>
    /// The test mode, written exactly or left empty, accepts a test key, and the live mode accepts a live key; the call
    /// goes out carrying exactly that key.
    /// </summary>
    /// <param name="mode">The mode setting, or <see langword="null"/> for none.</param>
    /// <param name="apiKey">The secret key.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("test", "sk_test_abc")]
    [InlineData(null, "sk_test_abc")]
    [InlineData("", "sk_test_abc")]
    [InlineData("live", "sk_live_abc")]
    public async Task Mode_KeyOfTheSameEnvironment_IsAcceptedAndSent(string? mode, string apiKey)
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [PaystackConfigKeys.Mode] = mode, [PaystackConfigKeys.ApiKey] = apiKey });
        harness.Handler.Reply(
            HttpMethod.Get, PaystackSamples.VerifyPath, HttpStatusCode.OK, PaystackSamples.Transaction("pending"));

        await harness.Gateway.GetStatusAsync(PaystackSamples.Reference, CancellationToken.None);

        var sent = Assert.Single(harness.Handler.Requests);
        Assert.Equal("Bearer " + apiKey, sent.Headers["Authorization"]);
    }

    /// <summary>
    /// A mode that is not exactly the word test or the word live is refused instead of guessed, so live money is never
    /// reached by a typo, a different letter case or a stray space.
    /// </summary>
    /// <param name="mode">The mode setting.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("production")]
    [InlineData("TEST")]
    [InlineData("Test")]
    [InlineData("LIVE")]
    [InlineData("Live")]
    [InlineData(" test")]
    [InlineData("live ")]
    public async Task Mode_NotExactlyTestOrLive_ThrowsBeforeAnyCall(string mode)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [PaystackConfigKeys.Mode] = mode });

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.GetStatusAsync(PaystackSamples.Reference, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A key that does not positively belong to the environment of the mode, whether of the other environment, a public
    /// key or of no known kind, is refused before anything is sent, and the message never carries the key.
    /// </summary>
    /// <param name="mode">The mode setting, or <see langword="null"/> for none.</param>
    /// <param name="apiKey">The key that does not suit the mode.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("live", "sk_test_secret-VALUE")]
    [InlineData("test", "sk_live_secret-VALUE")]
    [InlineData(null, "sk_live_secret-VALUE")]
    [InlineData("test", "pk_test_secret-VALUE")]
    [InlineData("live", "pk_live_secret-VALUE")]
    [InlineData("test", "unknown-prefix-secret-VALUE")]
    [InlineData("live", "unknown-prefix-secret-VALUE")]
    public async Task ApiKey_NotOfTheConfiguredMode_ThrowsBeforeAnyCall(string? mode, string apiKey)
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [PaystackConfigKeys.Mode] = mode, [PaystackConfigKeys.ApiKey] = apiKey });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.GetStatusAsync(PaystackSamples.Reference, CancellationToken.None));

        Assert.DoesNotContain(KeySecret, ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A live key in test mode is refused before anything is sent by every operation the host can call, so no operation
    /// can reach live money from the test mode.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ApiKey_LiveKeyInTestMode_IsRefusedByEveryOperation()
    {
        var harness = new GatewayHarness(
            new Dictionary<string, string?> { [PaystackConfigKeys.ApiKey] = "sk_live_" + KeySecret });
        var refund = new RefundInstruction(PaystackSamples.Reference, 400, "refund-1", AlreadyRefundedMinor: 0);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.CreatePaymentAsync(Instruction, CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.GetStatusAsync(PaystackSamples.Reference, CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(refund, CancellationToken.None));
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(PaystackSamples.Reference, 400, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// The secret key is required before anything is sent.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task ApiKey_Missing_ThrowsBeforeAnyCall()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [PaystackConfigKeys.ApiKey] = null });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.GetStatusAsync(PaystackSamples.Reference, CancellationToken.None));

        Assert.Contains(PaystackConfigKeys.ApiKey, ex.Message, StringComparison.Ordinal);
        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// The currency setting decides the numeric code the host compares invoices against, and an empty one means naira.
    /// </summary>
    /// <param name="alpha">The currency setting, or <see langword="null"/> for none.</param>
    /// <param name="numeric">The expected numeric code.</param>
    [Theory]
    [InlineData("NGN", "566")]
    [InlineData("usd", "840")]
    [InlineData("GHS", "936")]
    [InlineData(null, "566")]
    public void CurrencyCode_SettingValue_FollowsTheSetting(string? alpha, string numeric)
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [PaystackConfigKeys.Currency] = alpha });

        Assert.Equal(numeric, harness.Gateway.CurrencyCode);
    }

    /// <summary>
    /// The plugin charges only in its own currency; an invoice in another one is not offered Paystack.
    /// </summary>
    [Fact]
    public void AcceptsCurrency_OtherCurrencyThanTheConfiguredOne_IsFalse()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [PaystackConfigKeys.Currency] = "ZAR" });
        IPaymentPlugin plugin = harness.Gateway;

        Assert.True(plugin.AcceptsCurrency("710"));
        Assert.False(plugin.AcceptsCurrency("840"));
    }

    /// <summary>
    /// A currency the plugin does not charge in is refused when the plugin is used.
    /// </summary>
    [Fact]
    public void CurrencyCode_UnsupportedCurrency_Throws()
    {
        var harness = new GatewayHarness(new Dictionary<string, string?> { [PaystackConfigKeys.Currency] = "AMD" });

        Assert.Throws<InvalidOperationException>(() => harness.Gateway.CurrencyCode);
    }

    /// <summary>
    /// The client is kept while the key stays the same, and a key an administrator saves in between is used by the very
    /// next call, so a cached client never keeps calling Paystack with the old key.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task Calls_KeyChangedBetweenCalls_UseTheNewKeyFromTheNextCall()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, PaystackSamples.VerifyPath, HttpStatusCode.OK, PaystackSamples.Transaction("pending"));

        await harness.Gateway.GetStatusAsync(PaystackSamples.Reference, CancellationToken.None);
        await harness.Gateway.GetStatusAsync(PaystackSamples.Reference, CancellationToken.None);
        harness.Set(PaystackConfigKeys.ApiKey, "sk_test_changed");
        await harness.Gateway.GetStatusAsync(PaystackSamples.Reference, CancellationToken.None);

        Assert.Equal(
            new[]
            {
                "Bearer " + GatewayHarness.ApiKey,
                "Bearer " + GatewayHarness.ApiKey,
                "Bearer sk_test_changed",
            },
            harness.Handler.Requests.Select(r => r.Headers["Authorization"]).ToArray());
    }

    /// <summary>
    /// The plugin id matches the manifest id, which is also the middle segment of every setting key.
    /// </summary>
    [Fact]
    public void PluginId_Constant_IsPaystack()
    {
        Assert.Equal("paystack", PaystackPaymentGateway.PluginId);
    }
}
