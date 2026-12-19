#!/usr/bin/env bash
# One-command installer/updater for YOMU Player on Linux x64.
#
# Usage:
#   curl -fsSL https://raw.githubusercontent.com/kabouls/YOMU-Player/linux-port/linux/install.sh | bash
#
# Optional environment variables:
#   YOMU_INSTALL_DIR    install folder (default: $HOME/YOMU-Player)
#   YOMU_MANIFEST_URL   update manifest (default: nightly.json on GitHub Pages)
#   YOMU_SKIP_PLASMA_RESTART=1   skip restarting the KDE Plasma shell after install

set -euo pipefail

INSTALL_DIR="${YOMU_INSTALL_DIR:-$HOME/YOMU-Player}"
MANIFEST_URL="${YOMU_MANIFEST_URL:-https://kabouls.github.io/YOMU-Player/nightly.json}"
APP_ID="io.github.kabouls.YOMUPlayer"
DESKTOP_FILE="$HOME/.local/share/applications/${APP_ID}.desktop"
ICON_THEME_DIR="$HOME/.local/share/icons/hicolor"
ICON_DIR="$ICON_THEME_DIR/256x256/apps"
LOCAL_ICON="$ICON_DIR/${APP_ID}.png"
BIN_DIR="$HOME/.local/bin"
CURRENT_USER=$(id -un)

fail() { printf 'error: %s\n' "$*" >&2; exit 1; }
info() { printf '>> %s\n' "$*"; }
warn() { printf 'warning: %s\n' "$*" >&2; }

[ "$(uname -s)" = "Linux" ] || fail "YOMU Player installer supports Linux only."
case "$(uname -m)" in
  x86_64|amd64) ;;
  *) fail "YOMU Player Linux nightly is x64 only (detected $(uname -m))." ;;
esac

for cmd in curl tar sha256sum; do
  command -v "$cmd" >/dev/null 2>&1 || fail "missing required command: $cmd"
done

TMP_DIR=$(mktemp -d "${TMPDIR:-/tmp}/yomu-install.XXXXXX")
cleanup() { rm -rf "$TMP_DIR"; }
trap cleanup EXIT

info "Fetching latest nightly manifest..."
MANIFEST_FILE="$TMP_DIR/nightly.json"
curl -fsSL --retry 3 --proto '=https' "$MANIFEST_URL" -o "$MANIFEST_FILE" \
  || fail "could not fetch $MANIFEST_URL"

