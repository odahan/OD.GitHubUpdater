# Compatibility entry point for the original handoff check.
# The same local run now covers both auxiliary entry and end-to-end installation.
[CmdletBinding()]
param([string]$OutputDirectory = [System.IO.Path]::GetTempPath())

$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'Invoke-LocalUpdateDemo.ps1') -OutputDirectory $OutputDirectory
