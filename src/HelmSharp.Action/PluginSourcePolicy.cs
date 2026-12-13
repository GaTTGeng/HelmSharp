using System.Net;
using System.Text;

namespace HelmSharp.Action;

internal sealed class PluginSourcePolicy
{
    private const int MaxRedirects = 5;
    private static readonly SocketsHttpHandler DefaultHandler = new()
    {
        AllowAutoRedirect = false,
        UseCookies = false
    };

    private readonly HelmPluginInstallOptions _options;
    private readonly HashSet<string>? _hosts;
    private readonly PluginContentVerification _verification;

    internal PluginSourcePolicy(HelmPluginInstallOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
        _verification = new PluginContentVerification(options);
        _hosts = options.AllowedHosts?.ToHashSet(StringComparer.OrdinalIgnoreCase);
        ValidateHandler(options.HttpMessageHandler);
    }

    // Classify URLs before touching the file system, including for a remote-only host.
    internal Uri? Resolve(string source)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        if (!Path.IsPathFullyQualified(source) && Uri.TryCreate(source, UriKind.Absolute, out var uri))
            return uri;

        if (_verification.Enabled)
            throw new InvalidOperationException("Plugin verification requires a single remote download.");
        if (!_options.AllowLocalDirectories)
            throw new InvalidOperationException("Local plugin sources are disabled.");
        if (!Directory.Exists(source))
            throw new ArgumentException("Expected a local directory or an absolute HTTPS URL.", nameof(source));

        return null;
    }

    internal async Task<byte[]> DownloadAsync(Uri uri, PluginFormat format, CancellationToken ct)
    {
        using var client = new HttpClient(_options.HttpMessageHandler ?? DefaultHandler, disposeHandler: false);
        // Keep the request timeout in force while reading the final response body as well.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(client.Timeout);
        var token = timeout.Token;

        for (var redirects = 0; ; redirects++)
        {
            token.ThrowIfCancellationRequested();
            ValidateRemoteSource(uri);
            ValidateHandler(_options.HttpMessageHandler);

            // A fresh anonymous request for each hop. Never copy headers or read a redirect body.
            using var response = await FromTransportAsync(
                () => client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, token), token);
            if (response.RequestMessage?.RequestUri is { } actual && actual != uri)
                throw new InvalidOperationException("The plugin transport changed the request destination.");

            if (response.StatusCode is not (HttpStatusCode.MovedPermanently or HttpStatusCode.Found
                or HttpStatusCode.SeeOther or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect))
            {
                if (!response.IsSuccessStatusCode)
                    throw new HttpRequestException("Plugin download failed.", null, response.StatusCode);
                if (response.StatusCode == HttpStatusCode.PartialContent || response.Content.Headers.ContentRange is not null)
                    throw new InvalidDataException("A complete plugin download is required.");

                var content = response.Content;
                var length = content.Headers.ContentLength;
                var bytes = format == PluginFormat.Script
                    ? await FromTransportAsync(() => content.ReadAsByteArrayAsync(token), token)
                    : await ReadArchiveAsync(content, token);
                if (length.HasValue && length.Value != bytes.LongLength)
                    throw new InvalidDataException("Plugin download length does not match Content-Length.");

                await _verification.VerifyAsync(bytes, token);
                PluginArchive.CheckFormat(format, bytes);
                // Only legacy, unverified scripts are decoded and written as UTF-8.
                if (format == PluginFormat.Script && !_verification.Enabled)
                    return Encoding.UTF8.GetBytes(await FromTransportAsync(() => content.ReadAsStringAsync(token), token));
                return bytes;
            }

            if (redirects >= MaxRedirects || response.Headers.Location is not { } location
                || !Uri.TryCreate(uri, location, out var next))
                throw new InvalidOperationException("Missing or invalid plugin redirect, or redirect limit reached.");
            if (uri.Scheme == Uri.UriSchemeHttps && next.Scheme != Uri.UriSchemeHttps)
                throw new InvalidOperationException("A secure plugin download cannot redirect to an insecure source.");

            uri = next;
        }
    }

    internal static async Task<byte[]> ReadArchiveAsync(
        HttpContent content, CancellationToken ct, int maxBytes = PluginArchive.MaxDownload)
    {
        if (content.Headers.ContentLength > maxBytes)
            throw new InvalidDataException("Plugin archive exceeds the download limit.");

        using var input = await FromTransportAsync(() => content.ReadAsStreamAsync(ct), ct);
        using var buffer = new MemoryStream();
        var chunk = new byte[64 * 1024];
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var read = await FromTransportAsync(() => input.ReadAsync(chunk.AsMemory(), ct).AsTask(), ct);
            if (read == 0) return buffer.ToArray();
            if (buffer.Length + read > maxBytes)
                throw new InvalidDataException("Plugin archive exceeds the download limit.");
            buffer.Write(chunk, 0, read);
        }
    }

    // Transport exceptions can include source details and response data.
    private static async Task<T> FromTransportAsync<T>(Func<Task<T>> operation, CancellationToken ct)
    {
        try
        {
            return await operation();
        }
        catch (OperationCanceledException)
        {
            throw new OperationCanceledException(ct);
        }
        catch (Exception error)
        {
            throw new HttpRequestException("Plugin download failed.", null, (error as HttpRequestException)?.StatusCode);
        }
    }

    private void ValidateRemoteSource(Uri uri)
    {
        if (uri.Scheme != Uri.UriSchemeHttps && !(uri.Scheme == Uri.UriSchemeHttp && _options.AllowInsecureHttp))
            throw new InvalidOperationException("Plugin downloads require HTTPS unless HTTP is explicitly enabled.");

        if (uri.Host.Length == 0 || uri.UserInfo.Length != 0 || uri.Fragment.Length != 0
            || (_hosts is not null && !_hosts.Contains(uri.IdnHost))
            || _options.IsRemoteSourceAllowed?.Invoke(uri) == false)
            throw new InvalidOperationException("Plugin source denied by the installation policy.");
    }

    private static void ValidateHandler(HttpMessageHandler? handler)
    {
        if (handler is null) return;
        var visited = new HashSet<HttpMessageHandler>(ReferenceEqualityComparer.Instance);
        while (handler is not null)
        {
            if (!visited.Add(handler))
                throw new ArgumentException("The plugin transport contains a cycle.", nameof(handler));
            var unsafeDefaults = handler switch
            {
                HttpClientHandler http => http.AllowAutoRedirect || http.UseCookies || http.Credentials is not null
                    || http.ClientCertificateOptions != ClientCertificateOption.Manual || http.ClientCertificates.Count > 0,
                SocketsHttpHandler sockets => sockets.AllowAutoRedirect || sockets.UseCookies || sockets.Credentials is not null
                    || sockets.SslOptions.ClientCertificates is { Count: > 0 }
                    || sockets.SslOptions.LocalCertificateSelectionCallback is not null,
                _ => false
            };
            if (unsafeDefaults)
                throw new ArgumentException("Plugin HTTP handlers must disable redirects, cookies and credentials.", nameof(handler));
            handler = (handler as DelegatingHandler)?.InnerHandler;
        }
    }
}
