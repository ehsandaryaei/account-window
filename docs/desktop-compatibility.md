# macOS and Linux desktop compatibility

On macOS, a [report in the Codex repository](https://github.com/openai/codex/issues/67064) describes two independently signed-in instances of the official app staying open with separate profile directories. It also reports cross-instance routing of Computer Use helpers. This is a report from another environment.

On Linux, a [report against the official desktop package](https://github.com/openai/codex/issues/48417) describes launching with separate data directories. It does not establish that two different accounts can remain signed in simultaneously. The [official Linux guide](https://learn.chatgpt.com/docs/linux/linux-app) documents XWayland as the default in a Wayland session when XWayland is available, and lists focus limitations for native Wayland.

## Run AccountWindow

Download the package for your operating system and CPU from [GitHub Releases](https://github.com/ehsandaryaei/account-window/releases). Both packages include Python and Tk.

- **macOS:** Extract the ZIP and open `AccountWindow.app`. Choose the arm64 package for Apple silicon or the x64 package for Intel. Packages built by the Desktop packages workflow use ad hoc signing and lack an Apple notarization ticket. Releases produced by the **Notarized macOS release** workflow carry an Apple notarization ticket.
- **Linux:** Extract the entire `.tar.gz` and run the `AccountWindow` executable inside the extracted folder. Keep the adjacent `_internal` directory. Install `wmctrl` and `xprop` (`x11-utils` on Debian or Ubuntu). Window switching needs X11 or XWayland with an EWMH window manager.

Both platforms need the [official ChatGPT desktop app](https://chatgpt.com/download/). Running directly from source requires Python 3.10 or later with Tk.

```sh
python3 unix/account_window.py
```

AccountWindow looks for `/Applications/ChatGPT.app` on macOS and `/usr/lib/chatgpt/ChatGPT` on Linux. Use **Choose ChatGPT** for another location. On Linux, provide the actual executable next to the `resources` directory. On macOS, allow AccountWindow to control System Events under Accessibility and Automation when macOS asks for permission. Add the first profile and finish sign-in before adding the second.

Each profile gets its own Codex home, SQLite directory and desktop data directory. **Check identity** compares saved sign-in to the bundled backend and can bind the verified account to the profile. A fresh launch saves a private login recovery copy if a login file exists. **Remove** updates the list while keeping profile files and open windows. Settings and profiles are under `~/Library/Application Support/AccountWindow` on macOS and `$XDG_DATA_HOME/AccountWindow` on Linux (`~/.local/share/AccountWindow` by default).

**Open / Switch** selects the native app by its exact profile argument and executable. Success requires foreground verification. If the running process has no accessible window, restore it in the native app or quit that instance and open its profile again. Native Wayland switching, the Windows tray menu and the legacy Windows importer are unavailable on these platforms.

## Run the two-account check

Open a terminal in a graphical macOS or Linux session with Python 3 and the official ChatGPT desktop app installed. Use two test accounts that can sign in to the app.

```sh
python3 tests/desktop_profile_probe.py
```

Use `--app` if the installation is outside `/Applications/ChatGPT.app` on macOS or `chatgpt` is outside `PATH` on Linux. On Linux, record the desktop environment and session type (`XDG_SESSION_TYPE`). On both platforms, record the official app version.

1. The probe opens a fresh profile A. Sign in to account A in that window. Leave it open and press Enter in the terminal.
2. Verify that profile B opens a second window and starts signed out. Sign in to a different account in B and check the account in each window through the native account menu.
3. Use the operating system's window switcher to bring A, then B, then A to the front. After each switch, check the displayed account and that both original windows are still open. On macOS, use the Window menu or Mission Control if the app instances are grouped by name. On Linux, record whether the app windows are XWayland or native Wayland.
4. If B changes A's login, the sign-in callback lands in the other window, the second window never opens, or the windows cannot be switched independently, record the first failing step. Reports need only versions, session type and pass/fail results. The temporary profile directories contain login data and local history after sign-in.

The probe checks independent launches and manual switching. Repeat the test from AccountWindow by selecting A, B and A using **Open / Switch**. Confirm the foreground account after each click. Minimize each window and verify that AccountWindow restores it without creating a duplicate. Repeat after an official app update while keeping both accounts open, then quit one account and check its next launch. Record any sign-in callback or deep link that opens in the other profile.

Automated coverage can run on Windows, macOS or Linux with `python3 -m unittest discover -s tests -p test_desktop_preview.py`. The real two-account desktop checks on macOS and Linux are pending.

## Build a package

On the target OS and architecture, use a Python environment with Tk, install `unix/build-requirements.txt`, and run `bash unix/package.sh`. The build reads the default version from `VERSION` and writes the archive under `dist`. GitHub Actions builds macOS and Linux packages on native x64 and arm64 runners and runs a graphical smoke test on Linux.

### Publish a notarized macOS release

Configure these secrets in the GitHub Actions environment `macos-release`, which accepts deployments from `main`:

| Secret | Value |
| --- | --- |
| `MACOS_CERTIFICATE_P12_BASE64` | Developer ID Application certificate and its private key exported as a password-protected PKCS#12 file, encoded as single-line Base64 |
| `MACOS_CERTIFICATE_PASSWORD` | Password for the PKCS#12 file |
| `APPLE_NOTARY_KEY_P8_BASE64` | App Store Connect team API private key (`.p8`), encoded as single-line Base64 |
| `APPLE_NOTARY_KEY_ID` | Key ID for the App Store Connect team API key |
| `APPLE_NOTARY_ISSUER_ID` | Issuer ID for the App Store Connect team API key |

Run **Notarized macOS release** from `main` with the desired version. Enable **Publish** to create a regular macOS-only GitHub release without marking it as Latest. Each macOS runner signs the app using a temporary keychain, submits the ZIP to Apple, staples the accepted ticket to the app, and tests Gatekeeper on a fresh extraction of the final ZIP. The publishing job requires both macOS architectures to pass. See [Apple's distribution documentation](https://developer.apple.com/documentation/security/notarizing-macos-software-before-distribution).
