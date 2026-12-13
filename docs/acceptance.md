# Preview acceptance — 2026-12-01

## Environment and scope

One Windows x64 machine; installed native package `OpenAI.Codex_26.1120.6357.0_x64`; two pre-existing independent profile roots. No real account identifiers, emails, profile paths or raw logs are included in this record.

## Reproduced defects in the previous helper

1. `SetForegroundWindow`'s return value was discarded and success printed unconditionally. Regression tests now reject denied activation, a different foreground HWND and a zero HWND.
2. Both native processes survived with hidden windows, so `Process.MainWindowHandle` was zero. Selecting either account did not recover its window. The independent implementation now enumerates windows belonging to the exact matched process, including hidden windows, restores them and verifies the foreground. If the native app has destroyed its window while retaining the tray session, startup is forwarded to the existing native instance using the same profile directory.
3. Profile selection formerly used a command-line substring, permitting path-prefix confusion. Exact parsed argument matching replaces it.

## Observed desktop acceptance

- Both existing accounts were imported by reference; profile folders were not moved or merged.
- The personal account's previously hidden window was recovered by one click. The controller displayed verified foreground success, and native Account settings showed the expected personal identity and Plus plan.
- The work account's previously hidden window was recovered by one click. Verified foreground success and the expected work identity / Business plan were observed in native Account settings.
- Further personal-account selection reused its original main process. A minimized-window recovery test also reported verified foreground success.
- Local redacted audit evidence recorded four successful foreground verifications across two original target process IDs, with no replacement main process observed. The earlier interrupted reproduction attempt is not counted as success.
- The UI's independent native-backend identity check returned a match for the personal account without refreshing or exporting tokens.
- Persian interface was inspected and adjusted to remove toolbar scrollbars and clipped heading text.

## Automated checks

`test.ps1`: 19 policy regression checks and 9 Windows adapter/storage checks. Covered behavior includes focus denial, wrong foreground, hidden/minimized restoration, exact quoted paths, path prefixes, renderer exclusion, duplicate startup arguments, duplicate processes, identity pins, environment isolation, native process startup routing, signed-out state, inconsistent identity fields, preserved history overrides, settings without tokens and verified recovery copies.

## Limits

No second Windows machine, native-client upgrade, fresh real-account sign-in, enterprise SSO flow or signed-installer acceptance has been performed. The identity RPC is a local native-backend check, not an independent online account validation. Existing histories with missing rollout files are outside this release's migration scope; no repair or reassignment was attempted. This is a portable unsigned preview, not a general compatibility claim.

This record covers the local preview. The [Windows build workflow](../.github/workflows/build.yml) now runs tests and packaging on GitHub Actions for the current branch.

## 0.1.4 update acceptance — 2026-12-13

- 21 policy checks and 13 Windows adapter checks passed; portable x64 package built.
- Live test used an existing personal window under package 26.1201.5006.0 alongside a work window under 26.1209.5187.0. Both original main processes were reused, with visible window handles and Created=false. The hidden personal window reopened via its running version despite the old package backend having been removed.
- SHA-256 of both profiles' login and configuration files was unchanged before/after this check. No profile/history file was edited, copied or migrated by the test. Active native clients may write their own normal session state.
- No forced native shutdown or real-account fresh launch was tested; the current-version selection and isolated launch routing were verified with fixtures. Foreground activation still follows Windows policy.
