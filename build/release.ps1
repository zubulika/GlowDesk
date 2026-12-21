#requires -Version 5.1
<#
.SYNOPSIS
  Packs and publishes a GlowDesk release with Velopack (vpk).

.DESCRIPTION
  Mirrors .github/workflows/release.yml so releases can be cut locally.
  Keep the vpk arguments in sync with that workflow.

  Typical local release:
    ./build/release.ps1 -Version 0.2.0 -DownloadLatest -Upload

  CI splits this into two calls so optional SignPath signing can run
  between pack and upload:
    ./build/release.ps1 -Version $v -PackDir publish -DownloadLatest -SkipWizard
    # ... sign Releases/GlowDesk-win-Setup.exe, then build the wizard installer ...
    ./build/release.ps1 -Version $v -UploadOnly -Upload
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [string]$PackDir = 'publish',
    [string]$OutputDir = 'Releases',
    [string]$RepoUrl = 'https://github.com/zubulika/GlowDesk',
    [string]$Tag,
    [string]$ReleaseName,
    [switch]$SkipPublish,
    [switch]$SkipWizard,
    [switch]$DownloadLatest,
    [switch]$Upload,
    [switch]$UploadOnly
)

$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)   # repo root

if ($Version -notmatch '^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$') { throw "Version must be semver2 (got '$Version')" }
if (-not $Tag) { $Tag = "v$Version" }
if (-not $ReleaseName) { $ReleaseName = "GlowDesk $Version" }

function Ensure-Vpk {
    if (Get-Command vpk -ErrorAction SilentlyContinue) { return }
    if (Get-Command dotnet -ErrorAction SilentlyContinue) {
        dotnet tool install -g vpk --version 1.2.161 | Out-Null
        $env:Path = [Environment]::GetEnvironmentVariable('Path', 'User') + ';' + [Environment]::GetEnvironmentVariable('Path', 'Machine')
        return
    }
    throw 'vpk not found and dotnet SDK is unavailable to install it.'
}

function Get-UpdateToken {
    if ($env:GITHUB_TOKEN) { return $env:GITHUB_TOKEN }
    if (Get-Command gh -ErrorAction SilentlyContinue) {
        $t = gh auth token 2>$null
        if ($t) { return $t }
    }
    return $null
}

function Get-ReleaseNotes([string]$Ver) {
    $raw = Get-Content CHANGELOG.md -Raw
    $pattern = "(?ms)^##\s+\[?v?" + [regex]::Escape($Ver) + '\]?(?:\s+-\s+[^\r\n]+)?\s*\r?\n(.*?)(?=^##\s|\z)'
    $m = [regex]::Match($raw, $pattern)
    if ($m.Success -and $m.Groups[1].Value.Trim()) { return $m.Groups[1].Value.Trim() }
    return $raw.Trim()
}

if (-not $UploadOnly) {
    if (-not $SkipPublish) {
        Write-Host "==> Publishing self-contained win-x64 payload to $PackDir"
        dotnet publish src/GlowDesk -c Release -r win-x64 --self-contained true `
            -p:Version=$Version -o $PackDir
        if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }
    }

    Ensure-Vpk

    if ($DownloadLatest) {
        Write-Host "==> Downloading latest GitHub release for delta generation"
        $token = Get-UpdateToken
        $args = @('download', 'github', '--repoUrl', $RepoUrl, '--outputDir', $OutputDir)
        if ($token) { $args += @('--token', $token) }
        & vpk @args
        if ($LASTEXITCODE -ne 0) { Write-Warning 'vpk download failed (first release? continuing without deltas)' }
    }

    $notesFile = Join-Path $env:TEMP "glowdesk-notes-$Version.md"
    Set-Content -Path $notesFile -Value (Get-ReleaseNotes $Version) -Encoding utf8

    Write-Host "==> Packing GlowDesk $Version"
    & vpk pack --packId GlowDesk --packVersion $Version --packDir $PackDir --outputDir $OutputDir `
        --runtime win-x64 --packTitle GlowDesk --packAuthors zubulika --mainExe GlowDesk.exe `
        --icon src/GlowDesk/Assets/icon.ico --shortcuts StartMenuRoot `
        --releaseNotes $notesFile
    if ($LASTEXITCODE -ne 0) { throw 'vpk pack failed' }

    if (-not $SkipWizard) {
        Write-Host '==> Building guided location-selecting installer'
        & (Join-Path $PSScriptRoot 'create-installer.ps1') -Version $Version `
            -SetupPath (Join-Path $OutputDir 'GlowDesk-win-Setup.exe')
        if ($LASTEXITCODE -ne 0) { throw 'Guided installer build failed' }
    }
}

if ($Upload) {
    Ensure-Vpk
    Write-Host "==> Uploading release $Tag to GitHub"
    $token = Get-UpdateToken
    if (-not $token) { throw 'GitHub upload requires GITHUB_TOKEN or an authenticated gh CLI session.' }
    $args = @('upload', 'github', '--repoUrl', $RepoUrl, '--publish',
              '--releaseName', $ReleaseName, '--tag', $Tag, '--token', $token)
    if ($Version -match '-') { $args += '--pre' }
    & vpk @args
    if ($LASTEXITCODE -ne 0) { throw 'vpk upload failed' }

    $wizardInstaller = 'artifacts\installer\GlowDesk-win-Installer.exe'
    if (-not (Test-Path $wizardInstaller)) {
        throw "Guided installer not found at '$wizardInstaller'. Build it before uploading."
    }
    if (-not (Get-Command gh -ErrorAction SilentlyContinue)) {
        throw 'GitHub CLI is required to upload the guided installer asset.'
    }

    $previousGhToken = $env:GH_TOKEN
    try {
        $env:GH_TOKEN = $token
        $repoName = ([System.Uri]$RepoUrl).AbsolutePath.Trim('/')
        & gh release upload $Tag $wizardInstaller --repo $repoName --clobber
        if ($LASTEXITCODE -ne 0) { throw 'Guided installer upload failed' }
    }
    finally {
        if ($null -eq $previousGhToken) { Remove-Item Env:\GH_TOKEN -ErrorAction SilentlyContinue }
        else { $env:GH_TOKEN = $previousGhToken }
    }
}

Get-ChildItem $OutputDir -File -ErrorAction SilentlyContinue |
    Sort-Object Name | Format-Table Name, @{n = 'SizeMB'; e = { [math]::Round($_.Length / 1MB, 2) } }
