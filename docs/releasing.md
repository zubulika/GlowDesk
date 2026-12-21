# Releasing GlowDesk

GlowDesk ships via **Velopack** (delta auto-updates) with releases hosted on
**GitHub Releases**. The app checks `https://github.com/zubulika/GlowDesk`
through Velopack's `GithubSource`, downloads `releases.win.json` plus the
smallest applicable package, and applies it on the next start (or via
"Restart to update" in the tray menu).

## Versioning

- Versions are **semver2** (`0.1.0`, `1.2.3-rc.1`). Velopack rejects 4-part
  versions.
- The source of truth is the **git tag** `v<X.Y.Z>`. CI passes it to
  `dotnet publish -p:Version=` and `vpk pack --packVersion`.
- `src/GlowDesk/GlowDesk.csproj` carries `<Version>` as the local-dev
  fallback; keep it roughly in sync but tags win for releases.
- Add a `## X.Y.Z` section to `CHANGELOG.md` before tagging — it becomes the
  GitHub release notes via `build/release.ps1`.

## Release workflow (tag-only)

`.github/workflows/release.yml` runs only when a `v*` tag is pushed; ordinary
branch pushes, pull requests, and manual dispatch do not start GitHub Actions.
Before publishing it audits direct and transitive NuGet dependencies (and
fails on audit-source errors or known vulnerabilities), builds and tests the
solution, verifies the single-file publish, then packages and publishes the
Velopack release. The workflow passes its scoped `GITHUB_TOKEN` to Velopack;
SemVer prereleases are uploaded with GitHub's prerelease flag.

## Cutting a release

```powershell
# 1. Update CHANGELOG.md (## X.Y.Z section), commit, and push the commit.
# 2. Tag and push only when ready to publish:
git tag v0.2.0
git push origin v0.2.0
# 3. Watch the Release workflow. To package locally without triggering CI:
./build/release.ps1 -Version 0.2.0 -DownloadLatest -Upload
```

`build/release.ps1` mirrors the workflow: publishes the self-contained
win-x64 payload, downloads the previous GitHub release so `vpk` can build a
delta, packs, and optionally uploads. Use `-UploadOnly` to re-upload an
already-packed `Releases/` directory. Uploading locally requires `GITHUB_TOKEN`
or an authenticated `gh` CLI session.

## What a release produces

In `Releases/` (uploaded to the GitHub release by `vpk upload github`):

| Asset | Purpose |
| --- | --- |
| `GlowDesk-X.Y.Z-full.nupkg` | Full update package (~69 MB). |
| `GlowDesk-X.Y.Z-delta.nupkg` | Binary delta vs previous release (~0.2 MB for small changes). Optional but downloaded by updaters when applicable. |
| `GlowDesk-win-Setup.exe` | Installer (per-user, no admin). Start-menu shortcut only. |
| `GlowDesk-win-Portable.zip` | Portable bundle; run `GlowDesk.exe` inside, self-updates in place. |
| `releases.win.json` | Update feed read by `UpdateManager`. |
| `RELEASES`, `assets.win.json` | Velopack bookkeeping files. |

Users on older versions automatically receive delta chains
(`X.Y.Z-delta` packages are applied in order, falling back to `full` when
deltas are missing, too large, or more than 10 are needed).

## Code signing (SignPath Foundation — free for OSS)

Unsigned releases trigger SmartScreen warnings. SignPath Foundation provides
free Authenticode certificates for approved open-source projects.

One-time setup (requires a GitHub org owner):

1. Apply at <https://signpath.io> (SignPath Foundation / open source).
2. In the SignPath UI: create an organization, a project (e.g. slug
   `glowdesk`), link **Trusted Build System → GitHub.com** for
   `zubulika/GlowDesk`, install the SignPath GitHub App.
3. Add the two artifact configurations from `.signpath/artifact-configurations/`
   (`glowdesk-app`, `glowdesk-installer`) and a signing policy (slug e.g.
   `release-signing`).
4. Add GitHub repo secrets/variables:
   - secret `SIGNPATH_API_TOKEN`
   - variables `SIGNPATH_ORGANIZATION_ID`, `SIGNPATH_PROJECT_SLUG`,
     `SIGNPATH_SIGNING_POLICY_SLUG`
   - optional variable `SIGNPATH_SIGNING_REQUIRED=true` to fail releases
     instead of shipping unsigned once configured.

When configured, `release.yml` signs `GlowDesk.exe` **before** `vpk pack`
(so nupkgs carry the signed binary) and `GlowDesk-win-Setup.exe` **after**
pack but **before** upload. Until then releases ship unsigned.

## Layout notes

- `packId` is `GlowDesk` → installed apps live in
  `%LocalAppData%\GlowDesk\`; user settings/state/logs live in
  `%AppData%\GlowDesk\` (kept separate on purpose).
- Update checks run silently at startup when `checkForUpdates` is true in
  `%AppData%\GlowDesk\settings.json`, and on demand from the tray menu.
- Downloaded-but-unapplied updates auto-apply on next launch
  (`VelopackApp` default); "Restart to update" applies immediately.
