#requires -Version 5.1
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [Parameter(Mandatory = $true)][string]$SetupPath,
    [string]$OutputDir = 'artifacts\installer'
)

$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)

if ($Version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$') {
    throw "Version must be semver2 (got '$Version')"
}

$setupFullPath = (Resolve-Path $SetupPath).Path
$outputFullPath = [System.IO.Path]::GetFullPath($OutputDir)
New-Item -ItemType Directory -Path $outputFullPath -Force | Out-Null

$compiler = (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source
if (-not $compiler) {
    $candidates = @(
        (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
        (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe')
    )
    $compiler = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $compiler) {
    throw 'Inno Setup 6 compiler not found. Install Inno Setup 6 before building the guided installer.'
}

$previousVersion = $env:GLOWDESK_VERSION
$previousSetupPath = $env:GLOWDESK_SETUP_PATH
$previousOutputDir = $env:GLOWDESK_INSTALLER_OUTPUT_DIR
try {
    $env:GLOWDESK_VERSION = $Version
    $env:GLOWDESK_SETUP_PATH = $setupFullPath
    $env:GLOWDESK_INSTALLER_OUTPUT_DIR = $outputFullPath

    & $compiler '/Qp' 'build\GlowDeskInstaller.iss'
    if ($LASTEXITCODE -ne 0) { throw 'Inno Setup compilation failed.' }
}
finally {
    $env:GLOWDESK_VERSION = $previousVersion
    $env:GLOWDESK_SETUP_PATH = $previousSetupPath
    $env:GLOWDESK_INSTALLER_OUTPUT_DIR = $previousOutputDir
}