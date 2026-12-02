namespace OD.GitHubUpdater;

/// <summary>
/// Update candidate produced by the library and reused as-is by the installation: the library
/// never accepts an arbitrary URL or a free destination path from the integrator.
/// </summary>
public sealed class UpdateInfo
{
    internal UpdateInfo(
        Version currentVersion,
        Version remoteVersion,
        Uri releaseUrl,
        string assetName,
        Uri assetDownloadUrl,
        long assetSize,
        string? assetDigest,
        string? owner = null,
        string? repository = null)
    {
        CurrentVersion = currentVersion;
        RemoteVersion = remoteVersion;
        ReleaseUrl = releaseUrl;
        AssetName = assetName;
        AssetDownloadUrl = assetDownloadUrl;
        AssetSize = assetSize;
        AssetDigest = assetDigest;
        Owner = owner;
        Repository = repository;
    }

    internal string? Owner { get; }
    internal string? Repository { get; }

    /// <summary>Stable version of the running application.</summary>
    public Version CurrentVersion { get; }

    /// <summary>Stable version offered by GitHub, strictly greater than <see cref="CurrentVersion"/>.</summary>
    public Version RemoteVersion { get; }

    /// <summary>Web page of the release.</summary>
    public Uri ReleaseUrl { get; }

    /// <summary>Exact name of the expected asset, as configured.</summary>
    public string AssetName { get; }

    /// <summary>Download URL of the asset.</summary>
    public Uri AssetDownloadUrl { get; }

    /// <summary>Declared size of the asset, in bytes.</summary>
    public long AssetSize { get; }

    /// <summary>SHA-256 digest declared by GitHub; may be absent on old releases and then forbids installation.</summary>
    public string? AssetDigest { get; }
}
