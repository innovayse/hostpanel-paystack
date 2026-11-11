using System.Net;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Support;

/// <summary>
/// One canned answer of the fake Paystack.
/// </summary>
/// <param name="Status">The HTTP status to answer.</param>
/// <param name="Body">The JSON body to answer.</param>
/// <param name="Throws">
/// An exception to throw instead of answering, standing for a broken connection or a timeout; <see langword="null"/> to
/// answer.
/// </param>
/// <param name="AnsweredFrom">
/// The address the answer claims to come from, which differs from the address called after a redirect was followed;
/// <see langword="null"/> for an answer from the address that was called.
/// </param>
/// <param name="WithoutLength">
/// <see langword="true"/> to answer with a body that declares no length, so a reader has to count the bytes it takes.
/// </param>
internal sealed record FakeReply(
    HttpStatusCode Status,
    string Body,
    Exception? Throws = null,
    Uri? AnsweredFrom = null,
    bool WithoutLength = false);
