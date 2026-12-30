#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
out=outputs/Drift.app/Contents
mkdir -p "$out/MacOS"
xcrun swiftc -swift-version 5 -O -target arm64-apple-macos13.0 DriftMac.swift -o "$out/MacOS/Drift"
cat > "$out/Info.plist" <<'EOF'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleExecutable</key><string>Drift</string>
<key>CFBundleIdentifier</key><string>com.ishaanmadhivanan.drift</string>
<key>CFBundleName</key><string>Drift</string>
<key>CFBundlePackageType</key><string>APPL</string>
<key>CFBundleShortVersionString</key><string>1.16.0</string>
<key>CFBundleVersion</key><string>116</string>
<key>LSMinimumSystemVersion</key><string>13.0</string>
<key>LSUIElement</key><true/>
<key>NSAudioCaptureUsageDescription</key><string>Drift uses system playback to animate the optional audio visualizer. No audio is saved.</string>
</dict></plist>
EOF
plutil -lint "$out/Info.plist"
codesign --force --sign - outputs/Drift.app
codesign --verify --strict outputs/Drift.app
if [[ $(uname -m) == arm64 ]]; then "$out/MacOS/Drift" --self-test; fi
ditto -c -k --keepParent outputs/Drift.app outputs/Drift-Mac-Apple-Silicon.zip
