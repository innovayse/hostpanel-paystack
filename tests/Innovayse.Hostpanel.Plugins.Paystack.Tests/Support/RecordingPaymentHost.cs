using Hostpanel.Sdk.Plugins.Host;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Support;

/// <summary>
/// A host with the payment capability that records the gateway orders the plugin asked it to read.
/// </summary>
internal sealed class RecordingPaymentHost : PlainPluginHost, IPluginHostPaymentApi
{
    /// <summary>
    /// Gets the gateway order ids of the requests, in the order they arrived.
    /// </summary>
    public List<string> Requested { get; } = [];

    /// <inheritdoc/>
    public Task RequestOrderReadAsync(string gatewayOrderId, CancellationToken ct)
    {
        Requested.Add(gatewayOrderId);
        return Task.CompletedTask;
    }
}
