using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Hostpanel.Plugins.Paystack.Application;
using Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Configuration;
using Microsoft.Extensions.Configuration;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Support;

/// <summary>
/// A gateway wired to the fake Paystack with test settings, ready for one test.
/// </summary>
internal sealed class GatewayHarness
{
    /// <summary>
    /// The secret key every harness is configured with; tests assert it never leaks.
    /// </summary>
    public const string ApiKey = "sk_test_secret-KEY-VALUE";

    /// <summary>
    /// The payer email the tests put on a payment instruction.
    /// </summary>
    public const string PayerEmail = "billing@example.com";

    /// <summary>
    /// Initializes the harness.
    /// </summary>
    /// <param name="overrides">Settings to replace; a <see langword="null"/> value removes the setting.</param>
    /// <param name="time">
    /// The clock the gateway times its calls on; the system clock when <see langword="null"/>.
    /// </param>
    public GatewayHarness(IReadOnlyDictionary<string, string?>? overrides = null, TimeProvider? time = null)
    {
        var settings = new Dictionary<string, string?>
        {
            [Key(PaystackConfigKeys.ApiKey)] = ApiKey,
            [Key(PaystackConfigKeys.Mode)] = "test",
            [Key(PaystackConfigKeys.Currency)] = "NGN",
        };
        foreach (var (name, value) in overrides ?? new Dictionary<string, string?>())
        {
            settings[Key(name)] = value;
        }

        Configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        Gateway = new PaystackPaymentGateway(
            Configuration, Logger, new HttpClient(Handler), time ?? TimeProvider.System, Store);
    }

    /// <summary>
    /// Gets the configuration the gateway reads its settings from, so a test can change a setting between two calls.
    /// </summary>
    public IConfigurationRoot Configuration { get; }

    /// <summary>
    /// Changes a setting, the way an administrator saves a new value on the Integrations page.
    /// </summary>
    /// <param name="name">The setting key.</param>
    /// <param name="value">The new value.</param>
    public void Set(string name, string value)
    {
        Configuration[Key(name)] = value;
    }

    /// <summary>
    /// Gets the plugin store the gateway keeps the default stored method in.
    /// </summary>
    public InMemoryPluginStore Store { get; } = new();

    /// <summary>
    /// Gets the fake Paystack the gateway talks to.
    /// </summary>
    public FakeHttpMessageHandler Handler { get; } = new();

    /// <summary>
    /// Gets the logger the gateway writes to, which keeps every entry for assertions.
    /// </summary>
    public CapturingLogger<PaystackPaymentGateway> Logger { get; } = new();

    /// <summary>
    /// Gets the gateway under test.
    /// </summary>
    public PaystackPaymentGateway Gateway { get; }

    /// <summary>
    /// Builds the full configuration key of a setting, the way the SDK base class reads it.
    /// </summary>
    /// <param name="name">The setting key.</param>
    /// <returns>The key.</returns>
    private static string Key(string name)
    {
        return $"integration:{PaystackPaymentGateway.PluginId}:{name}";
    }
}
