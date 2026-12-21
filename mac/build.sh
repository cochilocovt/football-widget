#!/bin/bash
# Builds "Football Widget.app" (Apple Silicon and Intel) and a disk image to share. Needs Xcode command line tools.
set -euo pipefail
cd "$(dirname "$0")"
VERSION=1.3.0
APP="build/Football Widget.app"
rm -rf "$APP" build/dmg
mkdir -p "$APP/Contents/MacOS" build/out build/dmg

for arch in arm64 x86_64; do
    swiftc -O -swift-version 5 -parse-as-library -target "$arch-apple-macos13.0" Sources/*.swift -o "build/FootballWidget-$arch"
done
lipo -create build/FootballWidget-arm64 build/FootballWidget-x86_64 -o "$APP/Contents/MacOS/FootballWidget"

cat > "$APP/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>CFBundleIdentifier</key><string>io.github.cochilocovt.footballwidget</string>
    <key>CFBundleName</key><string>Football Widget</string>
    <key>CFBundleExecutable</key><string>FootballWidget</string>
    <key>CFBundlePackageType</key><string>APPL</string>
    <key>CFBundleShortVersionString</key><string>$VERSION</string>
    <key>CFBundleVersion</key><string>$VERSION</string>
    <key>LSMinimumSystemVersion</key><string>13.0</string>
    <key>LSUIElement</key><true/>
    <key>NSHighResolutionCapable</key><true/>
</dict>
</plist>
PLIST

# Ad-hoc signature: required to run on Apple Silicon. It is not Apple notarization.
codesign --force --sign - "$APP"
codesign --verify --strict "$APP"

cp -R "$APP" build/dmg/
ln -s /Applications build/dmg/Applications
hdiutil create -volname "Football Widget" -srcfolder build/dmg -ov -format UDZO build/out/FootballWidget-mac.dmg
