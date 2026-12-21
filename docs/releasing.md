# Releasing GlowDesk

GlowDesk ships via **Velopack** (delta auto-updates) with releases hosted on
**GitHub Releases**. The app checks `https://github.com/zubulika/GlowDesk`
through Velopack's `GithubSource`; its GitHub release-list metadata request is
proxied by `https://glowdesk.lmlogics.com/api/github-releases`. Velopack still
downloads `releases.win.json` and the smallest applicable package directly
from public GitHub release assets, then applies it on the next start (or via
"Restart to update" in the tray menu).

The Vercel function in `website/api/github-releases.js` reads the GitHub token
from the server-only `GITHUB_TOKEN` environment variable. Configure it for the
`glowdesk-website` Production environment as a fine-grained token restricted
to `zubulika/GlowDesk` with read-only Contents access, then redeploy. Never put
the token in the app, website files, or Git repository. The function only
proxies the fixed public release-list endpoint and caches successful metadata
for 60 seconds; GitHub's authenticated API quota is shared by this token and
is generally 5,000 requests per hour, not unlimited.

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
solution, verifies the single-file publish, packages the Velopack release,
builds the location-selecting Inno Setup installer, then publishes the
Velopack feed and attaches the guided installer to the GitHub release. The
workflow installs pinned Inno Setup 6.7.1 and passes its scoped `GITHUB_TOKEN`
to the publishing tools; SemVer prereleases are uploaded with GitHub's
prerelease flag.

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
delta, packs, builds the guided installer with Inno Setup 6, and optionally
uploads. `-UploadOnly` re-uploads an already-packed `Releases/` directory and
the previously built `artifacts/installer/GlowDesk-win-Installer.exe`.
Uploading locally requires `GITHUB_TOKEN` or an authenticated `gh` CLI session.

## What a release produces

In `Releases/` (uploaded to the GitHub release by `vpk upload github`):

| Asset | Purpose |
| --- | --- |
| `GlowDesk-X.Y.Z-full.nupkg` | Full update package (~69 MB). |
| `GlowDesk-X.Y.Z-delta.nupkg` | Binary delta vs previous release (~0.2 MB for small changes). Optional but downloaded by updaters when applicable. |
| `GlowDesk-win-Installer.exe` | Guided Inno Setup installer; users can choose a writable install location. Per-user, so elevation is not normally required. |
| `GlowDesk-win-Setup.exe` | Velopack one-click installer (per-user, no admin). Start-menu shortcut only; does not show a location picker. |
| `GlowDesk-win-Portable.zip` | Portable bundle; run `GlowDesk.exe` inside, self-updates in place. |
| `releases.win.json` | Update feed read by `UpdateManager`. |
| `RELEASES`, `assets.win.json` | Velopack bookkeeping files. |

The website's primary download links to `GlowDesk-win-Installer.exe`. The
guided installer invokes Velopack's setup with the selected directory; both
installer options use the same package identity and update feed. Updates
continue in the chosen install directory.

To move an existing installation to another drive, uninstall GlowDesk from
Windows Settings → Apps first, then run the guided installer and choose the
new location. User settings and state remain in `%AppData%\GlowDesk\`.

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
3. Add the `glowdesk-app`, `glowdesk-installer`, and
   `glowdesk-wizard-installer` artifact configurations from
   `.signpath/artifact-configurations/`, plus a signing policy (slug e.g.
   `release-signing`). If SignPath is already configured, update the existing
   `glowdesk-installer` configuration with the checked-in definition and add
   the new `glowdesk-wizard-installer` configuration.
4. Add GitHub repo secrets/variables:
   - secret `SIGNPATH_API_TOKEN`
   - variables `SIGNPATH_ORGANIZATION_ID`, `SIGNPATH_PROJECT_SLUG`,
     `SIGNPATH_SIGNING_POLICY_SLUG`
   - optional variable `SIGNPATH_SIGNING_REQUIRED=true` to fail releases
     instead of shipping unsigned once configured.

When configured, `release.yml` signs `GlowDesk.exe` **before** `vpk pack`
(so nupkgs carry the signed binary), the Velopack setup **before** embedding
it, and the guided installer **before** upload. Until then releases ship
unsigned.

## Layout notes

- `packId` is `GlowDesk` → the default install directory is
  `%LocalAppData%\GlowDesk\`; the guided installer lets users select another
  writable folder. User settings/state/logs live in
  `%AppData%\GlowDesk\` (kept separate on purpose).
- Update checks run silently at startup when `checkForUpdates` is true in
  `%AppData%\GlowDesk\settings.json`, and on demand from the tray menu.
- Downloaded-but-unapplied updates auto-apply on next launch
  (`VelopackApp` default); "Restart to update" applies immediately.
