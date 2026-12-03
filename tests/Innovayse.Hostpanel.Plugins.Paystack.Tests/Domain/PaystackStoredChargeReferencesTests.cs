using System.Security.Cryptography;
using System.Text;
using Innovayse.Hostpanel.Plugins.Paystack.Domain;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Domain;

/// <summary>
/// The Paystack reference of a charge of a stored method, made from the host idempotency key.
/// </summary>
public sealed class PaystackStoredChargeReferencesTests
{
    /// <summary>
    /// The same key always makes the same reference, so a retry meets the same transaction, and the reference is the
    /// prefix and the first 40 digits of the SHA-256 of the key, written out here so the test does not check the code
    /// against itself.
    /// </summary>
    [Fact]
    public void ForStoredCharge_ValidKey_IsStableAndIsTheDigestOfTheKey()
    {
        var digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("attempt-1"))).ToLowerInvariant();

        var reference = PaystackReferences.ForStoredCharge("attempt-1");

        Assert.Equal("hp-sc-" + digest[..40], reference);
        Assert.Equal(reference, PaystackReferences.ForStoredCharge("attempt-1"));
        Assert.True(PaystackReferences.IsValid(reference));
    }

    /// <summary>
    /// Another key makes another reference, and a key with characters Paystack refuses in a reference still works.
    /// </summary>
    [Fact]
    public void ForStoredCharge_OtherOrOddKey_MakesAnotherValidReference()
    {
        var plain = PaystackReferences.ForStoredCharge("attempt-1");

        var other = PaystackReferences.ForStoredCharge("attempt-2");
        var odd = PaystackReferences.ForStoredCharge("a b/c?" + new string('k', 58));

        Assert.NotEqual(plain, other);
        Assert.True(PaystackReferences.IsValid(odd));
    }

    /// <summary>
    /// An empty key, and one longer than the host creates, are rejected.
    /// </summary>
    [Fact]
    public void ForStoredCharge_EmptyOrTooLongKey_Throws()
    {
        Assert.Throws<ArgumentException>(() => PaystackReferences.ForStoredCharge(string.Empty));
        Assert.Throws<ArgumentException>(() => PaystackReferences.ForStoredCharge(new string('k', 65)));
        Assert.True(PaystackReferences.IsValid(PaystackReferences.ForStoredCharge(new string('k', 64))));
    }
}
