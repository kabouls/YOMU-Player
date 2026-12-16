#!/bin/sh
# Builds the portable Linux release tarball:
#   dist/YOMU-Player-<version>-linux-x64.tar.gz
# containing a self-contained publish, a bundled yt-dlp binary, the .desktop file and the icon.
#
# Also stages the auto-update wiring (channel.txt for nightly, update-source.json pointing at
# the channel manifest on GitHub Pages) and writes dist/<channel>.json: the update manifest
# {channel, version, published, notes, linux:{url, sha256}} that UpdateService consumes.
#
# Usage: sh linux/build.sh [--no-ytdlp] [--channel stable|nightly]
# Env:   VERSION_OVERRIDE   version to stamp (tarball name, assembly version, manifest);
#                           CI nightly builds pass e.g. 1.0.0-nightly.<run>
#        YOMU_RELEASE_BASE  download base URL for the tarball asset
#        YOMU_RELEASE_NOTES newline-separated release notes for the manifest
#
# Requires: dotnet SDK 8, and network access to fetch yt-dlp (skipped with --no-ytdlp).
# The app links the SYSTEM libvlc at runtime (Fedora/Bazzite: vlc-libs; Debian/Ubuntu: libvlc5),
# so no VLC binaries are bundled.
set -eu

CHANNEL=stable
NO_YTDLP=
while [ $# -gt 0 ]; do
    case "$1" in
        --no-ytdlp) NO_YTDLP=1 ;;
        --channel)
            shift
            [ $# -gt 0 ] || { echo "--channel needs a value" >&2; exit 2; }
            CHANNEL=$1
            ;;
        --channel=*) CHANNEL=${1#--channel=} ;;
        *) echo "unknown argument: $1" >&2; exit 2 ;;
    esac
    shift
done
case "$CHANNEL" in
    stable|nightly) ;;
    *) echo "channel must be stable or nightly (got: $CHANNEL)" >&2; exit 2 ;;
esac

cd "$(dirname "$0")/.."
ROOT=$(pwd)
VERSION=$(grep -oE '<Version Condition="[^"]*">[^<]*' src/YomuPlayer.Avalonia/YomuPlayer.Avalonia.csproj | sed -E 's/.*>(.*)/\1/' | head -1)
: "${VERSION:=1.3.1}"
if [ -n "${VERSION_OVERRIDE:-}" ]; then
    VERSION=$VERSION_OVERRIDE
fi
OUT="$ROOT/dist/YOMU-Player-$VERSION-linux-x64"
ARCHIVE="$ROOT/dist/YOMU-Player-$VERSION-linux-x64.tar.gz"

echo ">> Publishing YOMU Player $VERSION (linux-x64, self-contained, channel: $CHANNEL)"
rm -rf "$OUT"
dotnet publish src/YomuPlayer.Avalonia/YomuPlayer.Avalonia.csproj \
    -c Release -r linux-x64 --self-contained true \
    -o "$OUT" \
    -p:PublishSingleFile=false \
    -p:Version="$VERSION"

# Portable data dir next to the exe (workspace with --delete: target dir may not exist on first run)
touch "$OUT/portable.marker"

if [ -z "$NO_YTDLP" ]; then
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

echo ">> Staging auto-update wiring (channel: $CHANNEL)"
printf '{"manifestUrl": "https://kabouls.github.io/YOMU-Player/%s.json"}\n' "$CHANNEL" > "$OUT/update-source.json"
if [ "$CHANNEL" = "nightly" ]; then
    printf 'nightly\n' > "$OUT/channel.txt"
else
    rm -f "$OUT/channel.txt"
fi

echo ">> Creating $ARCHIVE"
mkdir -p "$ROOT/dist"
tar -czf "$ARCHIVE" -C "$ROOT/dist" "YOMU-Player-$VERSION-linux-x64"
echo "Done: $ARCHIVE"
ls -lh "$ARCHIVE"

echo ">> Writing update manifest dist/$CHANNEL.json"
if command -v sha256sum >/dev/null 2>&1; then
    SHA256=$(sha256sum "$ARCHIVE" | awk '{print $1}')
elif command -v shasum >/dev/null 2>&1; then
    SHA256=$(shasum -a 256 "$ARCHIVE" | awk '{print $1}')
else
    SHA256=$(openssl dgst -sha256 "$ARCHIVE" | awk '{print $NF}')
fi
RELEASE_BASE=${YOMU_RELEASE_BASE:-"https://github.com/kabouls/YOMU-Player/releases/download/$CHANNEL"}
ASSET_URL="$RELEASE_BASE/$(basename "$ARCHIVE")"
PUBLISHED=$(date -u +%Y-%m-%dT%H:%M:%SZ)

json_escape() {
    printf '%s' "$1" | sed -e 's/\\/\\\\/g' -e 's/"/\\"/g' -e 's/\r//g'
}
NOTES_JSON="[]"
if [ -n "${YOMU_RELEASE_NOTES:-}" ]; then
    NOTES_JSON="["
    FIRST=1
    OLD_IFS=$IFS
    IFS='
'
    for line in $YOMU_RELEASE_NOTES; do
        [ -n "$line" ] || continue
        if [ "$FIRST" = 1 ]; then FIRST=0; else NOTES_JSON=$NOTES_JSON","; fi
        NOTES_JSON=$NOTES_JSON"\"$(json_escape "$line")\""
    done
    IFS=$OLD_IFS
    NOTES_JSON=$NOTES_JSON"]"
fi

MANIFEST="$ROOT/dist/$CHANNEL.json"
{
    printf '{\n'
    printf '  "channel": "%s",\n' "$CHANNEL"
    printf '  "version": "%s",\n' "$VERSION"
    printf '  "published": "%s",\n' "$PUBLISHED"
    printf '  "notes": %s,\n' "$NOTES_JSON"
    printf '  "linux": {\n'
    printf '    "url": "%s",\n' "$ASSET_URL"
    printf '    "sha256": "%s"\n' "$SHA256"
    printf '  }\n'
    printf '}\n'
} > "$MANIFEST"
echo "Done: $MANIFEST"
cat "$MANIFEST"
