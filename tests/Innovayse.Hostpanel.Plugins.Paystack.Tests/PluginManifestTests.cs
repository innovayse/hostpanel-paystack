using System.Security.Cryptography;
using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Manifest;
using Hostpanel.Sdk.Plugins.Payment;
using Hostpanel.Sdk.Plugins.StoredCredentials;
using Innovayse.Hostpanel.Plugins.Paystack.Application;
using Innovayse.Hostpanel.Plugins.Paystack.Domain;
using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.Paystack.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests;

/// <summary>
/// The shipped <c>plugin.json</c>: it must read as the SDK's manifest and agree with the code.
/// </summary>
public sealed class PluginManifestTests
{
    /// <summary>
    /// The SHA-256 of the official logomark file as downloaded from Paystack's media kit, so an edit, a re-export or a
    /// redraw of the icon fails here.
    /// </summary>
    private const string OfficialIconSha256 = "3d08822fa3139b99261562ead9d626d120eabc36dce884b7e9bb0ddffce709f5";

    /// <summary>
    /// The largest icon the host reads, in bytes (256 KiB).
    /// </summary>
    private const int MaxIconBytes = 256 * 1024;

    /// <summary>
    /// The eight bytes every PNG file starts with.
    /// </summary>
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>
    /// Reads the values of a select setting in the order the manifest lists them.
    /// </summary>
    /// <param name="key">The setting key.</param>
    /// <returns>The option values.</returns>
    private static string[] OptionValues(string key)
    {
        var setting = PluginFiles.LoadManifest().GetSettings().Single(s => s.Key == key);
        return setting.Options.Select(o => o.Value).ToArray();
    }

    /// <summary>
    /// The manifest declares version 2, a payment plugin, and the id the code reads its settings under.
    /// </summary>
    [Fact]
    public void Manifest_Loaded_DeclaresAV2PaymentPlugin()
    {
        var manifest = PluginFiles.LoadManifest();

        Assert.Equal(2, manifest.ManifestVersion);
        Assert.Equal(PluginType.Payment, manifest.Type);
        Assert.Equal(PaystackPaymentGateway.PluginId, manifest.Id);
        Assert.Matches("^[a-z0-9-]{1,64}$", manifest.Id);
        Assert.Equal("1.0", manifest.SdkVersion);
        Assert.True(manifest.ShowInIntegrations);
    }

    /// <summary>
    /// The plugin declares the capabilities of the interfaces its gateway implements (the webhook endpoint, the return
    /// of the payer and stored credentials) and the one webhook callback, and no panel route and no external origin:
    /// the payer is sent away to the checkout and no page is framed.
    /// </summary>
    [Fact]
    public void Manifest_Loaded_DeclaresTheCapabilitiesOfTheInterfacesItImplements()
    {
        var manifest = PluginFiles.LoadManifest();

        Assert.Equal(
            new[] { PluginCapabilities.Endpoints, PluginCapabilities.PaymentReturn, PluginCapabilities.StoredCredentials },
            manifest.Capabilities.OrderBy(c => c, StringComparer.Ordinal).ToArray());
        Assert.True(typeof(IPaymentReturnPlugin).IsAssignableFrom(typeof(PaystackPaymentGateway)));
        Assert.True(typeof(IStoredCredentialPlugin).IsAssignableFrom(typeof(PaystackPaymentGateway)));
        Assert.True(typeof(IPaymentRefundStatePlugin).IsAssignableFrom(typeof(PaystackPaymentGateway)));
        var route = Assert.Single(manifest.Api.Callbacks);
        Assert.Equal(PluginRouteMethod.Post, route.Method);
        Assert.Equal(PaystackWebhookEndpoint.Route, route.Path);
        Assert.Empty(manifest.Api.CallbackProblems());
        Assert.Empty(manifest.Api.Client);
        Assert.Empty(manifest.Api.Admin);
        Assert.Empty(manifest.ExternalOrigins);
        Assert.True(typeof(IPluginEndpoints).IsAssignableFrom(typeof(PaystackPaymentGateway)));
    }

    /// <summary>
    /// The plugin relies on what Hostpanel.Sdk 3.19.0 adds (the refund state and the currency of an instruction), which
    /// the first host release that has it is 0.12.0.
    /// </summary>
    [Fact]
    public void Manifest_Loaded_RequiresAHostThatHasTheSdk319Contract()
    {
        var minimum = Version.Parse(PluginFiles.LoadManifest().MinHostVersion!);

        Assert.True(minimum >= new Version(0, 12, 0));
    }

    /// <summary>
    /// The gateway does not claim the cancel capability: an unpaid transaction needs no call.
    /// </summary>
    [Fact]
    public void Gateway_Type_IsNotAPaymentCancelPlugin()
    {
        Assert.False(typeof(IPaymentCancelPlugin).IsAssignableFrom(typeof(PaystackPaymentGateway)));
    }

