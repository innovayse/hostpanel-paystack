using Innovayse.Hostpanel.Plugins.Paystack.Domain;
using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Domain;

/// <summary>
/// The check that an answer is for the transaction that was asked about.
/// </summary>
public sealed class PaystackTransactionTests
{
    /// <summary>
    /// An answer that carries exactly the requested reference is for that transaction.
    /// </summary>
    [Fact]
    public void IsFor_SameReference_IsTrue()
    {
        var transaction = new PaystackTransaction("ref_abc", PaystackTransactionStatus.Success, "NGN", 1050000m);

        Assert.True(transaction.IsFor("ref_abc"));
    }

    /// <summary>
    /// An answer with another reference, a reference that differs only in letter case, or none is not for the
    /// transaction that was asked about.
    /// </summary>
    /// <param name="reference">The reference in the answer, or <see langword="null"/> for none.</param>
    [Theory]
    [InlineData("ref_other")]
    [InlineData("REF_ABC")]
    [InlineData("ref_abc ")]
    [InlineData(null)]
    public void IsFor_OtherReference_IsFalse(string? reference)
    {
        var transaction = new PaystackTransaction(reference, PaystackTransactionStatus.Success, "NGN", 1050000m);

        Assert.False(transaction.IsFor("ref_abc"));
    }
}
