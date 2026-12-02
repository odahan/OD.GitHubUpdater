# Requires PowerShell 7 on Windows x64.
[CmdletBinding()]
param([string]$OutputDirectory = [System.IO.Path]::GetTempPath())

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$project = Join-Path $root 'samples/OD.GitHubUpdater.DemoHost/OD.GitHubUpdater.DemoHost.csproj'
$stage = Join-Path $OutputDirectory ("odu-e2e-" + [Guid]::NewGuid().ToString('N').Substring(0, 8))
$current = Join-Path $stage 'current'
$next = Join-Path $stage 'next'
$localFolder = 'Éditeur média'
$padding = 'a' * [Math]::Max(1, 180 - $stage.Length - $localFolder.Length - 2)
$install = Join-Path (Join-Path $stage $padding) $localFolder
$exeName = 'OD.GitHubUpdater.DemoHost.exe'
$target = Join-Path $install 'Éditeur média.exe'
$marker = Join-Path $stage 'restarted.txt'

function Assert-Result([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw "$Message. Evidence: $stage" }
    Write-Host "PASS $Message"
}

function Invoke-Demo([string[]]$Arguments, [string]$Answer = '') {
    $start = [System.Diagnostics.ProcessStartInfo]::new()
    $start.FileName = $target
    $start.WorkingDirectory = $stage
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardInput = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    if ($Answer -eq 'y') { $start.Environment['OD_DEMO_RESTART_MARKER'] = $marker }
    foreach ($argument in $Arguments) { $start.ArgumentList.Add($argument) }

    $process = [System.Diagnostics.Process]::Start($start)
    try {
        $stdout = $process.StandardOutput.ReadToEndAsync()
        $stderr = $process.StandardError.ReadToEndAsync()
        if ($Answer) { $process.StandardInput.WriteLine($Answer) }
        $process.StandardInput.Close()
        if (-not $process.WaitForExit(30000)) {
            if (-not $process.HasExited) { $process.Kill($true) }
            throw "The demo did not exit within 30 seconds. Evidence: $stage"
        }

        $timeout = [TimeSpan]::FromSeconds(10)
        return @{
            ExitCode = $process.ExitCode
            StdOut = $stdout.WaitAsync($timeout).GetAwaiter().GetResult()
            StdErr = $stderr.WaitAsync($timeout).GetAwaiter().GetResult()
        }
    }
    finally {
        $process.Dispose()
    }
}

foreach ($build in @(@{ Version = '1.0.0'; Output = $current }, @{ Version = '1.1.0'; Output = $next })) {
    dotnet publish $project -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:DebugType=None -p:EnableUpdaterTestSource=true "-p:Version=$($build.Version)" -o $build.Output
    if ($LASTEXITCODE -ne 0) { throw "Demo publication failed. Evidence: $stage" }
}
New-Item -ItemType Directory -Force -Path $install | Out-Null
Copy-Item -LiteralPath (Join-Path $current $exeName) -Destination $target
$asset = Join-Path $next $exeName
$before = (Get-FileHash -LiteralPath $target).Hash
$expected = (Get-FileHash -LiteralPath $asset).Hash
$arguments = @('--local-update', "--local-asset=$asset", "--local-state=$(Join-Path $stage 'state')")

$auxiliary = Invoke-Demo -Arguments @('--od-update-apply')
Assert-Result ($auxiliary.ExitCode -ne 0 -and $auxiliary.StdErr -match '^NoPendingUpdate: There is no update waiting to be installed\.' -and $auxiliary.StdOut -eq '') 'Auxiliary invocation without a handoff reports no pending update and skips normal startup'

$declined = Invoke-Demo -Arguments $arguments -Answer 'n'
Assert-Result ($declined.ExitCode -eq 0 -and $declined.StdOut -match 'Update postponed') 'The console demo presents the release and accepts refusal'
Assert-Result (((Get-FileHash -LiteralPath $target).Hash -eq $before) -and @(Get-ChildItem -LiteralPath $install -Directory -Force).Count -eq 0) 'Refusal leaves the EXE unchanged and creates no staging directory'

$accepted = Invoke-Demo -Arguments $arguments -Answer 'y'
Assert-Result ($accepted.ExitCode -eq 0 -and $accepted.StdOut -match 'ReadyToExit') "The consented installation prepares the handoff ($($accepted.StdErr))"

$timer = [System.Diagnostics.Stopwatch]::StartNew()
$restart = $null
do {
    if (Test-Path -LiteralPath $marker) {
        $restart = Get-Content -LiteralPath $marker -Raw -ErrorAction SilentlyContinue
    }
    if ($restart -match '\|1\.1\.0\.0\|.*\|\d+$') { break }
    Start-Sleep -Milliseconds 100
} while ($timer.Elapsed.TotalSeconds -lt 30)

$parts = $restart -split '\|'
Assert-Result ($parts.Count -eq 4 -and ($parts[0..2] -join '|') -eq "$target|1.1.0.0|$stage") 'Version 1.1.0 restarted at the original executable path and working directory'
Assert-Result ((Get-FileHash -LiteralPath $target).Hash -eq $expected) 'The installed EXE matches the release SHA-256'
$backups = @(Get-ChildItem -LiteralPath $install -Filter '*.od-backup' -Recurse -File -Force)
Assert-Result ($backups.Count -eq 1 -and (Get-FileHash -LiteralPath $backups[0].FullName).Hash -eq $before) 'The only backup matches the previous EXE'
Assert-Result (@(Get-ChildItem -LiteralPath $install -Filter '*.new' -Recurse -File -Force).Count -eq 0) 'Replacement consumed the staged EXE'

$restarted = Get-Process -Id ([int]$parts[3]) -ErrorAction SilentlyContinue
if ($restarted -and $restarted.Path -eq $target) {
    Assert-Result ($restarted.WaitForExit(5000)) 'The restarted console host exited normally'
}
Copy-Item -LiteralPath $backups[0].FullName -Destination $target -Force
Assert-Result ((Get-FileHash -LiteralPath $target).Hash -eq $before) 'Manual restoration returns the previous EXE'
Write-Host "Evidence: $stage"
