# AccountWindow — approved product design

Windows account launcher with one independent native-app window per account and one-click switching. Build independently; do not load, redistribute or modify the unofficial launcher. Preserve all existing profile directories, history, attachments and rollout files. Share only explicitly chosen filesystem workspaces.

## Architecture

C# / Windows Forms on .NET Framework 4.8; no PowerShell or third-party runtime dependency. A local configuration stores profile folder references and expected identity; credentials remain in each native profile. Read-only import from the old picker is optional. New accounts use new private folders and the native app's own login screen.

The foreground UI directly restores and activates the selected window. Success requires matching the actual foreground window and process. A denied request is a visible failure, never success. Match an exact parsed `--user-data-dir` argument and executable, not a path substring. Do not terminate other windows, merge databases, disable protections, simulate Alt keypresses, attach input queues, or alter Windows focus policy.

Saved identity and live isolated-backend identity are distinct statuses. A mismatch blocks launch/activation. Never describe a decoded cached token as proof of a server-verified session. Native desktop acceptance is checked manually in Account settings for the two real accounts.

## UI

Dark, resizable desktop dashboard; profile cards show label, email, saved identity status, running state and Open / Switch action. Add / import profiles, check identity, choose installed native executable, local redacted diagnostics. English default with Persian option. Local settings stay outside the source tree. No passwords, telemetry or credentials in logs or source.

## Alternatives

Patching the unofficial binary was rejected because ownership, licensing and version coupling are unsuitable for redistribution. Script shortcuts were rejected as the primary product because hidden-process focus and errors were unreliable. Separate windows were chosen by the user over logging out and replacing the account in a single window.

## Release scope

Portable Windows x64 preview with reproducible build/test scripts, CI, MIT license, privacy/security notes and known limitations. Prepare a GitHub repository and a draft release; do not publish personal settings, profile directories, tokens, backups or screenshots with real identities. Code signing and native-client upgrades require separate validation; do not claim universal compatibility.

## Acceptance

Repeated Work → Personal → Work clicks select the correct existing windows without duplicates; actual Account settings identify different accounts. Minimized windows restore. A denied focus request, duplicate matching process, incorrect account, missing native client or unsupported layout yields a useful visible status. Tests cover these failure paths and environment isolation.
