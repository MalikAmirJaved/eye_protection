#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
RENDER="$ROOT/scripts/render_product.py"
PACKAGE_NAME="$("$RENDER" get packageName)"
EXTENSION_UUID="$("$RENDER" get extensionUuid)"
APP_INDICATOR_UUID="$("$RENDER" get appIndicatorUuid)"

DEB="$(ls -1 "$ROOT"/artifacts/linux/"${PACKAGE_NAME}"_*_amd64.deb 2>/dev/null | sort -V | tail -n 1 || true)"

if [[ -z "$DEB" || ! -f "$DEB" ]]; then
    echo "No package found. Build one first with: ./build linux" >&2
    exit 1
fi

echo "Installing $(basename "$DEB") (replaces any older $PACKAGE_NAME package)..."
sudo apt-get install -y --reinstall "$DEB"

if command -v gnome-extensions >/dev/null 2>&1; then
    gnome-extensions enable "$APP_INDICATOR_UUID" >/dev/null 2>&1 || true
    gnome-extensions enable "$EXTENSION_UUID" >/dev/null 2>&1 || true
fi

echo
echo "Installed. Launch from the app menu, or run the package binary."
echo "On GNOME, look for the top-bar icon. Log out/in once if the panel menu is missing."
