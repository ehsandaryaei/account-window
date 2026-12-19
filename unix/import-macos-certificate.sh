#!/usr/bin/env bash
set -euo pipefail
umask 077

: "${MACOS_CERTIFICATE_P12_BASE64:?Set MACOS_CERTIFICATE_P12_BASE64 in macos-release}"
: "${MACOS_CERTIFICATE_PASSWORD:?Set MACOS_CERTIFICATE_PASSWORD in macos-release}"

certificate="$(mktemp "$RUNNER_TEMP/accountwindow-cert.XXXXXX")"
trap 'rm -f -- "$certificate"' EXIT
printf '%s' "$MACOS_CERTIFICATE_P12_BASE64" | /usr/bin/base64 -D > "$certificate"

keychain="$RUNNER_TEMP/accountwindow-signing.keychain-db"
password="$(/usr/bin/openssl rand -hex 32)"
echo "::add-mask::$password"
/usr/bin/security create-keychain -p "$password" "$keychain"
/usr/bin/security set-keychain-settings -lut 3600 "$keychain"
/usr/bin/security unlock-keychain -p "$password" "$keychain"
/usr/bin/security import "$certificate" -k "$keychain" -f pkcs12 \
    -P "$MACOS_CERTIFICATE_PASSWORD" -T /usr/bin/codesign >/dev/null
/usr/bin/security set-key-partition-list -S apple-tool:,apple:,codesign: -s -k "$password" "$keychain" >/dev/null
/usr/bin/security list-keychains -d user -s "$keychain"

identity="$(/usr/bin/security find-identity -v -p codesigning "$keychain" |
    awk '/"Developer ID Application: / { print $2 }')"
if [[ ! "$identity" =~ ^[[:xdigit:]]{40}$ ]]; then
    echo "Expected exactly one valid Developer ID Application identity with its private key." >&2
    exit 1
fi
printf 'ACCOUNTWINDOW_CODESIGN_IDENTITY=%s\n' "$identity" >> "$GITHUB_ENV"
