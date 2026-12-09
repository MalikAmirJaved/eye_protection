#!/usr/bin/env bash
# Builds the Debian package from shared/product.json + VERSION.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"

RENDER="$ROOT/scripts/render_product.py"
PRODUCT="$ROOT/shared/product.json"
ARTIFACTS="${ARTIFACTS:-$ROOT/artifacts}"
VERSION="${VERSION:-}"

if [[ -z "$VERSION" ]]; then
    if [[ ! -f "$ROOT/VERSION" ]]; then
        echo "Missing VERSION file at repo root." >&2
        exit 1
    fi
    VERSION="$(tr -d '[:space:]' < "$ROOT/VERSION")"
fi
if [[ -z "$VERSION" ]]; then
    echo "Could not read Version from VERSION." >&2
    exit 1
fi

if [[ ! -f "$PRODUCT" ]]; then
    echo "Missing $PRODUCT" >&2
    exit 1
fi

package_name="$("$RENDER" get packageName)"
executable_name="$("$RENDER" get executableName)"
display_name="$("$RENDER" get displayName)"
icon_name="$("$RENDER" get iconName)"
install_lib_dir="$("$RENDER" get installLibDir)"
extension_uuid="$("$RENDER" get extensionUuid)"
app_indicator_uuid="$("$RENDER" get appIndicatorUuid)"

publish_dir="$ARTIFACTS/.publish/linux-x64"
deb_root="$ARTIFACTS/.deb-root"
linux_dir="$ARTIFACTS/linux"
gnome_ext_dst="$deb_root/usr/share/gnome-shell/extensions/$extension_uuid"

if [[ ! -f "$publish_dir/$executable_name" ]]; then
    echo "Expected published binary at $publish_dir/$executable_name" >&2
    exit 1
fi

rm -rf "$deb_root"
mkdir -p \
    "$deb_root/DEBIAN" \
    "$deb_root/usr/bin" \
    "$deb_root$install_lib_dir" \
    "$deb_root/usr/share/applications" \
    "$deb_root/usr/share/icons/hicolor/scalable/apps" \
    "$deb_root/usr/share/icons/hicolor/symbolic/apps" \
    "$deb_root/usr/share/icons/hicolor/256x256/apps" \
    "$deb_root/usr/share/doc/$package_name"

cp -a "$publish_dir/." "$deb_root$install_lib_dir/"

cat > "$deb_root/usr/bin/$executable_name" <<LAUNCHER
#!/bin/sh
exec $install_lib_dir/$executable_name "\$@"
LAUNCHER

cat > "$deb_root/usr/share/applications/$package_name.desktop" <<DESKTOP
[Desktop Entry]
Type=Application
Name=$display_name
Comment=Scheduled focus breaks with a locked screen
Exec=$install_lib_dir/$executable_name
Icon=$icon_name
Terminal=false
Categories=Utility;
Keywords=focus;break;eyes;screen;lock;tray;
StartupNotify=false
StartupWMClass=$executable_name
X-GNOME-UsesNotifications=true
DESKTOP

cp src/EyeProtection/Assets/eye_protection.svg \
    "$deb_root/usr/share/icons/hicolor/scalable/apps/$icon_name.svg"
cp src/EyeProtection/Assets/eye-protection-symbolic.svg \
    "$deb_root/usr/share/icons/hicolor/symbolic/apps/${icon_name}-symbolic.svg"
cp src/EyeProtection/Assets/icon.png \
    "$deb_root/usr/share/icons/hicolor/256x256/apps/$icon_name.png"
cp README.md "$deb_root/usr/share/doc/$package_name/README.md"
cp LICENSE "$deb_root/usr/share/doc/$package_name/copyright"

python3 "$RENDER" render-extension "$gnome_ext_dst" >/dev/null
# Keep a generated copy next to the templates for local inspection.
python3 "$RENDER" render-extension "$ROOT/installer/linux/gnome-shell-extension/$extension_uuid" >/dev/null

installed_kb="$(du -sk "$deb_root" | awk '{print $1}')"

