# Requires PowerShell 7 on Windows x64.
[CmdletBinding()]
param([string]$OutputDirectory = [System.IO.Path]::GetTempPath())

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$run = Join-Path $OutputDirectory ("odu-verify-" + [Guid]::NewGuid().ToString('N').Substring(0, 8))
New-Item -ItemType Directory -Force -Path $run | Out-Null

function Invoke-Dotnet([string[]]$Arguments) {
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) { throw "dotnet $($Arguments[0]) failed. Evidence: $run" }
}

Push-Location $root
try {
    Invoke-Dotnet @('build', 'OD.GitHubUpdater.slnx', '-c', 'Release', '-m:1')
    & './tests/OD.GitHubUpdater.Tests/bin/Release/net10.0/OD.GitHubUpdater.Tests.exe'
    if ($LASTEXITCODE -ne 0) { throw "xUnit failed. Evidence: $run" }

    & './tests/e2e/Invoke-LocalUpdateDemo.ps1' -OutputDirectory $run

    $packageDir = Join-Path $run 'package'
    Invoke-Dotnet @('pack', './src/OD.GitHubUpdater/OD.GitHubUpdater.csproj', '-c', 'Release', '-o', $packageDir)
    $package = Get-ChildItem -LiteralPath $packageDir -Filter 'OD.GitHubUpdater.*.nupkg' | Select-Object -First 1
    if ($null -eq $package) { throw 'The verification produced no NuGet package.' }
    $version = $package.BaseName.Substring('OD.GitHubUpdater.'.Length)

    $archive = [System.IO.Compression.ZipFile]::OpenRead($package.FullName)
    try {
        $manifest = $archive.GetEntry('OD.GitHubUpdater.nuspec')
        $reader = [System.IO.StreamReader]::new($manifest.Open())
        try { [xml]$metadata = $reader.ReadToEnd() } finally { $reader.Dispose() }
        if ($metadata.SelectNodes("//*[local-name()='dependencies']//*[local-name()='dependency']").Count -gt 0) {
            throw 'The package declares a production dependency.'
        }
        $license = $metadata.SelectSingleNode("//*[local-name()='license']")
        if ($null -eq $license -or $license.GetAttribute('type') -ne 'expression' -or $license.InnerText -ne 'MIT') {
            throw 'The package license is not the MIT expression.'
        }
        if ($null -ne $archive.GetEntry('LICENSE')) {
            throw 'The package must not carry the license file.'
        }
        foreach ($entry in @('README.md', 'lib/net10.0/OD.GitHubUpdater.dll', 'lib/net10.0/OD.GitHubUpdater.xml')) {
            if ($null -eq $archive.GetEntry($entry)) { throw "Missing package entry: $entry." }
        }
    }
    finally {
        $archive.Dispose()
    }

    $restore = Join-Path $run 'packages'
    foreach ($sample in @('DemoHost', 'WpfDemo')) {
        $project = "./samples/OD.GitHubUpdater.$sample/OD.GitHubUpdater.$sample.csproj"
        $artifacts = Join-Path $run $sample
        Invoke-Dotnet @('build', $project, '-c', 'Release', '-m:1', '--artifacts-path', $artifacts,
            "-p:UpdaterPackageVersion=$version", "-p:RestoreSources=$packageDir", "-p:RestorePackagesPath=$restore")
    }

    Write-Host "Verification complete. Package and evidence: $run"
}
finally {
    Pop-Location
}
