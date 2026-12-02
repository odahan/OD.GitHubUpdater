using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace OD.GitHubUpdater.Internal;

/// <summary>A GitHub answer that carries an explicit diagnostic.</summary>
internal sealed class GitHubApiException : Exception
{
    internal GitHubApiException(UpdateDiagnostic diagnostic)
        : base(diagnostic.Message)
    {
        Diagnostic = diagnostic;
    }

    internal UpdateDiagnostic Diagnostic { get; }
}

/// <summary>
/// Reads <c>GET https://api.github.com/repos/{owner}/{repository}/releases/latest</c> with the
/// required headers and the 15-second metadata timeout.
/// </summary>
internal sealed class GitHubReleaseClient : IDisposable
{
    internal static readonly TimeSpan DefaultMetadataTimeout = TimeSpan.FromSeconds(15);
    internal const string ApiVersion = "2022-11-28";
    internal const string EndpointFormat = "https://api.github.com/repos/{0}/{1}/releases/latest";

    private static readonly ProductInfoHeaderValue UserAgent = new(
        "OD.GitHubUpdater",
        typeof(GitHubUpdater).Assembly.GetName().Version?.ToString() ?? "1.0.0");

    private const int MaxMetadataBytes = 2 * 1024 * 1024;
    private readonly HttpClient _httpClient;

    internal GitHubReleaseClient(HttpMessageHandler? handler, TimeSpan timeout)
    {
        _httpClient = handler is null
            ? new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            : new HttpClient(handler, disposeHandler: false);
        _httpClient.Timeout = timeout;
    }

    internal TimeSpan Timeout => _httpClient.Timeout;

    internal async Task<GitHubRelease> GetLatestReleaseAsync(
        string owner,
        string repository,
        CancellationToken cancellationToken)
    {
        var uri = new Uri(string.Format(
            EndpointFormat,
            Uri.EscapeDataString(owner),
            Uri.EscapeDataString(repository)));

        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        request.Headers.UserAgent.Add(UserAgent);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        request.Headers.TryAddWithoutValidation("X-GitHub-Api-Version", ApiVersion);

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(Timeout);
        using var response = await _httpClient
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token)
            .ConfigureAwait(false);

        ThrowForStatus(response);

        string payload;
        try
        {
            await response.Content.LoadIntoBufferAsync(MaxMetadataBytes, deadline.Token).ConfigureAwait(false);
            payload = await response.Content.ReadAsStringAsync(deadline.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or HttpRequestException)
        {
            throw new GitHubApiException(UpdateDiagnostic.InvalidResponse(
                $"The response of {uri} could not be read: {ex.Message}"));
        }

        try
        {
            return GitHubJson.Parse(payload);
        }
        catch (JsonException ex)
        {
            throw new GitHubApiException(UpdateDiagnostic.InvalidResponse(
                $"GitHub did not return a usable release document for {uri}: {ex.Message}"));
        }
    }

    private static void ThrowForStatus(HttpResponseMessage response)
    {
        var status = response.StatusCode;
        if (status == HttpStatusCode.NotFound)
            throw new GitHubApiException(UpdateDiagnostic.RepositoryNotFound(
                "GitHub answered 404: the repository does not exist or has no release designated as latest."));

        if (response.IsSuccessStatusCode)
            return;

        if (status == HttpStatusCode.TooManyRequests ||
            status == HttpStatusCode.Forbidden &&
            (response.Headers.Contains("Retry-After") ||
             response.Headers.TryGetValues("X-RateLimit-Remaining", out var remaining) && remaining.Contains("0")))
        {
            throw new GitHubApiException(UpdateDiagnostic.RateLimited(
                "GitHub API quota is exhausted or the request is forbidden; retry later or check the rate limit."));
        }

        throw new GitHubApiException(UpdateDiagnostic.NetworkFailure(
                $"GitHub answered HTTP {(int)status} ({response.ReasonPhrase}) for the latest release."));
    }

    public void Dispose() => _httpClient.Dispose();
}
