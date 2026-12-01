<#
.SYNOPSIS
  End-to-end demonstration of the handoff for LOT-001 (gates G-001-006 executable run and G-001-007).

.DESCRIPTION
  Publishes the demo host as a self-contained single-file Windows x64 EXE, copies it into a
  separate working folder and launches the copy:
    - with the reserved argument: the library code runs, no host output, no window, bounded
      duration, expected exit code and no process left behind;
    - without the reserved argument: the host starts normally.

  Exit code 0 when every assertion holds, 1 otherwise.
#>
[CmdletBinding()]
param(
    [string]$Configuration = 'Release',
    [string]$Runtime = 'win-x64',
    [int]$MaximumDurationSeconds = 30
)

$ErrorActionPreference = 'Stop'

$repositoryRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$project = Join-Path $repositoryRoot 'samples/OD.GitHubUpdater.DemoHost/OD.GitHubUpdater.DemoHost.csproj'
$stageRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("OD.GitHubUpdater-handoff-" + [Guid]::NewGuid().ToString('N'))
$publishDir = Join-Path $stageRoot 'publish'
$workingDir = Join-Path $stageRoot 'working'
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

function Invoke-Host([string[]]$Arguments, [string]$MarkerPath) {
    $exe = Join-Path $workingDir 'OD.GitHubUpdater.DemoHost.exe'
    $markerName = 'OD_DEMO_MARKER'
    $previousValue = [Environment]::GetEnvironmentVariable($markerName)
    [Environment]::SetEnvironmentVariable($markerName, $MarkerPath)

    try {
        $startInfo = New-Object System.Diagnostics.ProcessStartInfo
        $startInfo.FileName = $exe
        $startInfo.UseShellExecute = $false
        $startInfo.CreateNoWindow = $true
        $startInfo.RedirectStandardOutput = $true
        $startInfo.RedirectStandardError = $true
        if ($Arguments -and $Arguments.Count -gt 0) {
            $startInfo.Arguments = ($Arguments -join ' ')
        }

        $stopwatch = [System.Diagnostics.Stopwatch]::StartNew()
        $process = [System.Diagnostics.Process]::Start($startInfo)
        $standardOutput = $process.StandardOutput.ReadToEndAsync()
        $standardError = $process.StandardError.ReadToEndAsync()

        $completed = $process.WaitForExit($MaximumDurationSeconds * 1000)
        if ($completed) { $process.WaitForExit() }
        $stopwatch.Stop()

        $exitCode = $(if ($completed) { $process.ExitCode } else { $null })
        $standardOutText = $(if ($completed) { $standardOutput.GetAwaiter().GetResult() } else { '' })
        $standardErrorText = $(if ($completed) { $standardError.GetAwaiter().GetResult() } else { '' })
    }
    finally {
        [Environment]::SetEnvironmentVariable($markerName, $previousValue)
    }

    return [pscustomobject]@{
        Completed  = $completed
        ExitCode   = $exitCode
        DurationMs = $stopwatch.ElapsedMilliseconds
        StdOut     = $standardOutText
        StdErr     = $standardErrorText
    }
}

function Test-NoLingeringProcess {
    $name = 'OD.GitHubUpdater.DemoHost'
    $running = @(Get-Process -Name $name -ErrorAction SilentlyContinue)
    Assert-Condition ($running.Count -eq 0) "no $name process is left behind"
    if ($running.Count -gt 0) { $running | Stop-Process -Force }
}

Write-Host "Publishing the demo host as a self-contained single-file EXE ($Runtime, $Configuration)..."
dotnet publish $project -c $Configuration -r $Runtime --self-contained true -p:PublishSingleFile=true -o $publishDir
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE." }

New-Item -ItemType Directory -Force -Path $workingDir | Out-Null
Copy-Item (Join-Path $publishDir 'OD.GitHubUpdater.DemoHost.exe') (Join-Path $workingDir 'OD.GitHubUpdater.DemoHost.exe')

Write-Host ''
Write-Host 'Auxiliary mode (copy launched with the reserved argument)'
$marker = Join-Path $stageRoot 'auxiliary.marker'
$auxiliary = Invoke-Host -Arguments '--od-update-apply' -MarkerPath $marker
Assert-Condition $auxiliary.Completed "the copy exits within $MaximumDurationSeconds seconds"
Assert-Condition ($auxiliary.ExitCode -eq 0) "exit code is 0 (actual: $($auxiliary.ExitCode))"
Assert-Condition ([string]::IsNullOrWhiteSpace($auxiliary.StdOut)) 'no host output is produced'
Assert-Condition ([string]::IsNullOrWhiteSpace($auxiliary.StdErr)) 'no error output is produced'
Assert-Condition (Test-Path $marker) 'the library auxiliary-mode code actually ran (marker written)'
Assert-Condition ($auxiliary.DurationMs -lt ($MaximumDurationSeconds * 1000)) "duration is bounded ($($auxiliary.DurationMs) ms)"
Test-NoLingeringProcess

Write-Host ''
Write-Host 'Normal mode (same copy without the reserved argument)'
$marker2 = Join-Path $stageRoot 'normal.marker'
$normal = Invoke-Host -Arguments @() -MarkerPath $marker2
Assert-Condition $normal.Completed "the host exits within $MaximumDurationSeconds seconds"
Assert-Condition ($normal.ExitCode -eq 0) "exit code is 0 (actual: $($normal.ExitCode))"
Assert-Condition ($normal.StdOut -match 'NORMAL-MODE') 'the host application starts normally'
Assert-Condition (-not (Test-Path $marker2)) 'the auxiliary code did not run'
Test-NoLingeringProcess

Write-Host ''
Remove-Item -Recurse -Force $stageRoot -ErrorAction SilentlyContinue

if ($failures.Count -gt 0) {
    Write-Host "$($failures.Count) assertion(s) failed:" -ForegroundColor Red
    $failures | ForEach-Object { Write-Host "  - $_" -ForegroundColor Red }
    exit 1
}

Write-Host 'All handoff assertions passed.' -ForegroundColor Green
exit 0
