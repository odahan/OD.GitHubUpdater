<#
.SYNOPSIS
  End-to-end automated update scenario of LOT-003 (gate G-003-003).

.DESCRIPTION
  Publishes two local versions (N = 1.0.0 current, N+1 = 1.1.0) of the DemoHost as
  self-contained single-file Windows x64 EXEs, serves the N+1 asset through the
  local release source, and drives the full passage: detection (UpdateAvailable),
  consented download, integrity checks, auxiliary replacement, restart on N+1 and
  backup of N present.

  The host exits before the asynchronous auxiliary process finishes replacement and
  restart, so the script waits on a bounded readiness condition (never a blind
  sleep). Assertions cover process exit, resulting file hashes (SHA-256), backup
  file, original path and local name preserved, restart of the new version on N+1,
  bounded duration, no error output, no staged file left behind and no lingering
  process.

  Exit code 0 when every assertion holds, 1 otherwise.
#>
[CmdletBinding()]
param(
    [string]$Configuration = 'Release',
    [string]$Runtime = 'win-x64',
    [int]$MaximumDurationSeconds = 90,
    [int]$RestartTimeoutSeconds = 30
)

$ErrorActionPreference = 'Stop'

$repositoryRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$project = Join-Path $repositoryRoot 'samples/OD.GitHubUpdater.DemoHost/OD.GitHubUpdater.DemoHost.csproj'
$stageRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("OD.GitHubUpdater-e2e-local-" + [Guid]::NewGuid().ToString('N'))
$publishCurrentDir = Join-Path $stageRoot 'v1'
$publishNewDir = Join-Path $stageRoot 'v2'
$workingDir = Join-Path $stageRoot 'working'
$exeName = 'OD.GitHubUpdater.DemoHost.exe'
$processName = [System.IO.Path]::GetFileNameWithoutExtension($exeName)
$failures = New-Object System.Collections.Generic.List[string]

function Assert-Condition([bool]$Condition, [string]$Message) {
    if ($Condition) {
        Write-Host "  PASS  $Message"
    }
    else {
        Write-Host "  FAIL  $Message"
        $failures.Add($Message) | Out-Null
    }
}

function Get-Sha256([string]$Path) {
    try {
        if (-not (Test-Path -LiteralPath $Path)) { return $null }
        return (Get-FileHash -Algorithm SHA256 -LiteralPath $Path).Hash
    }
    catch { return $null }
}

function Wait-ForCondition([scriptblock]$Condition, [int]$TimeoutSeconds) {
    $deadline = [DateTimeOffset]::UtcNow.AddSeconds($TimeoutSeconds)
    while ([DateTimeOffset]::UtcNow -lt $deadline) {
        if (& $Condition) { return $true }
        Start-Sleep -Milliseconds 100
    }
    return [bool](& $Condition)
}

function Invoke-Host([string[]]$Arguments, [string]$RestartMarker) {
    $exe = Join-Path $workingDir $exeName
    $startInfo = New-Object System.Diagnostics.ProcessStartInfo
    $startInfo.FileName = $exe
    $startInfo.UseShellExecute = $false
    $startInfo.CreateNoWindow = $true
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true
    if ($Arguments -and $Arguments.Count -gt 0) {
        $startInfo.Arguments = ($Arguments -join ' ')
    }

    $markerName = 'OD_DEMO_RESTART_MARKER'
    $previousMarker = [Environment]::GetEnvironmentVariable($markerName)

    $stopwatch = [System.Diagnostics.Stopwatch]::StartNew()
    try {
        if ($RestartMarker) { [Environment]::SetEnvironmentVariable($markerName, $RestartMarker) }
        $process = [System.Diagnostics.Process]::Start($startInfo)
    }
    finally {
        [Environment]::SetEnvironmentVariable($markerName, $previousMarker)
    }

    $standardOutput = $process.StandardOutput.ReadToEndAsync()
    $standardError = $process.StandardError.ReadToEndAsync()

    $completed = $process.WaitForExit($MaximumDurationSeconds * 1000)
    if (-not $completed) { $process.Kill($true) }
    $process.WaitForExit()
    $stopwatch.Stop()

    return [pscustomobject]@{
        Completed  = $completed
        ExitCode   = $(if ($completed) { $process.ExitCode } else { $null })
        DurationMs = $stopwatch.ElapsedMilliseconds
        StdOut     = $standardOutput.GetAwaiter().GetResult()
        StdErr     = $standardError.GetAwaiter().GetResult()
    }
}

Write-Host "Publishing the DemoHost as a self-contained single-file EXE ($Runtime, $Configuration)..."
dotnet publish $project -c $Configuration -r $Runtime --self-contained true -p:PublishSingleFile=true -o $publishCurrentDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE." }

dotnet publish $project -c $Configuration -r $Runtime --self-contained true -p:PublishSingleFile=true -p:Version=1.1.0 -o $publishNewDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE." }

New-Item -ItemType Directory -Force -Path $workingDir | Out-Null
$originalCurrentPath = Join-Path $publishCurrentDir $exeName
$targetFullPath = [System.IO.Path]::GetFullPath((Join-Path $workingDir $exeName))
Copy-Item $originalCurrentPath $targetFullPath

$assetPath = Join-Path $publishNewDir $exeName

$originalCurrentHash = Get-Sha256 $originalCurrentPath
$assetHash = Get-Sha256 $assetPath

