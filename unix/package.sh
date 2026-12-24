#!/usr/bin/env bash
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/.."
version="${1:-$(<VERSION)}"
if [[ ! "$version" =~ ^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$ ]]; then
    echo "Usage: bash unix/package.sh [VERSION]" >&2
    exit 2
fi

python="${ACCOUNTWINDOW_BUILD_PYTHON:-python3}"
platform="$(uname -s)"
signing_identity="${ACCOUNTWINDOW_CODESIGN_IDENTITY:-}"
case "$(uname -m)" in
    x86_64) arch=x64 ;;
    arm64|aarch64) arch=arm64 ;;
    *) echo "Unsupported CPU architecture." >&2; exit 2 ;;
esac
case "$platform" in
    Darwin) target=macos ;;
    Linux) target=linux ;;
    *) echo "Run the native package build on macOS or Linux." >&2; exit 2 ;;
esac

work="$PWD/bin/desktop-$target-$arch"
dist="$PWD/dist"
name="AccountWindow-$version-$target-$arch"
stage="$work/$name"
mkdir -p "$work" "$dist" "$stage"
printf '%s\n' "$version" > "$work/VERSION"
args=(--noconfirm --clean --onedir --name AccountWindow --distpath "$work/output"
      --workpath "$work/build" --specpath "$work" --add-data "$work/VERSION:.")
if [[ "$platform" == Darwin ]]; then
    iconset="$work/AccountWindow.iconset"
    mkdir -p "$iconset"
    for size in 16 32 128 256 512; do
        /usr/bin/sips -z "$size" "$size" assets/logo.png --out "$iconset/icon_${size}x${size}.png" >/dev/null
        /usr/bin/sips -z "$((size*2))" "$((size*2))" assets/logo.png \
            --out "$iconset/icon_${size}x${size}@2x.png" >/dev/null
    done
    /usr/bin/iconutil -c icns "$iconset" -o "$work/AccountWindow.icns"
    args+=(--windowed --osx-bundle-identifier io.github.ehsandaryaei.AccountWindow --icon "$work/AccountWindow.icns")
    if [[ -n "$signing_identity" ]]; then
        args+=(--codesign-identity "$signing_identity")
        export PYINSTALLER_STRICT_BUNDLE_CODESIGN_ERROR=1
    fi
fi

"$python" -m PyInstaller "${args[@]}" unix/account_window.py
cp LICENSE "$stage/"
cp docs/desktop-compatibility.md "$stage/README.md"
if [[ "$platform" == Darwin ]]; then
    app="$work/output/AccountWindow.app"
    "$python" - "$app/Contents/Info.plist" "$version" <<'PY'
import plistlib
from pathlib import Path
import sys

path = Path(sys.argv[1])
config = plistlib.loads(path.read_bytes())
config["CFBundleShortVersionString"] = config["CFBundleVersion"] = sys.argv[2]
config["NSAppleEventsUsageDescription"] = "AccountWindow uses System Events to activate the selected ChatGPT window."
path.write_bytes(plistlib.dumps(config))
PY
    if [[ -n "$signing_identity" ]]; then
        /usr/bin/codesign --force --options runtime --timestamp --entitlements unix/macos-entitlements.plist \
            --sign "$signing_identity" "$app"
    else
        /usr/bin/codesign --force --sign - "$app"
    fi
    /usr/bin/codesign --verify --deep --strict "$app"
    test "$("$app/Contents/MacOS/AccountWindow" --version)" = "$version"
    "$app/Contents/MacOS/AccountWindow" --check-runtime
    /usr/bin/ditto "$app" "$stage/AccountWindow.app"
    /usr/bin/ditto -c -k --sequesterRsrc --keepParent "$stage" "$dist/$name.zip"
else
    cp -a "$work/output/AccountWindow/." "$stage/"
    test "$("$stage/AccountWindow" --version)" = "$version"
    "$stage/AccountWindow" --check-runtime
    tar -C "$work" -czf "$dist/$name.tar.gz" "$name"
fi
