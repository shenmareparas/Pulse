#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/../desktop"
python3 -m venv .venv
.venv/bin/python -m pip install -r requirements.txt
.venv/bin/python -m unittest
.venv/bin/python -m PyInstaller --noconfirm --onefile --name pulse-report --collect-all tzdata --collect-all keyring --add-data "../shared/assets:." pulse.py
cd ../mac
xcodegen generate
xcodebuild -project Pulse.xcodeproj -scheme Pulse -configuration Release -derivedDataPath build DEVELOPMENT_TEAM="${TEAM_ID:?Set TEAM_ID to your Apple signing team}" build
ditto -c -k --keepParent build/Build/Products/Release/Pulse.app build/Pulse-macOS.zip
