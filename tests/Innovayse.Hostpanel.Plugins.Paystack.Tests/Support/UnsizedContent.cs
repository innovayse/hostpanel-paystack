using System.Net;
using System.Text;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Support;

/// <summary>
/// The content of an answer that declares no length, as a chunked answer does, so the client cannot refuse it by its
/// header and has to stop reading when the body passes the limit.
/// </summary>
internal sealed class UnsizedContent : HttpContent
{
    /// <summary>
    /// The bytes of the body.
    /// </summary>
    private readonly byte[] _bytes;

    /// <summary>
    /// Initializes the content.
    /// </summary>
    /// <param name="text">The body text, written as UTF-8.</param>
    public UnsizedContent(string text)
    {
        _bytes = Encoding.UTF8.GetBytes(text);
    }

    /// <inheritdoc/>
    protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context)
    {
        return stream.WriteAsync(_bytes, 0, _bytes.Length);
    }

    /// <inheritdoc/>
    protected override bool TryComputeLength(out long length)
    {
        length = 0;
        return false;
    }
}
