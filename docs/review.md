# Pre-release self-review

Review performed inline in accordance with the owner's preference; no external reviewer or subagent received private profile data.

## Findings addressed

- Foreground API denial previously became unconditional success. The result and actual foreground root/PID are now checked.
- Hidden tray windows were invisible to MainWindowHandle. Exact-owner window enumeration and explicit restoration cover them; no input-queue or focus-policy workaround is used.
- Substring profile matching could select a different root. Parsed exact canonical paths and renderer/duplicate-argument exclusions replace it.
- A different native executable using the same profile is now a blocking conflict rather than an invitation to start another version against the same directory.
- A pinned identity mismatch blocks before native launch. Cached identity and isolated backend identity are labeled separately.
- Recovery snapshots stay outside the source tree with restricted ACLs and verified contents. Snapshot identifiers cannot traverse directories.
- Rendering refresh now disposes obsolete card controls. Tray entries refresh when profiles change.
- Personal settings, backups, native files and logs are excluded from release packaging and source control. Commit authors use a GitHub noreply address.

## Remaining boundaries

The portable preview is unsigned, does not migrate histories, and is validated on one native version and one Windows machine. Fresh login/SSO, native upgrades and new-machine acceptance are explicitly unverified. A new platform or native startup-contract change must be tested before broad compatibility claims. See acceptance.md for executed checks.