cat > "$deb_root/DEBIAN/control" <<CONTROL
Package: $package_name
Version: $VERSION
Section: utils
Priority: optional
Architecture: amd64
Maintainer: $display_name <maintainer@$package_name.local>
Installed-Size: $installed_kb
Depends: libc6 (>= 2.31), libstdc++6, libx11-6, libxrandr2, libxi6, libxcursor1, libxext6, libfontconfig1, libfreetype6, libice6, libsm6, libgl1, libegl1, libdbus-1-3, zlib1g
Recommends: gnome-shell-extension-appindicator | gnome-shell-extension-ubuntu-appindicators
Replaces: $package_name (<< $VERSION)
Breaks: $package_name (<< $VERSION)
Description: Scheduled focus breaks with a locked screen
 $display_name shows a full-screen break at a configurable interval.
 During the break it blocks keyboard and mouse input on Windows and X11
 while leaving all running applications untouched. On GNOME it installs a
 top-bar menu for pause, test breaks, colors, and settings.
CONTROL

cat > "$deb_root/DEBIAN/preinst" <<MAINTAINER
#!/bin/sh
set -e
if command -v pkill >/dev/null 2>&1; then
    pkill -x $executable_name 2>/dev/null || true
    pkill -f '$install_lib_dir/$executable_name' 2>/dev/null || true
    sleep 0.4
fi
exit 0
MAINTAINER

cat > "$deb_root/DEBIAN/prerm" <<MAINTAINER
#!/bin/sh
set -e
if command -v pkill >/dev/null 2>&1; then
    pkill -x $executable_name 2>/dev/null || true
    pkill -f '$install_lib_dir/$executable_name' 2>/dev/null || true
fi
exit 0
MAINTAINER

cat > "$deb_root/DEBIAN/postinst" <<MAINTAINER
#!/bin/sh
set -e

if command -v update-desktop-database >/dev/null 2>&1; then
    update-desktop-database -q /usr/share/applications || true
fi

if command -v gtk-update-icon-cache >/dev/null 2>&1; then
    gtk-update-icon-cache -q -t -f /usr/share/icons/hicolor || true
fi

enable_for_user() {
    user="\$1"
    uid="\$(id -u "\$user" 2>/dev/null || true)"
    [ -n "\$uid" ] || return 0
    runtime="/run/user/\$uid"
    [ -d "\$runtime" ] || return 0

    runuser -u "\$user" -- env \\
        XDG_RUNTIME_DIR="\$runtime" \\
        DBUS_SESSION_BUS_ADDRESS="unix:path=\$runtime/bus" \\
        gnome-extensions enable $app_indicator_uuid >/dev/null 2>&1 || true

    runuser -u "\$user" -- env \\
        XDG_RUNTIME_DIR="\$runtime" \\
        DBUS_SESSION_BUS_ADDRESS="unix:path=\$runtime/bus" \\
        gnome-extensions enable $extension_uuid >/dev/null 2>&1 || true
}

if [ "\$(id -u)" -eq 0 ]; then
    for home in /home/*; do
        [ -d "\$home" ] || continue
        user="\$(basename "\$home")"
        id "\$user" >/dev/null 2>&1 || continue
        enable_for_user "\$user"
    done
fi

exit 0
MAINTAINER

cat > "$deb_root/DEBIAN/postrm" <<MAINTAINER
#!/bin/sh
set -e

if [ "\$1" = "purge" ] || [ "\$1" = "remove" ]; then
    for dir in /root/.config/autostart /home/*/.config/autostart; do
        if [ -d "\$dir" ]; then
            rm -f "\$dir/$package_name.desktop"
        fi
    done

    for dir in /root/.config/systemd/user /home/*/.config/systemd/user; do
        if [ -d "\$dir" ]; then
            rm -f "\$dir/$package_name.service"
        fi
    done
fi

if command -v update-desktop-database >/dev/null 2>&1; then
    update-desktop-database -q /usr/share/applications || true
fi

if command -v gtk-update-icon-cache >/dev/null 2>&1; then
    gtk-update-icon-cache -q -t -f /usr/share/icons/hicolor || true
fi

exit 0
MAINTAINER

dotnet build "$ROOT/tools/DebPacker/DebPacker.csproj" -c Release -v quiet

mkdir -p "$linux_dir"
rm -f "$linux_dir"/"${package_name}"_*.deb
deb_path="$linux_dir/${package_name}_${VERSION}_amd64.deb"
dotnet "$ROOT/tools/DebPacker/bin/Release/net10.0/debpacker.dll" "$deb_root" "$deb_path" "$VERSION"
echo "Linux package: $deb_path"
