#!/bin/sh
# Builds the portable Linux release tarball:
#   dist/YOMU-Player-<version>-linux-x64.tar.gz
# containing a self-contained publish, a bundled yt-dlp binary, the .desktop file and the icon.
#
# Requires: dotnet SDK 8, and network access to fetch yt-dlp (skipped with --no-ytdlp).
# The app links the SYSTEM libvlc at runtime (Fedora/Bazzite: vlc-libs; Debian/Ubuntu: libvlc5),
# so no VLC binaries are bundled.
set -eu

cd "$(dirname "$0")/.."
ROOT=$(pwd)
VERSION=$(grep -oE '<Version Condition="[^"]*">[^<]*' src/YomuPlayer.Avalonia/YomuPlayer.Avalonia.csproj | sed -E 's/.*>(.*)/\1/' | head -1)
: "${VERSION:=1.3.1}"
OUT="$ROOT/dist/YOMU-Player-$VERSION-linux-x64"
ARCHIVE="$ROOT/dist/YOMU-Player-$VERSION-linux-x64.tar.gz"

echo ">> Publishing YOMU Player $VERSION (linux-x64, self-contained)"
rm -rf "$OUT"
dotnet publish src/YomuPlayer.Avalonia/YomuPlayer.Avalonia.csproj \
    -c Release -r linux-x64 --self-contained true \
    -o "$OUT" \
    -p:PublishSingleFile=false

# Portable data dir next to the exe (workspace with --delete: target dir may not exist on first run)
touch "$OUT/portable.marker"

if [ "${1:-}" != "--no-ytdlp" ]; then
    echo ">> Downloading yt-dlp (Linux x86_64)"
    # StreamResolver tries $YOMU_YTDLP, then the per-user copy in the data dir, then this
    # bundled copy next to the exe, then PATH - so the binary goes at the exe root.
    curl -fL --retry 3 -o "$OUT/yt-dlp" \
        https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp_linux
    chmod +x "$OUT/yt-dlp"
fi

echo ">> Staging desktop integration"
mkdir -p "$OUT/share/applications" "$OUT/share/icons/hicolor/256x256/apps"
cp linux/io.github.kabouls.YOMUPlayer.desktop "$OUT/share/applications/"
cp src/YomuPlayer.Avalonia/Assets/app_logo.png "$OUT/share/icons/hicolor/256x256/apps/io.github.kabouls.YOMUPlayer.png"
cp README.md "$OUT/README.md" 2>/dev/null || true

echo ">> Creating $ARCHIVE"
mkdir -p "$ROOT/dist"
tar -czf "$ARCHIVE" -C "$ROOT/dist" "YOMU-Player-$VERSION-linux-x64"
echo "Done: $ARCHIVE"
ls -lh "$ARCHIVE"
