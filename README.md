# AccountWindow

**One account, one independent window. Switch with one click.**

[راهنمای فارسی](README.fa.md)

## Download v0.1.7

| Platform | Direct download |
| --- | --- |
| Windows | [x64 ZIP](https://github.com/ehsandaryaei/account-window/releases/download/v0.1.7/AccountWindow-0.1.7-windows-x64.zip) |
| macOS | [Apple silicon ZIP](https://github.com/ehsandaryaei/account-window/releases/download/v0.1.7/AccountWindow-0.1.7-macos-arm64.zip) · [Intel ZIP](https://github.com/ehsandaryaei/account-window/releases/download/v0.1.7/AccountWindow-0.1.7-macos-x64.zip) · [Installation guide](#install-on-macos) |
| Linux | [x64 TAR.GZ](https://github.com/ehsandaryaei/account-window/releases/download/v0.1.7/AccountWindow-0.1.7-linux-x64.tar.gz) · [ARM64 TAR.GZ](https://github.com/ehsandaryaei/account-window/releases/download/v0.1.7/AccountWindow-0.1.7-linux-arm64.tar.gz) |

### Install on macOS

1. Install the [official ChatGPT app for Mac](https://chatgpt.com/download/). AccountWindow bundles Python and Tk.
2. Choose **Apple silicon (ARM64)** for an M1 MacBook Air (2020) or any other Apple silicon Mac. Choose **Intel (x64)** for an Intel Mac. Check **Apple menu → About This Mac** if you are unsure.
3. Extract the ZIP in Finder, move `AccountWindow.app` to **Applications**, and open it from there.
4. If macOS says **Apple could not verify**, the downloaded package has no Apple notarization ticket. Run `shasum -a 256` with the path to the downloaded ZIP and compare the result with the [release checksums](https://github.com/ehsandaryaei/account-window/releases/download/v0.1.7/SHA256SUMS-0.1.7.txt). If the hash matches and you trust the file, dismiss the alert with **Done**, open **System Settings → Privacy & Security**, and choose **Open Anyway** for AccountWindow. Confirm with **Open**. [Apple’s Gatekeeper instructions](https://support.apple.com/en-us/102445)

   ![macOS warning saying “AccountWindow” Not Opened, with the Done button at the bottom](assets/macos-gatekeeper-warning.png)

5. To switch windows, enable **AccountWindow** in **System Settings → Privacy & Security → Accessibility**. Choose **Allow** when AccountWindow asks to control **System Events**. If you previously denied the request, review it under **Privacy & Security → Automation**. [Accessibility settings](https://support.apple.com/en-us/guide/mac-help/mh43185/mac) · [Automation settings](https://support.apple.com/en-us/guide/mac-help/mchl108e1718/mac)
6. Add your first account in AccountWindow and finish signing in from the ChatGPT window. Then add the second account and use **Open / Switch** to switch between them. If AccountWindow cannot find ChatGPT, use **Choose ChatGPT** to select `ChatGPT.app`.

![Dark account options menu in AccountWindow with a demo profile](assets/preview.png)

A small desktop launcher for the installed native ChatGPT/Codex app. AccountWindow restores and activates the window belonging to the selected local profile while leaving other accounts open. English and Persian interfaces are included. See the compatibility guide below for macOS and Linux verification status.

Independent, unofficial software. Not affiliated with or endorsed by OpenAI. No vendor executable, decompiled source or unofficial launcher dependency is distributed here.

## Why this exists

AccountWindow restores minimized windows and asks ChatGPT/Codex to reopen windows hidden after closing. It matches the exact profile startup argument and verifies the foreground window and process before reporting success.

## Use the Windows portable package

1. Install the native Windows app from its official source.
2. Extract **all** files from the Windows x64 release ZIP into one folder.
3. Open `AccountWindow.exe`.
4. Choose **Add account** to create a fresh independent local profile and finish sign-in in the native app. AccountWindow never asks for your password.
5. Or choose **Import existing** to reference profiles from OpenAI Profiles' `NativeCompanyProfiles` directory. Import does not move or merge their data.
6. Select **Open account** or **Switch to account**. Use **Check identity** to compare the saved login with the native backend's account response. A cached identity is explicitly labeled as saved identity.

Use the language selector for فارسی. The tray menu can reopen the switcher or select an existing account. Use the profile's **⋯** menu to rename it or choose **Remove from list**. Removing a profile keeps its files, sign-in, chat history and any open window.

## Requirements / compatibility

Download the executable package for your platform from [GitHub Releases](https://github.com/ehsandaryaei/account-window/releases). The [macOS and Linux setup guide](docs/desktop-compatibility.md) covers installation and the two-account test.

Starting with 0.1.6, AccountWindow checks GitHub Releases at startup and shows an in-app notice when a newer package is available for your device. To check again, choose **Tools → Check for updates** on Windows or **Check for updates** on macOS and Linux. **Download** opens the matching package in your browser. Close AccountWindow before opening the new package. Your existing account settings are used by the new copy.

- Windows 10/11 x64 with .NET Framework 4.8.
- The native app must expose its independent Electron user-data startup option and contain `resources/codex.exe`.
- Initial live acceptance was performed with native package `OpenAI.Codex_26.1120.6357.0_x64` on one Windows machine, using separate personal and work accounts. Other versions and machines still need acceptance testing.
- Existing `sqlite_home` overrides and a profile running under another native executable version are blocked for review; files are left untouched.
- The Windows package is portable and not code-signed. The checksum verifies file integrity, not publisher identity. Respect Windows and organization security policies.

## Prepare exported chats for another account

1. Sign in to the source account on ChatGPT and choose **Settings → Data controls → Export data**. Confirm the request and download the ZIP when it is ready. [ChatGPT export guide](https://help.openai.com/en/articles/7260999-exporting-your-chatgpt-history-and-data)
2. In AccountWindow, open **Chat archive** from **Tools** on Windows or the toolbar on macOS and Linux. Choose the ZIP, search titles or conversation text, and preview the chats. To select all chats, clear the search and choose **Select shown**.
3. Choose **Save selected chats**. Attach the JSON to a new conversation in the destination account to use the chats as reference. [ChatGPT conversation transfer guide](https://help.openai.com/en/articles/9106926-transfer-exported-conversations-between-chatgpt-accounts)

## Data and recovery

Runtime state is stored in `%LOCALAPPDATA%\AccountWindow`, outside the installation and repository:

- `settings.json`: profile folder references, labels and expected account identity; no tokens.
- `Profiles`: new native profiles, each with separate `codex` and `desktop` directories.
- `Backups`: verified login/config recovery copies made before a fresh native launch; restricted to the current Windows user and SYSTEM.
- `activity.jsonl`: rotated, redacted switch events containing stages, result codes, opaque profile IDs and PIDs. No emails, tokens, paths or chat contents.

Login/config snapshots are **not full history backups**. Preserve original profile folders and maintain your own complete backups: databases can refer to attachments and rollout files in those folders. AccountWindow does not migrate, merge, delete or reassign histories.

Profiles under the same Windows user are logical app separation, not a filesystem security boundary. Shared project folders should contain only files permitted for both accounts. Organization policies still apply.

## Build and test

No NuGet dependencies or separate .NET SDK are required. On Windows:

```powershell
./test.ps1
./build.ps1
./build.ps1 -Package
```

The framework C# compiler builds `bin/AccountWindow.exe`. Packaging creates a portable ZIP and `SHA256SUMS.txt` under `dist`.

[Desktop packages](.github/workflows/build.yml) builds and uploads the Windows, macOS and Linux packages on GitHub Actions. It also supports manual runs.

For safe UI review, run `bin/AccountWindow.exe --demo`. Demo uses synthetic example identities and cannot launch or inspect real accounts. `--fa` selects Persian. `--import-existing` requests initial reference import.

## Verification

Automated coverage includes denied focus, mismatched foreground handles, hidden/minimized restoration policy, exact quoted paths, path-prefix confusion, duplicate main processes, identity mismatches, inherited account environment variables, native launch routing and settings/recovery handling.

Live acceptance covers switching between two real account windows, identifying each account in native Account settings, and recovering hidden and minimized windows without duplicating their main processes. See [the acceptance record](docs/acceptance.md) for the actual evidence and limits.

The native identity check uses a short-lived isolated `app-server` process with `account/read` and `refreshToken=false`. It proves the account reported by that backend; it is not an independent network validation of subscription status or token validity.

## Reporting issues

Export **Tools → Diagnostics** and attach that report. Include Windows/native-app versions and the steps that failed. Do not upload native profile folders, `auth.json`, tokens, session databases or raw logs. See [PRIVACY.md](PRIVACY.md) and [SECURITY.md](SECURITY.md).

## Windows focus policy

Windows can legitimately deny foreground changes. AccountWindow honors that restriction and reports the failure instead of claiming success. It does not simulate Alt, attach thread input queues, change registry focus settings or close other tasks. Implementation follows [Microsoft's SetForegroundWindow contract](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setforegroundwindow).

## License

MIT. OpenAI and its product names remain their respective owners' trademarks.

## Native app updates

After an update, existing account windows are reused even if they still run the previous Windows Store package. Hidden windows reopen through their own running version. After you fully quit that account, its next launch uses the currently registered app. AccountWindow does not force accounts to quit or migrate their profile data. If Windows has removed the old executable or its desktop resources, finish and quit that account manually before reopening it.