    /// <summary>
    /// The plugin compiles against the SDK major the host requires.
    /// </summary>
    [Fact]
    public void Plugin_Assembly_IsBuiltAgainstSdkThree()
    {
        var sdk = typeof(PaystackPaymentGateway).Assembly.GetReferencedAssemblies()
            .Single(name => name.Name == "Hostpanel.Sdk");

        Assert.Equal(3, sdk.Version!.Major);
    }

    /// <summary>
    /// The entry point names the gateway class, and that class implements the payment contract.
    /// </summary>
    [Fact]
    public void Manifest_EntryPoint_IsThePaymentGateway()
    {
        var type = typeof(PaystackPaymentGateway).Assembly.GetType(PluginFiles.LoadManifest().EntryPoint);

        Assert.Equal(typeof(PaystackPaymentGateway), type);
        Assert.True(typeof(IPaymentPlugin).IsAssignableFrom(type));
    }

    /// <summary>
    /// The manifest version equals the assembly version, so a release cannot ship a stale manifest.
    /// </summary>
    [Fact]
    public void Manifest_Version_MatchesTheAssembly()
    {
        var assemblyVersion = typeof(PaystackPaymentGateway).Assembly.GetName().Version!;

        Assert.Equal(
            Version.Parse(PluginFiles.LoadManifest().Version),
            new Version(assemblyVersion.Major, assemblyVersion.Minor, assemblyVersion.Build));
    }

    /// <summary>
    /// The settings are typed: the key is a secret, the mode and the currency are selects, and every setting is
    /// required except the optional ones: every currency, the channels, the split code and the subaccount.
    /// </summary>
    [Fact]
    public void Manifest_Settings_AreTypedAndRequired()
    {
        var settings = PluginFiles.LoadManifest().GetSettings().ToDictionary(s => s.Key);

        Assert.Equal(PluginSettingType.Secret, settings[PaystackConfigKeys.ApiKey].Type);
        Assert.Equal(PluginSettingType.Select, settings[PaystackConfigKeys.Mode].Type);
        Assert.Equal("test", settings[PaystackConfigKeys.Mode].Default);
        Assert.Equal(PluginSettingType.Select, settings[PaystackConfigKeys.Currency].Type);
        Assert.Equal(PluginSettingType.Boolean, settings[PaystackConfigKeys.AllCurrencies].Type);
        Assert.Equal(PluginSettingType.Text, settings[PaystackConfigKeys.Channels].Type);
        Assert.Equal(PluginSettingType.Text, settings[PaystackConfigKeys.SplitCode].Type);
        Assert.Equal(PluginSettingType.Text, settings[PaystackConfigKeys.Subaccount].Type);
        var optional = new[]
        {
            PaystackConfigKeys.AllCurrencies,
            PaystackConfigKeys.Channels,
            PaystackConfigKeys.SplitCode,
            PaystackConfigKeys.Subaccount,
        };
        Assert.All(settings.Values.Where(s => !optional.Contains(s.Key)), s => Assert.True(s.Required, s.Key + " must be required."));
        Assert.All(settings.Values.Where(s => optional.Contains(s.Key)), s => Assert.False(s.Required, s.Key + " is optional."));
    }

    /// <summary>
    /// Every setting key the code reads is declared, and nothing is declared that the code ignores.
    /// </summary>
    [Fact]
    public void Manifest_Settings_AreExactlyTheKeysTheCodeReads()
    {
        var declared = PluginFiles.LoadManifest().GetSettings()
            .Select(s => s.Key)
            .OrderBy(k => k, StringComparer.Ordinal)
            .ToArray();
        var read = new[]
        {
            PaystackConfigKeys.ApiKey,
            PaystackConfigKeys.Mode,
            PaystackConfigKeys.Currency,
            PaystackConfigKeys.AllCurrencies,
            PaystackConfigKeys.Channels,
            PaystackConfigKeys.SplitCode,
            PaystackConfigKeys.Subaccount,
        }.OrderBy(k => k, StringComparer.Ordinal).ToArray();

        Assert.Equal(read, declared);
    }

    /// <summary>
    /// The mode select offers exactly the modes the code understands.
    /// </summary>
    [Fact]
    public void Manifest_ModeSelect_OffersExactlyTheModesTheCodeUnderstands()
    {
        var known = Enum.GetValues<PaystackMode>().Select(m => m.ToString().ToLowerInvariant());

        var offered = OptionValues(PaystackConfigKeys.Mode).OrderBy(v => v, StringComparer.Ordinal);

        Assert.Equal(known.OrderBy(v => v, StringComparer.Ordinal), offered);
    }

