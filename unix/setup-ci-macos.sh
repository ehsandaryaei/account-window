#!/usr/bin/env bash
set -euo pipefail

installer="$RUNNER_TEMP/accountwindow-python.pkg"
curl --fail --silent --show-error --location \
    https://www.python.org/ftp/python/3.14.11/python-3.14.11-macos11.pkg --output "$installer"
echo "ce89b7aaf6567e80fb08ff2e99626c5779ebf40cba81bcae477060a4b7eefbf9  $installer" | shasum -a 256 -c
sudo installer -pkg "$installer" -target /
/Library/Frameworks/Python.framework/Versions/3.14/bin/python3.14 -m venv "$RUNNER_TEMP/accountwindow-build"
