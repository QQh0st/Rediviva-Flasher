#!/usr/bin/env bash
# SPDX-License-Identifier: GPL-2.0-only
# Copyright (C) 2026 Dan Tappan
#
# Build a self-contained linux-x64 AppImage.
# This does not build linux-arm64, and it does not change the Windows layout.
#
# Needs the .NET 10 SDK on PATH. appimagetool and the AppImage runtime are
# downloaded and checked against the hashes below. Both are static binaries,
# so building does not need libfuse2, and the finished AppImage does not
# need libfuse2 to mount. If a machine has no FUSE device, run the AppImage
# with --appimage-extract-and-run.
#
# The window says "Version 0.4". The file name uses 0.4.0, the release number.

set -euo pipefail

VERSION="${VERSION:-0.4.0}"
APPIMAGETOOL_URL="https://github.com/AppImage/appimagetool/releases/download/1.9.1/appimagetool-x86_64.AppImage"
# sha256sum of that exact release asset. A changed file is refused.
APPIMAGETOOL_SHA256="ed4ce84f0d9caff66f50bcca6ff6f35aae54ce8135408b3fa33abfc3cb384eb0"
# appimagetool would otherwise download a "continuous" runtime while packing.
# This dated build is static, so the AppImage does not need libfuse2 to mount.
RUNTIME_URL="https://github.com/AppImage/type2-runtime/releases/download/20251108/runtime-x86_64"
RUNTIME_SHA256="2fca8b443c92510f1483a883f60061ad09b46b978b2631c807cd873a47ec260d"

ROOT=$(cd "$(dirname "$0")/../.." && pwd)
DIST="$ROOT/dist"
CACHE="$DIST/cache"
PUBLISH="$DIST/linux-x64"
APPDIR="$DIST/AppDir"
TOOL="$CACHE/appimagetool-1.9.1-x86_64.AppImage"
RUNTIME="$CACHE/runtime-x86_64-20251108"
NAME="RedivivaFlasher-${VERSION}-linux-x64.AppImage"

mkdir -p "$CACHE"

if [ ! -f "$TOOL" ]; then
    echo "Downloading appimagetool 1.9.1"
    curl -fsSL -o "$TOOL.partial" "$APPIMAGETOOL_URL"
    mv "$TOOL.partial" "$TOOL"
fi

if ! echo "${APPIMAGETOOL_SHA256}  ${TOOL}" | sha256sum -c -; then
    rm -f "$TOOL"
    echo "appimagetool did not match the pinned hash. The download was removed." >&2
    exit 1
fi
chmod +x "$TOOL"

if [ ! -f "$RUNTIME" ]; then
    echo "Downloading the AppImage runtime from the 20251108 release"
    curl -fsSL -o "$RUNTIME.partial" "$RUNTIME_URL"
    mv "$RUNTIME.partial" "$RUNTIME"
fi

if ! echo "${RUNTIME_SHA256}  ${RUNTIME}" | sha256sum -c -; then
    rm -f "$RUNTIME"
    echo "The AppImage runtime did not match the pinned hash. The download was removed." >&2
    exit 1
fi
chmod +x "$RUNTIME"

echo "Publishing self-contained linux-x64"
rm -rf "$PUBLISH"
dotnet publish "$ROOT/src/RedivivaFlasher/RedivivaFlasher.csproj" \
    -c Release \
    -r linux-x64 \
    --self-contained true \
    -o "$PUBLISH"

if [ ! -f "$PUBLISH/RedivivaFlasher" ]; then
    echo "The publish did not produce RedivivaFlasher." >&2
    exit 1
fi
if [ ! -f "$PUBLISH/devices.json" ]; then
    echo "devices.json was not copied next to the program." >&2
    exit 1
fi

rm -rf "$APPDIR"
mkdir -p "$APPDIR/usr/bin"
cp -a "$PUBLISH/." "$APPDIR/usr/bin/"
install -m 0755 "$ROOT/packaging/linux/AppRun" "$APPDIR/AppRun"
install -m 0644 "$ROOT/packaging/linux/rediviva-flasher.desktop" "$APPDIR/rediviva-flasher.desktop"
# The PNG is the 256px frame from tools/make-icon.py, the same drawing as
# src/RedivivaFlasher/Assets/rediviva.ico.
install -m 0644 "$ROOT/src/RedivivaFlasher/Assets/rediviva.png" "$APPDIR/rediviva-flasher.png"

echo "Packing $NAME"
ARCH=x86_64 "$TOOL" --no-appstream --runtime-file "$RUNTIME" "$APPDIR" "$DIST/$NAME"
chmod +x "$DIST/$NAME"

(
    cd "$DIST"
    sha256sum "$NAME" > "$NAME.sha256"
    sha256sum -c "$NAME.sha256"
)

echo "Wrote dist/$NAME"
echo "Wrote dist/$NAME.sha256"
