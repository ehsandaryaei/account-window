#!/usr/bin/env bash
set -euo pipefail
umask 077

: "${APPLE_NOTARY_KEY_P8_BASE64:?Set APPLE_NOTARY_KEY_P8_BASE64 in macos-release}"
: "${APPLE_NOTARY_KEY_ID:?Set APPLE_NOTARY_KEY_ID in macos-release}"
: "${APPLE_NOTARY_ISSUER_ID:?Set APPLE_NOTARY_ISSUER_ID in macos-release}"

archive="${1:?Pass the Developer ID-signed macOS ZIP}"
arch="${2:?Pass arm64 or x86_64}"
name="$(basename "$archive" .zip)"
work="$(mktemp -d "$RUNNER_TEMP/accountwindow-notary.XXXXXX")"
key="$work/AuthKey.p8"
trap 'rm -f -- "$key"' EXIT
printf '%s' "$APPLE_NOTARY_KEY_P8_BASE64" | /usr/bin/base64 -D > "$key"

/usr/bin/ditto -x -k "$archive" "$work"
bundle="$work/$name/AccountWindow.app"
/usr/bin/codesign --verify --deep --strict --verbose=2 "$bundle"
signature="$(/usr/bin/codesign --display --verbose=4 "$bundle" 2>&1)"
if ! grep -q '^Authority=Developer ID Application: ' <<< "$signature" ||
   ! grep -Eq '^CodeDirectory .*flags=.*\(runtime\)' <<< "$signature"; then
    echo "The application must use Developer ID Application signing and Hardened Runtime." >&2
    exit 1
fi
if [[ "$(xcrun lipo -archs "$bundle/Contents/MacOS/AccountWindow")" != "$arch" ]]; then
    echo "The application has the wrong CPU architecture." >&2
    exit 1
fi

auth=(--key "$key" --key-id "$APPLE_NOTARY_KEY_ID" --issuer "$APPLE_NOTARY_ISSUER_ID")
response="$work/notary.json"
submit_status=0
xcrun notarytool submit "$archive" "${auth[@]}" --wait --timeout 25m --output-format json > "$response" || submit_status=$?
if (( submit_status != 0 )) || ! jq -e '.status == "Accepted"' "$response" >/dev/null; then
    echo "Apple did not accept the notarization submission." >&2
    jq '{id, status, message}' "$response" >&2
    submission="$(jq -r '.id // empty' "$response")"
    if [[ -n "$submission" ]]; then
        xcrun notarytool log "$submission" "${auth[@]}" "$work/notary-log.json"
        jq '.issues' "$work/notary-log.json" >&2
    fi
    exit 1
fi
jq '{id, status}' "$response"
xcrun stapler staple "$bundle"
xcrun stapler validate "$bundle"
/usr/bin/ditto -c -k --sequesterRsrc --keepParent "$work/$name" "$work/$name.zip"

mkdir "$work/verify"
/usr/bin/ditto -x -k "$work/$name.zip" "$work/verify"
bundle="$work/verify/$name/AccountWindow.app"
/usr/bin/codesign --verify --deep --strict --verbose=2 "$bundle"
xcrun stapler validate "$bundle"
assessment="$(/usr/sbin/spctl --assess --type execute --verbose=4 "$bundle" 2>&1)"
printf '%s\n' "$assessment"
grep -q '^source=Notarized Developer ID' <<< "$assessment"
"$bundle/Contents/MacOS/AccountWindow" --check-runtime
mv -- "$work/$name.zip" "$archive"