get_json_string() {
  local key="$1" section="${2:-}"
  if command -v python3 >/dev/null 2>&1; then
    python3 - "$key" "$section" "$MANIFEST_FILE" <<'PY'
import json, sys
key, section, path = sys.argv[1], sys.argv[2], sys.argv[3]
with open(path, encoding="utf-8") as f:
    data = json.load(f)
obj = data.get(section, {}) if section else data
print(obj.get(key, ""))
PY
  elif [ -n "$section" ]; then
    awk -v section="\"$section\"" -v key="\"$key\"" '
      index($0, section) && index($0, ":") { in_section=1 }
      in_section && index($0, key) {
        line=$0
        sub(/^[^:]*:[[:space:]]*"/, "", line)
        sub(/".*$/, "", line)
        print line
        exit
      }
    ' "$MANIFEST_FILE"
  else
    sed -n "s/^[[:space:]]*\"$key\"[[:space:]]*:[[:space:]]*\"\([^\"]*\)\".*/\1/p" "$MANIFEST_FILE" | head -n1
  fi
}

VERSION=$(get_json_string version)
LINUX_URL=$(get_json_string url linux)
LINUX_SHA=$(get_json_string sha256 linux)
[ -n "$VERSION" ] && [ -n "$LINUX_URL" ] && [ -n "$LINUX_SHA" ] \
  || fail "nightly manifest is missing Linux package information."

info "Downloading YOMU Player $VERSION..."
ARCHIVE="$TMP_DIR/yomu-linux.tar.gz"
curl -fL --retry 3 --progress-bar --proto '=https' "$LINUX_URL" -o "$ARCHIVE" \
  || fail "download failed."

info "Verifying SHA-256..."
EXPECTED_SHA=$(printf '%s' "$LINUX_SHA" | tr '[:upper:]' '[:lower:]')
ACTUAL_SHA=$(sha256sum "$ARCHIVE" | awk '{print $1}')
[ "$EXPECTED_SHA" = "$ACTUAL_SHA" ] || fail "checksum mismatch for downloaded package."

info "Extracting..."
STAGE="$TMP_DIR/stage"
mkdir -p "$STAGE"
tar -xzf "$ARCHIVE" -C "$STAGE" --strip-components=1 || fail "could not extract archive."
[ -f "$STAGE/YomuPlayer" ] || fail "archive did not contain the YomuPlayer launcher."
chmod +x "$STAGE/YomuPlayer" 2>/dev/null || true
[ -f "$STAGE/yt-dlp" ] && chmod +x "$STAGE/yt-dlp" 2>/dev/null || true

# Close any running instance from this install so the files can be replaced.
if command -v pgrep >/dev/null 2>&1 && pgrep -u "$CURRENT_USER" -x YomuPlayer >/dev/null 2>&1; then
  info "Closing running YOMU Player..."
  pkill -TERM -u "$CURRENT_USER" -x YomuPlayer 2>/dev/null || true
  for _ in 1 2 3 4 5 6; do
    pgrep -u "$CURRENT_USER" -x YomuPlayer >/dev/null 2>&1 || break
    sleep 0.5
  done
fi

info "Installing to $INSTALL_DIR..."
PARENT_DIR=$(dirname "$INSTALL_DIR")
BASE_NAME=$(basename "$INSTALL_DIR")
mkdir -p "$PARENT_DIR"
NEW_DIR="$PARENT_DIR/.${BASE_NAME}.new.$$"
OLD_DIR="$PARENT_DIR/.${BASE_NAME}.old.$$"
rm -rf "$NEW_DIR" "$OLD_DIR"
mkdir -p "$NEW_DIR"
cp -a "$STAGE/." "$NEW_DIR/"
chmod +x "$NEW_DIR/YomuPlayer" 2>/dev/null || true
if [ -f "$NEW_DIR/yt-dlp" ]; then chmod +x "$NEW_DIR/yt-dlp" 2>/dev/null || true; fi

# Keep settings, history and the saved yt-dlp copy across installs/updates.
if [ -d "$INSTALL_DIR/data" ]; then
  info "Preserving existing app data (settings/history)..."
  rm -rf "$NEW_DIR/data"
  cp -a "$INSTALL_DIR/data" "$NEW_DIR/data"
fi

if [ -e "$INSTALL_DIR" ] || [ -L "$INSTALL_DIR" ]; then
  mv "$INSTALL_DIR" "$OLD_DIR"
fi
mv "$NEW_DIR" "$INSTALL_DIR"
rm -rf "$OLD_DIR"

info "Adding application launcher entry and icon..."
mkdir -p "$BIN_DIR" "$HOME/.local/share/applications" "$ICON_DIR" "$ICON_THEME_DIR"
ln -sfn "$INSTALL_DIR/YomuPlayer" "$BIN_DIR/YomuPlayer"

ICON_SRC="$INSTALL_DIR/share/icons/hicolor/256x256/apps/${APP_ID}.png"
if [ -f "$ICON_SRC" ]; then
  cp -f "$ICON_SRC" "$LOCAL_ICON"
else
  ICON_SRC="$LOCAL_ICON"
fi

cat > "$DESKTOP_FILE" <<EOF
[Desktop Entry]
Type=Application
Version=1.0
Name=YOMU Player
GenericName=YouTube Music Player
Comment=A lightweight YouTube Music desktop client
Exec=$INSTALL_DIR/YomuPlayer %u
Icon=$ICON_SRC
Terminal=false
Categories=AudioVideo;Player;Network;
MimeType=x-scheme-handler/yomu;
StartupWMClass=${APP_ID}
Keywords=music;youtube;streaming;player;
EOF
chmod 644 "$DESKTOP_FILE"

# Refresh desktop/icon caches so the menu entry appears with its logo immediately.
if [ -f /usr/share/icons/hicolor/index.theme ] && [ ! -f "$ICON_THEME_DIR/index.theme" ]; then
  cp -f /usr/share/icons/hicolor/index.theme "$ICON_THEME_DIR/index.theme" 2>/dev/null || true
fi
if command -v update-desktop-database >/dev/null 2>&1; then
  update-desktop-database "$HOME/.local/share/applications" >/dev/null 2>&1 || true
fi
if command -v gtk-update-icon-cache >/dev/null 2>&1; then
  gtk-update-icon-cache -f -t "$ICON_THEME_DIR" >/dev/null 2>&1 || true
fi
if command -v kbuildsycoca6 >/dev/null 2>&1; then
  kbuildsycoca6 --noincremental >/dev/null 2>&1 || true
elif command -v kbuildsycoca5 >/dev/null 2>&1; then
  kbuildsycoca5 --noincremental >/dev/null 2>&1 || true
fi
# Migrate the old broken KDE pin that referenced the executable file URL instead of the .desktop entry.
PLASMA_CONFIG="$HOME/.config/plasma-org.kde.plasma.desktop-appletsrc"
if [ -f "$PLASMA_CONFIG" ] && grep -Fq "file://${INSTALL_DIR}/YomuPlayer" "$PLASMA_CONFIG"; then
  sed -i "s|file://${INSTALL_DIR}/YomuPlayer|applications:${APP_ID}.desktop|g" "$PLASMA_CONFIG" || true
fi
if [ "${YOMU_SKIP_PLASMA_RESTART:-0}" != "1" ] \
   && command -v systemctl >/dev/null 2>&1 \
   && systemctl --user is-active --quiet plasma-plasmashell.service 2>/dev/null; then
  systemctl --user restart plasma-plasmashell.service >/dev/null 2>&1 || true
fi

# Runtime check for LibVLC (the app needs the system libvlc.so.5).
if command -v ldconfig >/dev/null 2>&1; then
  ldconfig -p > "$TMP_DIR/ldconfig.txt" 2>/dev/null || true
  if ! grep -q 'libvlc\.so\.5' "$TMP_DIR/ldconfig.txt"; then
    warn "libvlc.so.5 was not found. Playback needs LibVLC installed:"
    warn "  Bazzite/Fedora atomic: sudo rpm-ostree install vlc-libs && reboot"
    warn "  Debian/Ubuntu: sudo apt install libvlc5"
  fi
fi

info "YOMU Player $VERSION installed."
info 'Launcher: search "YOMU Player" in your application menu. CLI: YomuPlayer'
