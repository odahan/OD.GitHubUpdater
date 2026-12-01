namespace OD.GitHubUpdater.Internal;

/// <summary>
/// Normalizes the SHA-256 digests published by GitHub. GitHub uses the
/// <c>sha256:&lt;hex&gt;</c> form while the downloader computes a bare lowercase hex digest;
/// both sides are reduced to the same bare form before any comparison.
/// </summary>
internal static class Sha256Digest
{
    private const string Prefix = "sha256:";
    private const int HexLength = 64;

    /// <summary>Returns the bare lowercase hex digest, or <c>null</c> when the value is missing or malformed.</summary>
    internal static string? Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var text = value.Trim();
        if (text.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
            text = text[Prefix.Length..].Trim();

        if (text.Length != HexLength)
            return null;

        foreach (var c in text)
        {
            if (!Uri.IsHexDigit(c))
                return null;
        }

        return text.ToLowerInvariant();
    }
}
