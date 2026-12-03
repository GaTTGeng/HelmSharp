using System.Net;

namespace HelmSharp.Registry;

/// <summary>Represents a successful OCI registry HTTP response with a byte-bounded content stream.</summary>
public sealed class OciRegistryResponse : IDisposable
{
    private readonly HttpResponseMessage _response;
    private readonly Stream _content;
    private readonly CancellationTokenSource? _timeoutCts;
    private bool _disposed;

    internal OciRegistryResponse(
        HttpResponseMessage response,
        Stream boundedContent,
        CancellationTokenSource? timeoutCts = null)
    {
        _response = response;
        _content = boundedContent;
        _timeoutCts = timeoutCts;
        StatusCode = response.StatusCode;
        ContentType = response.Content.Headers.ContentType?.MediaType;
        ContentLength = response.Content.Headers.ContentLength;
        Digest = TryGetSingleHeader(response, "Docker-Content-Digest");
        LinkHeaders = response.Headers.TryGetValues("Link", out var linkValues)
            ? linkValues.ToArray()
            : [];
        Link = LinkHeaders.Count > 0 ? LinkHeaders[0] : null;
        Location = response.Headers.Location;
    }

    /// <summary>HTTP status code returned by the registry.</summary>
    public HttpStatusCode StatusCode { get; }

    /// <summary>Response media type, when present.</summary>
    public string? ContentType { get; }

    /// <summary>Reported response content length, when present.</summary>
    public long? ContentLength { get; }

    /// <summary>Value of the <c>Docker-Content-Digest</c> header, when present.</summary>
    public string? Digest { get; }

    /// <summary>Value of the <c>Link</c> header used for paginated tag listings, when present.</summary>
    public string? Link { get; }

    internal IReadOnlyList<string> LinkHeaders { get; }

    /// <summary>Value of the <c>Location</c> header, when present.</summary>
    public Uri? Location { get; }

    /// <summary>Byte-bounded response content stream.</summary>
    public Stream Content
    {
        get
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            return _content;
        }
    }

    /// <summary>Reads the remaining bounded response content into a byte array.</summary>
    public async Task<byte[]> ReadContentAsBytesAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        using var buffer = new MemoryStream();
        await _content.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
        return buffer.ToArray();
    }

    /// <summary>Disposes the response stream and underlying HTTP response.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _content.Dispose();
        _response.Dispose();
        _timeoutCts?.Dispose();
    }

    private static string? TryGetSingleHeader(HttpResponseMessage response, string name)
        => response.Headers.TryGetValues(name, out var values) ? values.FirstOrDefault() : null;
}
