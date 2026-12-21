# GlowDesk
Use C# 12, .NET 8 WinForms x64 and framework APIs only. Keep runtime offline.
Brightness only via dxva2 VCP 0x10. Never use WMI. Serialize on one worker,
reopen physical handles per operation and release in finally. Preserve writes
after failed reads. Only touch GlowDesk under HKCU Run for startup.
Run build, xUnit pure logic tests and single-file publish. Report hardware
checks as UNVERIFIED until confirmed. Commit small changes locally.
Releases: tag v<semver> triggers release.yml (Velopack/vpk, GitHub Releases,
optional SignPath). packId=GlowDesk installs to %LocalAppData%\GlowDesk; user
data stays in %AppData%\GlowDesk. See docs/releasing.md.
