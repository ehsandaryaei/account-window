# Changelog

## 0.1.7 — regular release

- Show the installed version without a preview label in the Windows footer.
- Offer only regular GitHub releases through the in-app update check.

## 0.1.6 — update checks and chat archive

- Check GitHub Releases from Windows, macOS, and Linux and offer a direct download and release notes when a newer compatible package is available.
- Target .NET Framework 4.8 in the Windows executable so update checks use the system TLS defaults.
- Open official ChatGPT archive ZIPs, search and preview chats locally, and save selected conversations as JSON for use in another account.

## 0.1.5 — portable desktop preview

- Package experimental macOS and Linux builds with Python and Tk included.
- Render the Windows account menu with a visible options button, legible dark styling, and Persian text alignment.
- Remove accounts from AccountWindow while preserving profile files, sign-in, and open windows.

## 0.1.4 — live profiles across native app updates

- Activate existing profile windows across Windows Store package version changes.
- Reopen hidden windows through their running app version; use the current registered app for new sessions.
- Prefer the current installation even while an older complete package remains on disk.
- Keep exact profile matching, package-family validation, identity pins and duplicate-process protection. No profile migration, history edits or forced process shutdown.

## 0.1.3 — reopen closed windows through ChatGPT/Codex

- Forward reopening to the existing native instance when its window is hidden after closing.
- Wait for a visible window before activating it. Keep direct Windows restoration for visible minimized windows.

## 0.1.2 — Windows app discovery

- Rediscover the registered ChatGPT/Codex app when a Windows update invalidates its saved installation path.
- Check the full app layout at startup and when opening an account or checking its identity.

## 0.1.1 — workspace identity fix

- Accept a changed native workspace when both saved tokens identify the same user and the access token confirms the selected workspace.
- Preserve the existing account pin and show when the selected workspace differs from the identity token's workspace.
- Continue blocking inconsistent users or unconfirmed workspaces.

## 0.1.0 — preview

- Independent C# Windows desktop application; no unofficial launcher or PowerShell runtime dependency.
- Exact per-profile native window matching and checked foreground activation.
- Restore hidden and minimized windows while preserving other accounts.
- Read-only reference import, separate new profiles, expected identity pins and native-backend identity checks.
- English/Persian UI, profile rename, tray access and redacted diagnostics.
- Portable package, local regression/adapter tests and Windows CI.

Known limitations and actual validation scope are recorded in `docs/acceptance.md`.
