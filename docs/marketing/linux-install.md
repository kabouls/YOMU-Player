# YOMU Player Linux Installation Guide

YOMU Player is an independent YouTube Music desktop client for Linux. This guide covers installation from pre-built nightly releases and building from source.

**Current availability:** Linux builds are available on the **nightly** channel only. Stable Linux packages are planned but not yet available.

## Quick start (recommended)

Install or update YOMU Player with one command:

```bash
curl -fsSL https://raw.githubusercontent.com/kabouls/YOMU-Player/linux-port/linux/install.sh | bash
```

The installer:

- downloads the latest Linux x64 nightly and verifies its SHA-256
- installs or updates `~/YOMU-Player` while preserving existing settings, history and `yt-dlp`
- closes a running YOMU Player instance before replacing files
- creates the `YomuPlayer` command in `~/.local/bin`
- adds **YOMU Player** to the application launcher with its logo (absolute `Exec` and `Icon` paths)
- refreshes desktop, icon and KDE service caches and restarts the Plasma shell when active
- migrates the old broken KDE file-URL pin to the desktop entry
- checks for `libvlc.so.5` and prints the exact install command if it is missing

After the command finishes, open **YOMU Player** from the application menu. You can pin it to the panel/task manager normally — the logo and launch action persist after closing. Re-run the same command at any time to update to the newest nightly.

## Prerequisites

YOMU Player requires:

- Linux x86_64
- LibVLC (system library for audio playback)
- yt-dlp (bundled in pre-built releases)
- Optional: freedesktop Secret Service for credential storage

### Distribution-specific packages

Linux x64 is required. Install LibVLC for your distribution if it is not already present (Bazzite/Fedora images commonly include it; the one-command installer checks and tells you if it is missing).

#### Fedora / Bazzite (rpm-ostree)

Fedora Workstation and Bazzite are immutable OSTree systems. Use `rpm-ostree` to install packages:

```bash
# Fedora Workstation / Bazzite
rpm-ostree install vlc-libs

# If you plan to build from source, also install:
rpm-ostree install dotnet-sdk-8.0
```

After installation, reboot for the packages to take effect (OSTree requirement).

For non-OSTree Fedora spins (non-atomic), use `dnf`:

```bash
sudo dnf install vlc-libs
```

#### Debian / Ubuntu (apt)

```bash
# LibVLC runtime library
sudo apt install libvlc5

# If you plan to build from source, install the .NET 8 SDK:
# First, add the Microsoft package repository:
wget https://packages.microsoft.com/config/debian/12/packages-microsoft-prod.deb -O packages-microsoft-prod.deb
sudo dpkg -i packages-microsoft-prod.deb
rm packages-microsoft-prod.deb
sudo apt update
sudo apt install dotnet-sdk-8.0
```

For Ubuntu, adjust the version number in the URL (e.g., `ubuntu/24.04` or `ubuntu/22.04`).

#### Arch Linux (pacman)

```bash
# LibVLC is included with the vlc package
sudo pacman -S vlc

# .NET 8 SDK (for building from source)
sudo pacman -S dotnet-sdk
```

#### openSUSE (zypper)

```bash
# LibVLC runtime
sudo zypper install vlc

# .NET 8 SDK (for building from source)
sudo zypper install dotnet-sdk-8.0
```

### Audio backend notes

YOMU Player uses LibVLC for audio, which supports both PipeWire and PulseAudio:

- **PipeWire** (default on Fedora 34+, Ubuntu 22.04+, Arch, openSUSE Tumbleweed): Works automatically. No configuration needed.
- **PulseAudio** (older distributions): Works automatically via PipeWire-Pulse compatibility or native PulseAudio.

If you have no audio, verify your audio backend is running:

```bash
# Check PipeWire
pactl info 2>/dev/null && echo "PipeWire/PulseAudio OK"

# If that fails, check for PulseAudio directly
pulseaudio --check && echo "PulseAudio running"
```

