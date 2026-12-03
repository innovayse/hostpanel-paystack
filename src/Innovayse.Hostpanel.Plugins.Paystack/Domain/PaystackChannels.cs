using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paystack.Domain;

/// <summary>
/// The payment channels the checkout can offer, their wire words and the currencies each one works in. The operator
/// lists the channels to offer in one setting; for each payment the plugin sends only those that work in the currency
/// of the payment, so a channel that cannot be used for that currency is never asked for. When nothing is left the
/// plugin sends no list at all and Paystack offers every channel enabled on the account.
/// </summary>
internal static class PaystackChannels
{
    /// <summary>
    /// The character that separates the channels in the setting.
    /// </summary>
    private const char Separator = ',';

    /// <summary>
    /// The wire word and the currencies of each channel. A <see langword="null"/> currency list means every currency
    /// the plugin charges in. The currencies are those of the countries the channel is offered in: Nigeria for bank,
    /// USSD, QR and bank transfer, Ghana and Kenya for mobile money, South Africa for EFT, Capitec Pay and
    /// PayAttitude.
    /// </summary>
    private static readonly Dictionary<PaystackChannel, (string Word, string[]? Currencies)> Table = new()
    {
        [PaystackChannel.Card] = ("card", null),
        [PaystackChannel.ApplePay] = ("apple_pay", null),
        [PaystackChannel.Bank] = ("bank", ["NGN"]),
        [PaystackChannel.Ussd] = ("ussd", ["NGN"]),
        [PaystackChannel.Qr] = ("qr", ["NGN"]),
        [PaystackChannel.BankTransfer] = ("bank_transfer", ["NGN"]),
        [PaystackChannel.MobileMoney] = ("mobile_money", ["GHS", "KES"]),
        [PaystackChannel.Eft] = ("eft", ["ZAR"]),
        [PaystackChannel.CapitecPay] = ("capitec_pay", ["ZAR"]),
        [PaystackChannel.PayAttitude] = ("payattitude", ["ZAR"]),
    };

    /// <summary>
    /// Reads the setting that lists the channels to offer.
    /// </summary>
    /// <param name="setting">
    /// The words separated by commas, in any letter case with spaces around them; <see langword="null"/> or empty for
    /// no choice.
    /// </param>
    /// <returns>The channels, once each, in the order written; empty when the setting is empty.</returns>
    /// <exception cref="FormatException">A word is not the name of a channel.</exception>
    public static IReadOnlyList<PaystackChannel> Parse(string? setting)
    {
        if (string.IsNullOrWhiteSpace(setting))
        {
            return [];
        }

        var channels = new List<PaystackChannel>();
        var words = setting.Split(Separator, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        foreach (var word in words)
        {
            var channel = FromWord(word)
                ?? throw new FormatException("The channels setting names a channel Paystack does not offer.");
            if (!channels.Contains(channel))
            {
                channels.Add(channel);
            }
        }

        return channels;
    }

    /// <summary>
    /// Keeps the channels that work in a currency.
    /// </summary>
    /// <param name="channels">The channels the operator listed.</param>
    /// <param name="currency">The currency of the payment.</param>
    /// <returns>The channels usable for the currency, in the order given; empty when none is.</returns>
    public static IReadOnlyList<PaystackChannel> ForCurrency(
        IReadOnlyList<PaystackChannel> channels, PaystackCurrency currency)
    {
        return channels
            .Where(c => Table[c].Currencies is not { } currencies || currencies.Contains(currency.Alpha))
            .ToList();
    }

    /// <summary>
    /// Finds a channel by the word Paystack uses for it.
    /// </summary>
    /// <param name="word">The word, in any letter case; may be <see langword="null"/>.</param>
    /// <returns>The channel, or <see langword="null"/> when the word names none this plugin knows.</returns>
    public static PaystackChannel? FromWord(string? word)
    {
        return Table.Where(e => string.Equals(e.Value.Word, word, StringComparison.OrdinalIgnoreCase))
            .Select(e => (PaystackChannel?)e.Key)
            .FirstOrDefault();
    }

    /// <summary>
    /// Gets the word Paystack uses for a channel.
    /// </summary>
    /// <param name="channel">The channel.</param>
    /// <returns>The wire word.</returns>
    public static string WireWord(PaystackChannel channel)
    {
        return Table[channel].Word;
    }
}
