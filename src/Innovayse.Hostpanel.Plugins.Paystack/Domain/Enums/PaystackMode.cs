namespace Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

/// <summary>
/// Which Paystack environment the plugin is used with, the <c>mode</c> setting. It decides which secret key prefix is
/// accepted. Values start at 1; 0 is not a mode.
/// </summary>
internal enum PaystackMode
{
    /// <summary>
    /// The test environment: test keys, no real money.
    /// </summary>
    Test = 1,

    /// <summary>
    /// The live environment: live keys and real money.
    /// </summary>
    Live = 2,
}