# Reserved working folder: installation folder + "OD.GitHubUpdater-" + SHA-256(UTF-8 full target path, lowercase hex).
$expectedWorkingFolderName = 'OD.GitHubUpdater-' + [System.BitConverter]::ToString(
    [System.Security.Cryptography.SHA256]::HashData([System.Text.Encoding]::UTF8.GetBytes($targetFullPath))
).Replace('-', '').ToLowerInvariant()
$workingFolderPath = Join-Path $workingDir $expectedWorkingFolderName
$backupName = [System.IO.Path]::GetFileNameWithoutExtension($exeName) + '.od-backup'
$backupPath = Join-Path $workingFolderPath $backupName
$stagedNewPath = Join-Path $workingFolderPath ($exeName + '.new')
$restartMarkerPath = Join-Path $stageRoot 'restarted.marker'

Write-Host ''
Write-Host 'Local-source end-to-end update: detection, consent, install, replacement, restart on N+1.'
$hostRun = Invoke-Host -Arguments @(
    ('--e2e-local=1'),
    ('--e2e-asset-path="' + $assetPath + '"'),
    ('--e2e-current=1.0.0'),
    ('--e2e-remote=1.1.0')
) -RestartMarker $restartMarkerPath

Write-Host "  Host exit code: $($hostRun.ExitCode)"
Assert-Condition $hostRun.Completed "the host exits within $MaximumDurationSeconds seconds"
Assert-Condition ($hostRun.ExitCode -eq 0) "exit code is 0 (actual: $($hostRun.ExitCode))"
Assert-Condition ($hostRun.StdOut -match 'E2E_STATUS=UpdateAvailable') 'the local release source answered UpdateAvailable'
Assert-Condition ($hostRun.StdOut -match 'E2E_UPDATE=1\.0\.0\.0->1\.1\.0\.0') 'the update candidate 1.0.0.0->1.1.0.0 was produced'
Assert-Condition ($hostRun.StdOut -match 'E2E_RESULT=ReadyToExit') 'the install preparation reached ReadyToExit'
Assert-Condition ($hostRun.StdErr -eq '') 'no error output is produced'
Assert-Condition ($hostRun.DurationMs -lt ($MaximumDurationSeconds * 1000)) "duration is bounded ($($hostRun.DurationMs) ms)"

Write-Host ''
Write-Host 'Waiting for the asynchronous auxiliary process to complete replacement and restart (bounded readiness).'
$ready = Wait-ForCondition -TimeoutSeconds $RestartTimeoutSeconds -Condition {
    (Test-Path -LiteralPath $backupPath) -and
    (Test-Path -LiteralPath $targetFullPath) -and
    ((Get-Sha256 $targetFullPath) -eq $assetHash) -and
    (-not (Test-Path -LiteralPath $stagedNewPath)) -and
    (Test-Path -LiteralPath $restartMarkerPath)
}
Assert-Condition $ready "auxiliary replacement and restart completed within $RestartTimeoutSeconds seconds"

Write-Host ''
Write-Host 'Restart on N+1: the installed EXE is started again in normal mode.'
if (Test-Path -LiteralPath $restartMarkerPath) {
    $restarted = (Get-Content -LiteralPath $restartMarkerPath -Raw).Trim()
    $restartedParts = $restarted -split '\|', 2
    $restartedPath = $restartedParts[0]
    $restartedVersion = $(if ($restartedParts.Count -gt 1) { $restartedParts[1] } else { '' })
    Assert-Condition ($restartedPath -eq $targetFullPath) "restarted process runs the original installed path ($restartedPath)"
    Assert-Condition ($restartedVersion -eq '1.1.0.0') "restarted process is N+1 assembly version 1.1.0.0 (actual: $restartedVersion)"
}
else {
    Assert-Condition $false 'restarted process marker was written'
    Assert-Condition $false 'restarted process is N+1 assembly version 1.1.0.0'
}

$noLingering = Wait-ForCondition -TimeoutSeconds $RestartTimeoutSeconds -Condition {
    @(Get-Process -Name $processName -ErrorAction SilentlyContinue).Count -eq 0
}
Assert-Condition $noLingering "no $processName process is left behind"
$lingering = @(Get-Process -Name $processName -ErrorAction SilentlyContinue)
if ($lingering.Count -gt 0) { $lingering | Stop-Process -Force }

Write-Host ''
Write-Host 'Post-update state: original path and local name preserved, backup of N present, installed file is N+1.'

Assert-Condition (Test-Path -LiteralPath $targetFullPath) 'the original EXE path is preserved'
Assert-Condition ([System.IO.Path]::GetFileName($targetFullPath) -ceq $exeName) 'the local file name is preserved'
Assert-Condition (Test-Path -LiteralPath $workingFolderPath) "reserved working folder $expectedWorkingFolderName exists"

$installedHash = Get-Sha256 $targetFullPath
Assert-Condition ($installedHash -eq $assetHash) "installed file SHA-256 is the N+1 asset ($installedHash)"
Assert-Condition ($installedHash -ne $originalCurrentHash) 'installed file is no longer N'

if (Test-Path -LiteralPath $backupPath) {
    $backupHash = Get-Sha256 $backupPath
    Assert-Condition $true "backup of the previous version is present at $backupPath"
    Assert-Condition ($backupHash -eq $originalCurrentHash) "backup SHA-256 is N original ($backupHash)"
}
else {
    Assert-Condition $false "backup of the previous version is present at $backupPath"
    Assert-Condition $false "backup SHA-256 is N original"
}

$leftovers = @(Get-ChildItem -Force -Recurse $workingDir | Where-Object { $_.Name -like '*.new' })
Assert-Condition ($leftovers.Count -eq 0) 'no staged .new file is left behind'

Write-Host ''
Remove-Item -Recurse -Force $stageRoot -ErrorAction SilentlyContinue

if ($failures.Count -gt 0) {
    Write-Host "$($failures.Count) assertion(s) failed:" -ForegroundColor Red
    $failures | ForEach-Object { Write-Host "  - $_" -ForegroundColor Red }
    exit 1
}

Write-Host 'All local update assertions passed.' -ForegroundColor Green
exit 0
