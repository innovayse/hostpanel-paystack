using System.Net;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.Paystack.Application.Exceptions;
using Innovayse.Hostpanel.Plugins.Paystack.Domain.Enums;
using Innovayse.Hostpanel.Plugins.Paystack.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.Paystack.Tests.Support;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Application;

/// <summary>
/// Refunds, and the retry of a refund Paystack already holds, found by the host refund id in the merchant note.
/// </summary>
public sealed class PaystackRefundTests
{
    /// <summary>
    /// A refund of 4.00 with nothing refunded before it.
    /// </summary>
    private static readonly RefundInstruction First =
        new(PaystackSamples.Reference, 400, "refund-1", AlreadyRefundedMinor: 0);

    /// <summary>
    /// Builds a harness whose refund list holds the given refunds and whose transaction reads as the given status.
    /// </summary>
    /// <param name="status">The transaction status word.</param>
    /// <param name="refunds">
    /// The refund objects the list holds, in order; none for a transaction never refunded.
    /// </param>
    /// <returns>The harness.</returns>
    private static GatewayHarness HarnessWithTransaction(string status, params string[] refunds)
    {
        var harness = HarnessWithRefunds(refunds);
        harness.Handler.Reply(
            HttpMethod.Get, PaystackSamples.VerifyPath, HttpStatusCode.OK, PaystackSamples.Transaction(status));
        return harness;
    }

