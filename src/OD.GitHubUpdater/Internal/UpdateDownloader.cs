using System.Net;
using System.Security.Cryptography;

namespace OD.GitHubUpdater.Internal;

/// <summary>Downloads an update asset into a distinct working file with size, timeout, progress
/// and host restrictions, then verifies size and SHA-256 against the GitHub metadata.</summary>
internal sealed class UpdateDownloader : IDisposable
{
    internal const long MaxSizeBytes = 1L * 1024 * 1024 * 1024; // 1 GiB
    private const int MaxRedirects = 5;
    private static readonly TimeSpan DownloadTimeout = TimeSpan.FromMinutes(30);

    // Hosts allowed for the initial download URL and every redirect. Only GitHub-owned hosts and
    // its official CDN are permitted; no arbitrary host may be reached from a release asset URL.
    private static readonly HashSet<string> AllowedHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "github.com",
        "release-assets.githubusercontent.com",
        "objects.githubusercontent.com",
        "github-cloud.s3.amazonaws.com",
        "api.github.com",
    };

    private readonly HttpClient _httpClient;
    private readonly TimeSpan _downloadTimeout;

    internal UpdateDownloader(HttpMessageHandler? handler, TimeSpan? downloadTimeout = null)
    {
        _downloadTimeout = downloadTimeout ?? DownloadTimeout;

        // Redirects are followed manually so that every hop is checked against the allowlist.
        // A caller-supplied handler is used as-is (tests); the shipped path disables automatic
        // redirection on the real handler.
        _httpClient = handler is null
            ? new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            : new HttpClient(handler, disposeHandler: false);

        _httpClient.Timeout = DownloadTimeout;
        _httpClient.DefaultRequestHeaders.UserAgent.Add(new System.Net.Http.Headers.ProductInfoHeaderValue(
            "OD.GitHubUpdater",
            typeof(UpdateDownloader).Assembly.GetName().Version?.ToString() ?? "1.0.0"));
    }

    /// <summary>
    /// Downloads <paramref name="assetUrl"/> into <paramref name="destination"/>, enforcing the
    /// size limit and the allowed-host restriction on every redirect, and reports progress through
    /// <paramref name="progress"/>. Returns the SHA-256 hex digest of the downloaded bytes.
    /// </summary>
    internal async Task<string> DownloadAsync(
        Uri assetUrl,
        string destination,
        IProgress<long>? progress,
        CancellationToken cancellationToken,
        long? expectedSize = null)
    {
        // HttpClient.Timeout only covers the response headers with ResponseHeadersRead; the body
        // read is therefore bounded by an explicit linked token so the 30-minute limit holds for
        // the whole transfer.
        using var timeoutSource = new CancellationTokenSource(_downloadTimeout);
        using var linkedSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutSource.Token);
        var token = linkedSource.Token;

        try
        {
            using var response = await SendWithValidatedRedirectsAsync(assetUrl, token).ConfigureAwait(false);

            response.EnsureSuccessStatusCode();

            var contentLength = response.Content.Headers.ContentLength;
            if (contentLength is { } length && length > MaxSizeBytes)
            {
                throw new UpdateDownloadException(
                    UpdateDiagnostic.NetworkFailure(
                        $"The asset exceeds the 1 GiB size limit ({length:#,##0} bytes) and was not downloaded."));
            }

            if (contentLength is { } advertised && expectedSize is { } expected && advertised != expected)
                throw SizeMismatch(advertised, expected);

            using var responseStream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            var destinationDirectory = Path.GetDirectoryName(destination);
            if (!string.IsNullOrEmpty(destinationDirectory))
                Directory.CreateDirectory(destinationDirectory);
            using var fileStream = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            using var hash = SHA256.Create();

            var total = 0L;
            var buffer = new byte[81920];
            int read;
            while ((read = await responseStream.ReadAsync(buffer, token).ConfigureAwait(false)) > 0)
            {
                token.ThrowIfCancellationRequested();

                total += read;
                if (total > MaxSizeBytes)
                {
                    throw new UpdateDownloadException(
                        UpdateDiagnostic.NetworkFailure(
                            $"The asset exceeds the 1 GiB size limit and was not downloaded."));
                }

                if (expectedSize is { } maximum && total > maximum)
                    throw SizeMismatch(total, maximum);

                await fileStream.WriteAsync(buffer, 0, read, token).ConfigureAwait(false);
                hash.TransformBlock(buffer, 0, read, null, 0);

                progress?.Report(total);
            }

            hash.TransformFinalBlock(buffer, 0, 0);
            var digest = Convert.ToHexString(hash.Hash!).ToLowerInvariant();

            var declaredSize = expectedSize ?? contentLength;
            if (declaredSize is { } declared && total != declared)
                throw SizeMismatch(total, declared);

            return digest;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new UpdateDownloadException(UpdateDiagnostic.Timeout(
                $"The download did not complete within {_downloadTimeout.TotalMinutes:0.###} minutes and was abandoned."));
        }
    }

    private static UpdateDownloadException SizeMismatch(long actual, long expected) =>
        new(UpdateDiagnostic.InvalidResponse(
            $"The download size ({actual:#,##0} bytes) does not match the expected size ({expected:#,##0} bytes)."));

    private async Task<HttpResponseMessage> SendWithValidatedRedirectsAsync(
        Uri assetUrl,
        CancellationToken cancellationToken)
    {
        var current = assetUrl;

        for (var redirects = 0; ; redirects++)
        {
            ValidateUrl(current);

            using var request = new HttpRequestMessage(HttpMethod.Get, current);
            var response = await _httpClient
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);

            if (!IsRedirect(response.StatusCode))
                return response;

            var location = response.Headers.Location;
            if (location is null)
            {
                response.Dispose();
                throw new UpdateDownloadException(UpdateDiagnostic.InvalidResponse(
                    $"The download endpoint answered {(int)response.StatusCode} without a redirect location."));
            }

            if (redirects >= MaxRedirects)
            {
                response.Dispose();
                throw new UpdateDownloadException(UpdateDiagnostic.NetworkFailure(
                    $"The download exceeded the maximum of {MaxRedirects} redirects; it was not downloaded."));
            }

            var next = location.IsAbsoluteUri ? location : new Uri(current, location);
            response.Dispose();
            current = next;
        }
    }

    private static bool IsRedirect(HttpStatusCode status) =>
        status is HttpStatusCode.MovedPermanently
            or HttpStatusCode.Found
            or HttpStatusCode.SeeOther
            or HttpStatusCode.TemporaryRedirect
            or HttpStatusCode.PermanentRedirect;

    internal static void ValidateUrl(Uri uri)
    {
        if (!uri.IsAbsoluteUri || uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || !string.IsNullOrEmpty(uri.UserInfo))
        {
            throw new UpdateDownloadException(
                UpdateDiagnostic.NetworkFailure("Only HTTPS download URLs on the default port without credentials are allowed."));
        }

        if (!AllowedHosts.Contains(uri.Host))
        {
            throw new UpdateDownloadException(
                UpdateDiagnostic.NetworkFailure(
                    $"The download host '{uri.Host}' is not an authorized GitHub/CDN host."));
        }
    }

    public void Dispose() => _httpClient.Dispose();
}

/// <summary>Diagnostic for a download or installation failure.</summary>
internal sealed class UpdateDownloadException : Exception
{
    internal UpdateDownloadException(UpdateDiagnostic diagnostic)
        : base(diagnostic.Message)
    {
        Diagnostic = diagnostic;
    }

    internal UpdateDiagnostic Diagnostic { get; }
}
