#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/../desktop"
"${PYTHON:-python3}" -m venv .venv
.venv/bin/python -m pip install -r requirements.txt
.venv/bin/python -m unittest
.venv/bin/python -m PyInstaller --noconfirm --onefile --name pulse-report --collect-all tzdata --collect-all keyring --add-data "../shared/assets:." pulse.py
cd ../mac
xcodegen generate
if [[ -n "${TEAM_ID:-}" ]]; then
  signing=("DEVELOPMENT_TEAM=$TEAM_ID")
else
  echo "Building for local use with ad hoc signing."
  signing=(CODE_SIGN_IDENTITY=- CODE_SIGN_STYLE=Manual DEVELOPMENT_TEAM=)
fi
xcodebuild -project Pulse.xcodeproj -scheme Pulse -configuration Release -derivedDataPath build "${signing[@]}" build
app=build/Build/Products/Release/Pulse.app
# Incremental builds can replace the helper without rerunning Xcode signing.
if [[ -z "${TEAM_ID:-}" ]]; then
  codesign --force --sign - --preserve-metadata=entitlements "$app"
fi
codesign --verify --deep --strict "$app"
ditto -c -k --keepParent build/Build/Products/Release/Pulse.app build/Pulse-macOS.zip
