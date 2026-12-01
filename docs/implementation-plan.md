# AccountWindow Implementation Plan

**Goal:** Deliver an independent Windows switcher whose success is verified against the actual foreground window.
**Architecture:** A testable policy core, a Windows adapter, native-app identity reader and WinForms dashboard. Runtime settings live in LocalApplicationData.
**Tech stack:** C# / .NET Framework 4.8, built-in Windows APIs, no NuGet dependencies.
**Spec:** design.md (user approved independent windows and standalone implementation).

## Global constraints

Preserve all profile folders. No history merge, process termination, credential export, unofficial binary reuse, PowerShell runtime, or forced Windows focus-policy changes. Inline implementation per user preference; self-review rather than subagents.

## Review focus

- Path prefixes and quoted arguments must not match another profile.
- Denied activation must not report success.
- A cached identity mismatch must stop launch.
- Repeated clicks must reuse a matching window.
- Diagnostics and release archives must not contain account data.

## Tasks

1. Core and regression tests (`src/Core.cs`, `tests/CoreTests.cs`): exact argument matching, environment isolation, identity pins, verified activation and duplicate guards. First run missing-behavior stubs RED, implement, run full suite GREEN.
2. Windows adapter (`src/WindowsRuntime.cs`, `src/IdentityReader.cs`): discover native executable, import references, direct isolated launch, window enumeration and checked activation, read-only isolated backend identity check. Test fake window/process failure cases in core; live verification with existing profiles.
3. Dashboard (`src/MainForm.cs`, `src/Program.cs`): responsive profile cards, one-click switch, explicit status, add/import/check identity, local redacted diagnostic export. Use distinct fake accounts for demo.
4. Release (`build.ps1`, `test.ps1`, `.github/workflows/build.yml`, README, LICENSE): reproducible portable artifact, self-review, privacy scan, clean Git history, prepare GitHub draft release.

## Progress / rulings

- Existing helper unconditionally reported success after discarding SetForegroundWindow's result. Its hidden child launcher also separated the operation from the actual user click. New app activates on its own UI thread and checks the resulting foreground handle/PID.
- Existing app private roots remain in place. Import stores references only; no auth token is copied into settings.
- New repository is already isolated from all user profile data. Use a feature branch; no extra worktree needed.
- Task 1 complete: initial missing-behavior checks failed, then all 16 core checks passed. Hidden-tray restoration subsequently reproduced as a failing regression and was fixed; 19 core checks now pass.
- Task 2 complete: 9 adapter/storage checks passed. Hidden personal/work windows were recovered and actual account identities were observed in the native Account settings.
- Task 3 complete: Persian dashboard, independent switch buttons, saved/backend identity distinction, tray, profile labels, redacted reports and safe demo. Live foreground checks succeeded for both original account processes.
- Task 4 complete: self-review and 28 local checks passed; the exact release-file allowlist, checksum, source/history privacy scan and installed binary were verified. Source is in a private GitHub repository; v0.1.0 is a draft prerelease with the ZIP/checksum uploaded. Hosted CI remains a disclosed permission limitation, with a prepared template included.
- Release ruling: current GitHub OAuth access rejects workflow files. Keep the ready workflow at `ci/windows-build.yml`, publish only the generated source and package to a private repository/draft release, and disclose that hosted CI is not enabled. Do not silently expand account permissions or claim a remote CI pass.
