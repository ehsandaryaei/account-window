# Security policy

This is an early Windows-only preview. Report security issues privately through GitHub's private vulnerability reporting if enabled; otherwise contact the repository owner privately without including credentials. Never submit live tokens or profile archives in public issues.

## Boundaries

- No changes to native executable files, Windows focus policy, endpoint protection or account passwords.
- No automatic merge, deletion, forced process termination or credential upload.
- Only a short-lived identity-check subprocess created by AccountWindow may be terminated if it does not exit.
- Local identity pins are consistency checks, not cryptographic proof of a server-validated session.
- Local profiles share the current Windows user's filesystem access. They are not separate OS users or sandboxes.
- Choose the genuine installed native application. Compatibility markers do not replace publisher/signature verification.

Source, builds and checksums are provided for review. The preview binary is unsigned. Do not disable protective software to run it. A native-client update should be revalidated against account separation and window recovery before broader use.