## Installing from pre-built releases

The **Quick start** one-liner above is the recommended path; it handles downloading, checksum verification, extraction, launcher integration and icon cache refresh automatically. The manual steps below remain available as an advanced fallback.

### Manual installation (advanced)

#### Download and extract the nightly build

1. Go to the [nightly release page](https://github.com/kabouls/YOMU-Player/releases/tag/nightly).
2. Download `YOMU-Player-<version>-linux-x64.tar.gz` from the assets list.
3. Extract the archive:

```bash
mkdir -p ~/Applications/YOMU-Player
tar -xzf YOMU-Player-*-linux-x64.tar.gz -C ~/Applications/YOMU-Player --strip-components=1
```

#### Run the app manually

The tarball contains a self-contained build. Run it directly:

```bash
~/Applications/YOMU-Player/YomuPlayer
```

#### Create a desktop entry manually

To add YOMU Player to your application launcher manually:

1. Create a local applications directory:

```bash
mkdir -p ~/.local/share/applications
```

2. Copy the desktop file from the tarball (or create one):

```bash
# If you extracted to ~/Applications/YOMU-Player:
cp ~/Applications/YOMU-Player/share/applications/io.github.kabouls.YOMUPlayer.desktop ~/.local/share/applications/
```

3. Update the `Exec` line to point to the correct path:

```bash
sed -i "s|^Exec=YomuPlayer|Exec=$HOME/Applications/YOMU-Player/YomuPlayer|; s|^Icon=.*|Icon=$HOME/Applications/YOMU-Player/share/icons/hicolor/256x256/apps/io.github.kabouls.YOMUPlayer.png|" \
    ~/.local/share/applications/io.github.kabouls.YOMUPlayer.desktop
```

4. Copy the icon and refresh caches:

```bash
mkdir -p ~/.local/share/icons/hicolor/256x256/apps
cp ~/Applications/YOMU-Player/share/icons/hicolor/256x256/apps/io.github.kabouls.YOMUPlayer.png \
   ~/.local/share/icons/hicolor/256x256/apps/
update-desktop-database ~/.local/share/applications 2>/dev/null || true
kbuildsycoca6 --noincremental 2>/dev/null || kbuildsycoca5 --noincremental 2>/dev/null || true
```

YOMU Player should now appear in your application launcher with its logo.

#### Manual desktop entry

If the desktop file is missing, create `~/.local/share/applications/yomu-player.desktop`:

```ini
[Desktop Entry]
Type=Application
Version=1.0
Name=YOMU Player
GenericName=YouTube Music Player
Comment=A lightweight YouTube Music desktop client
Exec=/home/YOURUSER/Applications/YOMU-Player/YomuPlayer %u
Icon=/home/YOURUSER/Applications/YOMU-Player/share/icons/hicolor/256x256/apps/io.github.kabouls.YOMUPlayer.png
Terminal=false
Categories=AudioVideo;Player;Network;
MimeType=x-scheme-handler/yomu;
StartupWMClass=io.github.kabouls.YOMUPlayer
Keywords=music;youtube;streaming;player;
```

Replace `/home/YOURUSER/...` with your actual home directory path.

#### Deep links (yomu://)

The desktop entry registers the `yomu://` URI scheme. After installing the desktop entry, `yomu://` links from browsers or other apps will open in YOMU Player.

To test:

```bash
xdg-open "yomu://"
```

## Updating and uninstalling

### Update to the latest nightly

Re-run the one-command installer:

```bash
curl -fsSL https://raw.githubusercontent.com/kabouls/YOMU-Player/linux-port/linux/install.sh | bash
```

It closes a running app, verifies the new release, replaces `~/YOMU-Player`, keeps your `data/` folder, and refreshes the launcher/icon. You can also use **Profile → Check for updates** inside the app.

### Uninstall

```bash
# Optional: keep your settings/history before removing the app
cp -a ~/YOMU-Player/data ~/yomu-data-backup

rm -f ~/.local/share/applications/io.github.kabouls.YOMUPlayer.desktop
rm -f ~/.local/bin/YomuPlayer
rm -f ~/.local/share/icons/hicolor/256x256/apps/io.github.kabouls.YOMUPlayer.png
rm -rf ~/YOMU-Player
update-desktop-database ~/.local/share/applications 2>/dev/null || true
kbuildsycoca6 --noincremental 2>/dev/null || kbuildsycoca5 --noincremental 2>/dev/null || true
```

If you pinned the app to the KDE panel/task manager, unpin the old shortcut before removing the app.

## Building from source

Building from source is useful if you want the latest changes before they're published, or if you want to customize the build.

### Install the .NET 8 SDK

Follow the distribution-specific instructions in the Prerequisites section above.

Verify the installation:

```bash
dotnet --version
```

You should see `8.0.x` or higher.

### Install LibVLC development dependencies

For building, you only need the runtime library. For debugging or development, the full VLC package is useful:

```bash
# Fedora
sudo dnf install vlc vlc-devel  # or rpm-ostree install on Bazzite

# Debian/Ubuntu
sudo apt install vlc libvlc-dev

# Arch
sudo pacman -S vlc

# openSUSE
sudo zypper install vlc vlc-devel
```

### Install yt-dlp (optional for source builds)

The bundled yt-dlp binary in the release tarball is downloaded at build time. If you're building locally, you can:

1. Let the build script download it (default, requires network access during build).
2. Use a system-installed yt-dlp:

```bash
# Using pip (recommended)
pip install --user yt-dlp

# Or using your distribution's package manager
# Fedora
sudo dnf install yt-dlp

# Debian/Ubuntu (Ubuntu 23.04+)
sudo apt install yt-dlp

# Arch
sudo pacman -S yt-dlp
```

3. Set the `YOMU_YTDLP` environment variable when running the app:

```bash
export YOMU_YTDLP=/usr/bin/yt-dlp
```

### Clone and build

```bash
# Clone the repository
git clone https://github.com/kabouls/YOMU-Player.git
cd YOMU-Player

# Checkout the linux-port branch (Linux development happens here)
git checkout linux-port

# Build the solution
dotnet build YomuPlayer.Linux.sln -c Release
```

### Run the built app

```bash
./src/YomuPlayer.Avalonia/bin/Release/net8.0/linux-x64/YomuPlayer
```

For a debug build:

```bash
dotnet build YomuPlayer.Linux.sln -c Debug
./src/YomuPlayer.Avalonia/bin/Debug/net8.0/linux-x64/YomuPlayer
```

### Creating a portable tarball

The `linux/build.sh` script creates a distributable tarball:

```bash
# Requires network access to download yt-dlp
sh linux/build.sh --channel nightly

# Skip yt-dlp download (use system yt-dlp)
sh linux/build.sh --channel nightly --no-ytdlp
```

The tarball is written to `dist/YOMU-Player-<version>-linux-x64.tar.gz`.

## Alternative installation methods

### Distrobox / Toolbox (for immutable systems)

On immutable systems like Bazzite, Fedora Silverblue, or openSUSE MicroOS, you can run YOMU Player inside a Distrobox container. This keeps .NET and VLC dependencies separate from your host.

**Create a container:**

```bash
# Using Distrobox
distrobox create --name yomu --image fedora:40
distrobox enter yomu

# Or using Toolbox (Fedora Silverblue/Kinoite)
toolbox create yomu
toolbox enter yomu
```

**Inside the container:**

```bash
# Install dependencies
sudo dnf install vlc-libs dotnet-sdk-8.0

# Clone and build (or extract pre-built tarball)
git clone https://github.com/kabouls/YOMU-Player.git
cd YOMU-Player
git checkout linux-port
dotnet build YomuPlayer.Linux.sln -c Release

# Run
./src/YomuPlayer.Avalonia/bin/Release/net8.0/linux-x64/YomuPlayer
```

**Notes:**

- Audio flows through the host's PipeWire/PulseAudio automatically
- D-Bus and MPRIS work across the container boundary
- The app appears in your host's application launcher if you create a desktop entry

### Flatpak

Flatpak packages are not currently available. They are planned for a future release. Once available, installation would be:

```bash
flatpak install flathub io.github.kabouls.YOMUPlayer
```

### AppImage

AppImage packages are not currently provided. Only portable `.tar.gz` archives are available from the [nightly release](https://github.com/kabouls/YOMU-Player/releases/tag/nightly).

### NixOS

NixOS users can build from source using the .NET 8 SDK from nixpkgs:

```nix
# In your configuration.nix or a shell.nix
{ pkgs ? import <nixpkgs> {} }:

pkgs.mkShell {
  buildInputs = with pkgs; [
    dotnet-sdk_8
    vlc
    yt-dlp
  ];
}
```

Then build as described in the "Building from source" section. Note that LibVLC may require additional configuration to find the correct plugins path.

## In-app updates on Linux

YOMU Player supports in-app updates on Linux. The update mechanism:

1. **Checks for updates** on launch (or manually from Profile)
2. **Downloads** the new tarball from GitHub releases
3. **Verifies SHA-256** hash against the published manifest
4. **Extracts and replaces** the current installation
5. **Restarts** the app

**Update channels:**

- **Nightly:** Checks `nightly.json` for the latest rolling build
- **Stable:** Checks `stable.json` for tagged releases (Linux stable not yet available)

**Channel switching:**

Switch between channels in **Profile → Update channel**. Changing channels triggers an update check immediately.

**Manual update check:**

Go to **Profile → Check for updates**. If an update is available, you'll see the version and changelog before confirming.

**Offline updates:**

If you download the tarball manually, place it next to your existing installation and restart. YOMU will detect and offer to apply it.

## GPU and rendering considerations

YOMU Player uses Avalonia UI with the Skia rendering backend. Most systems work without any configuration.

### Forcing software rendering

If you experience GPU rendering issues (artifacts, crashes, blank windows), you can force software rendering:

```bash
# Avalonia Skia software rendering
AVALONIA_SKIA_RENDERER=software YomuPlayer

# Or use LLVMpipe (Mesa software rasterizer)
LIBGL_ALWAYS_SOFTWARE=1 YomuPlayer
```

### Known GPU driver issues

- **NVIDIA + Wayland:** Some NVIDIA driver versions have issues with hardware acceleration on Wayland. Try the software rendering flags above or use XWayland: `GDK_BACKEND=x11 YomuPlayer`
- **Older Intel GPUs:** May require `MESA_LOADER_DRIVER_OVERRIDE=iris` for best performance
- **VMware/VirtualBox:** Software rendering is recommended

### Checking your renderer

To see which rendering backend is in use:

```bash
AVALONIA_LOGGING=1 YomuPlayer 2>&1 | grep -i skia
```

## SELinux considerations (Fedora/Bazzite)

On SELinux-enforced systems like Fedora Workstation and Bazzite, YOMU Player should work without additional configuration. However, if you encounter AVC denials:

### Common SELinux issues

1. **yt-dlp execution denied:**

   The bundled yt-dlp binary may trigger an execmem denial. To resolve:

   ```bash
   # Check for denials
   ausearch -m avc -ts recent | grep yt-dlp

   # If needed, allow execmem for the app
   audit2allow -a -M yomu_ytdlp
   sudo semodule -i yomu_ytdlp.pp
   ```

2. **Network connections:**

   If network access is denied, check:

   ```bash
   # Allow network connections for user apps
   setsebool -P unconfined_mozilla_plugin_transition 0
   ```

3. **File context issues:**

   If you extract the tarball to a non-standard location:

   ```bash
   # Reset file contexts
   restorecon -Rv ~/Applications/YOMU-Player
   ```

### Running in permissive mode for testing

To identify whether SELinux is the cause of an issue:

```bash
# Temporarily set to permissive (reverts on reboot)
sudo setenforce 0

# Reproduce the issue, then restore
sudo setenforce 1
```

## Desktop environment specifics

### GNOME

YOMU works best on GNOME with full MPRIS integration in the shell. Media controls appear in the quick settings panel and notifications.

### KDE Plasma

KDE users get MPRIS integration in the system tray media player widget. Global shortcuts via the XDG portal are currently blocked by KDE returning `NotAllowed`. Use in-app keyboard shortcuts instead.

### Xfce

MPRIS works with the Xfce PulseAudio plugin. Install `xfce4-pulseaudio-plugin` for media controls in the panel.

### Sway / Hyprland (Wayland compositors)

YOMU runs natively on Wayland compositors. MPRIS works through `swayosd-client` or `eww` widgets. For screen capture/thumbnails, ensure `xdg-desktop-portal-wlr` (Sway) or `xdg-desktop-portal-hyprland` (Hyprland) is configured.

### i3 / bspwm (X11 tiling window managers)

Standard X11 support. MPRIS works with `playerctl` or status bar widgets like `polybar` with the mpris module.

## Post-installation notes

### D-Bus and MPRIS integration

YOMU Player integrates with your desktop's media controls through MPRIS (Media Player Remote Interfacing Specification). This enables:

- Media controls in your desktop's notification area or volume flyout
- Media key handling (play/pause, next, previous)
- Display of current track in the desktop shell

**Requirements:**

- A D-Bus session bus (standard on all modern desktop environments)
- A desktop environment that implements MPRIS (GNOME, KDE, Xfce, etc.)

MPRIS works automatically on Wayland and X11 with a running D-Bus session. No manual configuration is required.

To verify MPRIS is working:

```bash
# List MPRIS players
gdbus call --session --dest org.freedesktop.DBus --object-path /org/freedesktop/DBus \
    --method org.freedesktop.DBus.ListNames | grep mpris
```

You should see `org.mpris.MediaPlayer2.YomuPlayer` when YOMU Player is running.

### Wayland considerations

YOMU Player runs on both X11 and Wayland. On Wayland:

- The app uses the native Wayland backend when available.
- Window decorations follow your desktop environment's settings.
- Screen capture for visualizers or thumbnails may require portal permissions.

To force XWayland (X11 compatibility mode):

```bash
GDK_BACKEND=x11 YomuPlayer
```

### OAuth sign-in

Google sign-in uses OAuth with PKCE and opens your default browser. The flow:

1. Click **Sign in with Google** in the Library or Profile page.
2. Your browser opens to Google's authorization page.
3. Approve access (the app never sees your password).
4. Google redirects back to a loopback URL the app is listening on.
5. The app exchanges the authorization code for tokens.

**Token storage:**

On Linux, tokens are stored using the freedesktop Secret Service (e.g., GNOME Keyring, KWallet). If no secret service is available, the app falls back to storing tokens in a file with restricted permissions (`0600`) in the data directory.

**OAuth client configuration:**

Pre-built releases include the OAuth client configuration. If you're building from source without `google-client.json`, the app will prompt you to create your own OAuth client. See [Google sign-in setup](../google-signin.md) for details.

### YouTube Music cookie sign-in (Home personalization)

YouTube Music's InnerTube API does not accept OAuth tokens for personalized Home shelves. For personalized recommendations on the Home page, you can connect a YouTube Music cookie:

1. Open your browser and sign into YouTube Music (`music.youtube.com`).
2. Copy the `__Secure-3PAPISID` cookie value.
3. In YOMU Player, go to **Profile → Connect YouTube Music cookie**.
4. Paste the cookie value and save.

This is an alternative to Google sign-in for Home personalization. It does not enable library features (Liked Music, playlists). Library features require full Google sign-in.

**Note:** This feature is implemented but not fully verified across all desktop environments and YouTube Music configurations.

### Backup and restore

YOMU Player for Linux includes a backup feature that saves:

- Settings
- Playback history
- Sleep timer progress
- Equalizer presets

**Backups exclude:**

- OAuth tokens and credentials (security)
- YouTube Music cookies

To create a backup: **Profile → Backup data**

To restore: **Profile → Restore from backup**

## Troubleshooting

### No audio / "could not resolve stream"

1. **Check LibVLC is installed:**

```bash
ldconfig -p | grep libvlc
```

You should see `libvlc.so.5` listed. If not, install your distribution's VLC or LibVLC package.

2. **Check your audio backend:**

```bash
# PipeWire
pactl info

# PulseAudio (if not using PipeWire)
pulseaudio --check -v
```

3. **Check yt-dlp is available:**

```bash
# If using the bundled yt-dlp
ls -l ~/Applications/YOMU-Player/yt-dlp

# If using system yt-dlp
which yt-dlp
```

### MPRIS not working

1. **Verify D-Bus session:**

```bash
echo $DBUS_SESSION_BUS_ADDRESS
```

This should be set. If it's empty, your desktop environment may not be launching correctly.

2. **Check for conflicting MPRIS implementations:**

Some media player daemons or browser extensions can interfere. List active MPRIS players:

```bash
dbus-send --session --print-reply --dest=org.freedesktop.DBus /org/freedesktop/DBus \
    org.freedesktop.DBus.ListNames | grep mpris
```

### OAuth sign-in fails

1. **"This site can't be reached" after approving in browser:**

The app's loopback listener was blocked or closed. Keep the app open during sign-in and try again. Check `log.txt` for errors.

2. **"Access denied" error:**

Your Google account is not a test user of the OAuth app. If you're building from source, add your account as a test user in the Google Cloud Console. If you're using a pre-built release, report this as a bug.

3. **Token not stored / sign-in required every launch:**

The secret service (GNOME Keyring, KWallet) may not be running or may be locked. Ensure your keyring is unlocked.

### Cookie sign-in not working

1. **Home page still shows generic content:**

The cookie may have expired or the `__Secure-3PAPISID` value may be incorrect. Re-copy the cookie from your browser.

2. **Cookie rejected:**

YouTube Music may have changed authentication requirements. Check for updates to YOMU Player.

### High memory usage

YOMU Player is designed to be lightweight. If you see unexpectedly high memory:

1. **Lite mode:** Switch to Lite mode (small mini-player) to release the main page and caches.
2. **Check for memory leaks:** Restart the app and monitor memory over time. Report persistent leaks.

### Application doesn't start

1. **Check for missing dependencies:**

```bash
ldd ~/Applications/YOMU-Player/YomuPlayer | grep "not found"
```

Any "not found" lines indicate missing libraries.

2. **Check the log file:**

```bash
# Portable install
cat ~/Applications/YOMU-Player/data/log.txt 2>/dev/null || cat ~/.local/share/YomuPlayer/log.txt
```

3. **Run from terminal to see startup errors:**

```bash
~/Applications/YOMU-Player/YomuPlayer 2>&1 | head -50
```

## Known limitations

- **Linux stable releases:** Planned but not yet available. Linux builds are nightly-only.
- **Global shortcuts via XDG portal:** Implemented but experimental. Currently blocked by the KDE portal backend returning `NotAllowed`. Works on GNOME.
- **Home personalization without cookie:** Requires connecting a YouTube Music cookie. Anonymous Home access is available but shows generic content.

## Getting help

- **Issues:** [GitHub Issues](https://github.com/kabouls/YOMU-Player/issues)
- **Log file:** `data/log.txt` in the app directory (portable) or `~/.local/share/YomuPlayer/log.txt`

When reporting issues, include:

- Distribution and version
- Desktop environment (GNOME, KDE, etc.)
- LibVLC version (`vlc --version`)
- Relevant log excerpts from `log.txt`