    /// <summary>
    /// The currency select offers exactly the currencies the code charges in: each one is known to the code, and the
    /// code knows no three letter currency the select leaves out.
    /// </summary>
    [Fact]
    public void Manifest_CurrencySelect_OffersExactlyTheCurrenciesTheCodeChargesIn()
    {
        var offered = OptionValues(PaystackConfigKeys.Currency).OrderBy(v => v, StringComparer.Ordinal).ToList();
        var known = new List<string>();
        for (var first = 'A'; first <= 'Z'; first++)
        {
            for (var second = 'A'; second <= 'Z'; second++)
            {
                for (var third = 'A'; third <= 'Z'; third++)
                {
                    var alpha = new string([first, second, third]);
                    if (PaystackCurrencies.FromAlpha(alpha) is not null)
                    {
                        known.Add(alpha);
                    }
                }
            }
        }

        Assert.NotEmpty(offered);
        Assert.Equal(known, offered);
    }

    /// <summary>
    /// The select defaults are real options.
    /// </summary>
    [Fact]
    public void Manifest_SelectDefaults_AreOptions()
    {
        var selects = PluginFiles.LoadManifest().GetSettings().Where(s => s.Type == PluginSettingType.Select).ToList();

        Assert.NotEmpty(selects);
        foreach (var setting in selects)
        {
            Assert.Contains(setting.Default, setting.Options.Select(o => o.Value));
        }
    }

    /// <summary>
    /// English, Russian and Armenian define the same keys, none of them empty.
    /// </summary>
    [Fact]
    public void Manifest_Locales_DefineTheSameTextKeysInEveryLanguage()
    {
        var locales = PluginFiles.LoadManifest().Locales;

        Assert.Equal(new[] { "en", "hy", "ru" }, locales.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
        foreach (var (name, texts) in locales)
        {
            Assert.Equal(
                locales["en"].Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray(),
                texts.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
            Assert.All(
                texts.Values,
                text => Assert.False(string.IsNullOrWhiteSpace(text), $"A text of locale {name} is empty."));
        }
    }

    /// <summary>
    /// Every label and description of a setting is a text key that exists in the English locale.
    /// </summary>
    [Fact]
    public void Manifest_SettingTexts_AreKeysOfTheEnglishLocale()
    {
        var manifest = PluginFiles.LoadManifest();

        foreach (var setting in manifest.GetSettings())
        {
            Assert.Contains(setting.Label, manifest.Locales["en"].Keys);
            Assert.NotNull(setting.Description);
            Assert.Contains(setting.Description, manifest.Locales["en"].Keys);
        }
    }

    /// <summary>
    /// Every option label of a select is either the value itself (a plain code such as a currency) or a text key that
    /// exists in every language, so a select option is shown in the language of the administrator.
    /// </summary>
    [Fact]
    public void Manifest_OptionLabels_AreCodesOrTextKeysInEveryLanguage()
    {
        var manifest = PluginFiles.LoadManifest();
        var options = manifest.GetSettings().SelectMany(setting => setting.Options).ToList();

        Assert.NotEmpty(options);
        foreach (var option in options)
        {
            if (option.Label == option.Value)
            {
                continue;
            }

            foreach (var (name, texts) in manifest.Locales)
            {
                Assert.True(texts.ContainsKey(option.Label), $"Locale {name} lacks the label {option.Label}.");
            }
        }
    }

    /// <summary>
    /// The icon is Paystack's official logomark: the file that ships hashes to the value taken from the media kit
    /// download, so an edit or a redraw fails here.
    /// </summary>
    [Fact]
    public void Manifest_Icon_IsTheOfficialLogomarkFile()
    {
        var bytes = PluginFiles.ReadIcon();

        Assert.Equal(OfficialIconSha256, Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
    }

    /// <summary>
    /// The manifest names an icon inside the package and a hex colour for the fallback block, and the icon file ships,
    /// is a PNG (the signature, then the IHDR chunk) and is within the size the host reads.
    /// </summary>
    [Fact]
    public void Manifest_Icon_IsAPngInsideThePackage()
    {
        using var manifest = PluginFiles.ReadManifest();
        var icon = manifest.RootElement.GetProperty("icon").GetString();

        Assert.Equal("assets/icon.png", icon);
        Assert.Matches("^#[0-9a-fA-F]{6}$", manifest.RootElement.GetProperty("color").GetString());

        Assert.True(
            File.Exists(PluginFiles.IconPath()), "The icon named by plugin.json must ship beside the manifest.");
        var bytes = PluginFiles.ReadIcon();
        Assert.InRange(bytes.Length, PngSignature.Length, MaxIconBytes);
        Assert.Equal(PngSignature, bytes.Take(PngSignature.Length).ToArray());
        Assert.Equal("IHDR", Encoding.ASCII.GetString(bytes, 12, 4));
    }
}