    /// <summary>
    /// Builds a harness whose refund list holds the given refunds, with no transaction route: a call that reads the
    /// transaction fails the test.
    /// </summary>
    /// <param name="objects">The refund objects the list holds, in order.</param>
    /// <returns>The harness.</returns>
    private static GatewayHarness HarnessWithRefunds(params string[] objects)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, PaystackSamples.RefundsPath, HttpStatusCode.OK, PaystackSamples.RefundList(1, objects));
        return harness;
    }

    /// <summary>
    /// A refund lists the refunds of the transaction, reads the transaction, then creates a refund for the exact amount
    /// with the host refund id in the merchant note, and answers the refund id.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_NoEarlierRefund_ListsThenVerifiesThenCreatesTheRefund()
    {
        var harness = HarnessWithTransaction("success");
        harness.Handler.Reply(
            HttpMethod.Post, PaystackSamples.RefundsPath, HttpStatusCode.OK, PaystackSamples.Refund());

        var reference = await harness.Gateway.RefundAsync(First, CancellationToken.None);

        Assert.Equal(PaystackSamples.RefundId, reference);
        Assert.Equal(
            new[] { "GET /refund", "GET " + PaystackSamples.VerifyPath, "POST /refund" },
            harness.Handler.Requests.Select(r => r.Method + " " + r.Path).ToArray());
        var list = harness.Handler.Requests[0];
        Assert.Contains("reference=" + PaystackSamples.Reference, list.Query, StringComparison.Ordinal);
        Assert.Contains("perPage=100", list.Query, StringComparison.Ordinal);
        using var body = JsonDocument.Parse(harness.Handler.Requests[2].Body);
        var root = body.RootElement;
        Assert.Equal(PaystackSamples.Reference, root.GetProperty("transaction").GetString());
        Assert.Equal(JsonValueKind.Number, root.GetProperty("amount").ValueKind);
        Assert.Equal(400L, root.GetProperty("amount").GetInt64());
        Assert.Equal(PaystackSamples.RefundNote, root.GetProperty("merchant_note").GetString());
        Assert.Empty(harness.Logger.Entries);
    }

    /// <summary>
    /// A refund that is waiting, in progress or done is accepted.
    /// </summary>
    /// <param name="status">The refund status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("pending")]
    [InlineData("processing")]
    [InlineData("processed")]
    public async Task RefundAsync_RefundThatStands_IsAccepted(string status)
    {
        var harness = HarnessWithTransaction("success");
        harness.Handler.Reply(
            HttpMethod.Post, PaystackSamples.RefundsPath, HttpStatusCode.OK, PaystackSamples.Refund(status));

        var reference = await harness.Gateway.RefundAsync(First, CancellationToken.None);

        Assert.Equal(PaystackSamples.RefundId, reference);
    }

    /// <summary>
    /// A refund Paystack accepted but that failed, needs attention, is in a state nobody knows or is written in a way
    /// that only looks like a state that stands is raised and logged, never reported as done. The log and the exception
    /// name the status the plugin read, never Paystack's text.
    /// </summary>
    /// <param name="status">The refund status word.</param>
    /// <param name="read">The name of the status the plugin reads from the word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("failed", nameof(PaystackRefundStatus.Failed))]
    [InlineData("needs-attention", nameof(PaystackRefundStatus.NeedsAttention))]
    [InlineData("something_new", nameof(PaystackRefundStatus.Unknown))]
    [InlineData("PROCESSED", nameof(PaystackRefundStatus.Unknown))]
    [InlineData("p_r_o_c_e_s_s_e_d", nameof(PaystackRefundStatus.Unknown))]
    [InlineData("<script>alert(1)</script>", nameof(PaystackRefundStatus.Unknown))]
    public async Task RefundAsync_RefundThatDidNotHappen_ThrowsAndLogsAWarning(string status, string read)
    {
        var harness = HarnessWithTransaction("success");
        harness.Handler.Reply(
            HttpMethod.Post, PaystackSamples.RefundsPath, HttpStatusCode.OK, PaystackSamples.Refund(status));

        var ex = await Assert.ThrowsAsync<PaystackRefundNotDoneException>(
            () => harness.Gateway.RefundAsync(First, CancellationToken.None));

        Assert.Equal(read, ex.Status.ToString());
        Assert.Equal($"Paystack refund was not confirmed: its status is {read}.", ex.Message);
        var warning = Assert.Single(harness.Logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal($"Paystack refund of transaction INV-1001 ended with status {read}", warning.Message);
    }

    /// <summary>
    /// A transaction that is not successful has nothing to refund, and no refund is created.
    /// </summary>
    /// <param name="status">The transaction status word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("abandoned")]
    [InlineData("failed")]
    [InlineData("pending")]
    public async Task RefundAsync_TransactionNotSuccessful_ThrowsAndCreatesNoRefund(string status)
    {
        var harness = HarnessWithTransaction(status);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(First, CancellationToken.None));

        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, PaystackSamples.RefundsPath));
    }

    /// <summary>
    /// An answer that is for another transaction is never refunded in the name of the one asked for, and no refund is
    /// created.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_AnswerForAnotherTransaction_ThrowsAndCreatesNoRefund()
    {
        var harness = HarnessWithRefunds();
        harness.Handler.Reply(
            HttpMethod.Get,
            PaystackSamples.VerifyPath,
            HttpStatusCode.OK,
            PaystackSamples.Transaction("success", reference: "ref_other"));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => harness.Gateway.RefundAsync(First, CancellationToken.None));

        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, PaystackSamples.RefundsPath));
    }

    /// <summary>
    /// A missing instruction is refused before Paystack is called.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_NullInstruction_Throws()
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentNullException>(
            () => harness.Gateway.RefundAsync((RefundInstruction)null!, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// A refund amount that is not above zero is refused before Paystack is called.
    /// </summary>
    /// <param name="amountMinor">The amount in minor units.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(0L)]
    [InlineData(-400L)]
    public async Task RefundAsync_AmountNotPositive_ThrowsBeforeAnyCall(long amountMinor)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => harness.Gateway.RefundAsync(First with { AmountMinor = amountMinor }, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// An instruction with an empty or white space refund id is refused before Paystack is called, because the id is
    /// what makes a retry safe.
    /// </summary>
    /// <param name="refundId">The refund id.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task RefundAsync_BlankRefundId_ThrowsBeforeAnyCall(string refundId)
    {
        var harness = new GatewayHarness();

        await Assert.ThrowsAsync<ArgumentException>(
            () => harness.Gateway.RefundAsync(First with { RefundId = refundId }, CancellationToken.None));

        Assert.Empty(harness.Handler.Requests);
    }

    /// <summary>
    /// The overload without a refund id reads the transaction, creates a refund with a note that carries no reference
    /// and never lists the existing refunds.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_WithoutARefundId_CreatesTheRefundAndNeverListsRefunds()
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(
            HttpMethod.Get, PaystackSamples.VerifyPath, HttpStatusCode.OK, PaystackSamples.Transaction("success"));
        harness.Handler.Reply(
            HttpMethod.Post, PaystackSamples.RefundsPath, HttpStatusCode.OK, PaystackSamples.Refund());

        var reference = await harness.Gateway.RefundAsync(PaystackSamples.Reference, 400, CancellationToken.None);

        Assert.Equal(PaystackSamples.RefundId, reference);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Get, PaystackSamples.RefundsPath));
        using var body = JsonDocument.Parse(harness.Handler.Requests.Last().Body);
        Assert.Equal("Hostpanel refund", body.RootElement.GetProperty("merchant_note").GetString());
    }

    /// <summary>
    /// A retry of a refund Paystack already holds answers that refund and sends nothing, and it does not need the
    /// transaction to read as an ordinary success, which a fully refunded one does not.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RetryOfStandingRefund_AnswersTheEarlierRefundAndSendsNothing()
    {
        var harness = HarnessWithRefunds(PaystackSamples.RefundObject());

        var reference = await harness.Gateway.RefundAsync(First, CancellationToken.None);

        Assert.Equal(PaystackSamples.RefundId, reference);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, PaystackSamples.RefundsPath));
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Get, PaystackSamples.VerifyPath));
    }

    /// <summary>
    /// A refund under a new refund id is made even when an earlier refund of the same size is on record, because only a
    /// refund that carries the same refund id counts as a retry.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_NewRefundId_MakesANewRefundDespiteAnEarlierOne()
    {
        var harness = HarnessWithTransaction("success", PaystackSamples.RefundObject());
        harness.Handler.Reply(
            HttpMethod.Post, PaystackSamples.RefundsPath, HttpStatusCode.OK, PaystackSamples.Refund());

        await harness.Gateway.RefundAsync(First with { RefundId = "refund-2" }, CancellationToken.None);

        Assert.Equal(1, harness.Handler.Count(HttpMethod.Post, PaystackSamples.RefundsPath));
    }

    /// <summary>
    /// A standing refund whose note is not the host's, such as one made by hand in the dashboard, is never taken for
    /// the host refund, so the refund is made.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_RefundMadeByHand_IsNeverTakenForTheHostRefund()
    {
        var harness = HarnessWithTransaction(
            "success", PaystackSamples.RefundObject(id: "99", note: "Refund made by hand"));
        harness.Handler.Reply(
            HttpMethod.Post, PaystackSamples.RefundsPath, HttpStatusCode.OK, PaystackSamples.Refund());

        var reference = await harness.Gateway.RefundAsync(First, CancellationToken.None);

        Assert.Equal(PaystackSamples.RefundId, reference);
        Assert.Equal(1, harness.Handler.Count(HttpMethod.Post, PaystackSamples.RefundsPath));
    }

    /// <summary>
    /// An earlier refund under the same id that failed moved no money, so the retry creates a new one.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_EarlierRefundFailed_MakesANewRefund()
    {
        var harness = HarnessWithTransaction("success", PaystackSamples.RefundObject(status: "failed"));
        harness.Handler.Reply(
            HttpMethod.Post, PaystackSamples.RefundsPath, HttpStatusCode.OK, PaystackSamples.Refund());

        await harness.Gateway.RefundAsync(First, CancellationToken.None);

        Assert.Equal(1, harness.Handler.Count(HttpMethod.Post, PaystackSamples.RefundsPath));
    }

    /// <summary>
    /// An earlier refund under the same id whose outcome is not certain stops the call: no second refund is made, and
    /// the reason is logged with the status the plugin read.
    /// </summary>
    /// <param name="status">The status word of the earlier refund, or <see langword="null"/> for none.</param>
    /// <param name="read">The name of the status the plugin reads from the word.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData("needs-attention", nameof(PaystackRefundStatus.NeedsAttention))]
    [InlineData("something_new", nameof(PaystackRefundStatus.Unknown))]
    [InlineData(null, nameof(PaystackRefundStatus.Unknown))]
    public async Task RefundAsync_EarlierRefundUncertain_ThrowsAndSendsNothing(string? status, string read)
    {
        var harness = HarnessWithRefunds(PaystackSamples.RefundObject(status: status));

        var ex = await Assert.ThrowsAsync<PaystackRefundNotDoneException>(
            () => harness.Gateway.RefundAsync(First, CancellationToken.None));

        Assert.Equal(read, ex.Status.ToString());
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, PaystackSamples.RefundsPath));
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Get, PaystackSamples.VerifyPath));
        var warning = Assert.Single(harness.Logger.Entries);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Equal(
            "Paystack holds a refund of transaction INV-1001 for this refund id with status "
            + $"{read}, so no second refund is made",
            warning.Message);
    }

    /// <summary>
    /// An earlier refund under the same id that has no id of its own cannot be answered, so the call stops and nothing
    /// is sent.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_EarlierRefundWithoutAnId_ThrowsAndSendsNothing()
    {
        var withoutId = "{\"merchant_note\":\"" + PaystackSamples.RefundNote + "\",\"status\":\"processed\"}";
        var harness = HarnessWithRefunds(withoutId);

        var ex = await Assert.ThrowsAsync<PaystackRefundNotDoneException>(
            () => harness.Gateway.RefundAsync(First, CancellationToken.None));

        Assert.Equal(PaystackRefundStatus.Processed, ex.Status);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, PaystackSamples.RefundsPath));
    }

    /// <summary>
    /// When the refund list may hold more refunds than it shows, because Paystack reports more than one page or the
    /// page is full, the refund fails closed instead of risking a double refund, and nothing is sent.
    /// </summary>
    /// <param name="pageCount">How many pages Paystack says the list has.</param>
    /// <param name="listed">How many refunds the page holds.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(2, 1)]
    [InlineData(1, 100)]
    public async Task RefundAsync_RefundListIncomplete_FailsClosedAndSendsNothing(int pageCount, int listed)
    {
        var others = Enumerable.Range(0, listed)
            .Select(i => PaystackSamples.RefundObject(id: (1000 + i).ToString(), note: "Refund made by hand"))
            .ToArray();
        var harness = new GatewayHarness();
        var list = PaystackSamples.RefundList(pageCount, others);
        harness.Handler.Reply(HttpMethod.Get, PaystackSamples.RefundsPath, HttpStatusCode.OK, list);

        var ex = await Assert.ThrowsAsync<PaystackApiException>(
            () => harness.Gateway.RefundAsync(First, CancellationToken.None));

        Assert.Equal(PaystackFailureKind.IncompleteRefundList, ex.Kind);
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, PaystackSamples.RefundsPath));
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Get, PaystackSamples.VerifyPath));
    }

    /// <summary>
    /// A refund list that cannot be read, or that Paystack refuses, raises and sends nothing, so no refund is made on a
    /// guess.
    /// </summary>
    /// <param name="status">The HTTP status of the answer.</param>
    /// <param name="body">The body of the answer.</param>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Theory]
    [InlineData(HttpStatusCode.OK, "not json")]
    [InlineData(HttpStatusCode.OK, "{\"status\":true,\"data\":null}")]
    [InlineData(HttpStatusCode.OK, "{\"status\":true,\"data\":[{\"id\":\"abc\"}]}")]
    [InlineData(HttpStatusCode.InternalServerError, "{\"status\":false}")]
    public async Task RefundAsync_RefundListUnreadable_ThrowsAndSendsNothing(HttpStatusCode status, string body)
    {
        var harness = new GatewayHarness();
        harness.Handler.Reply(HttpMethod.Get, PaystackSamples.RefundsPath, status, body);

        await Assert.ThrowsAsync<PaystackApiException>(
            () => harness.Gateway.RefundAsync(First, CancellationToken.None));

        Assert.Equal(0, harness.Handler.Count(HttpMethod.Post, PaystackSamples.RefundsPath));
        Assert.Equal(0, harness.Handler.Count(HttpMethod.Get, PaystackSamples.VerifyPath));
    }

    /// <summary>
    /// A refusal by Paystack is raised with its code, without the key or Paystack's message.
    /// </summary>
    /// <returns>A task that completes when the assertions have run.</returns>
    [Fact]
    public async Task RefundAsync_PaystackRefuses_ThrowsWithoutSecrets()
    {
        var harness = HarnessWithTransaction("success");
        var answer = PaystackSamples.Error("invalid_amount");
        harness.Handler.Reply(HttpMethod.Post, PaystackSamples.RefundsPath, HttpStatusCode.BadRequest, answer);

        var ex = await Assert.ThrowsAsync<PaystackApiException>(
            () => harness.Gateway.RefundAsync(First, CancellationToken.None));

        Assert.Equal(PaystackFailureKind.Refused, ex.Kind);
        Assert.Equal("Paystack create refund failed: HTTP 400 invalid_amount.", ex.Message);
        Assert.DoesNotContain(GatewayHarness.ApiKey, ex.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("SECRET-MESSAGE", ex.ToString(), StringComparison.Ordinal);
    }
}
