# Eye Protection

A small, classic desktop app that shows a full-screen focus break on a schedule.
While a break is active, the keyboard and mouse are blocked, the taskbar is
covered/hidden, and every other process keeps running untouched.

Built with **.NET 10 + Avalonia 11**, packaged as a single Windows `.exe` and a
Debian/Ubuntu `.deb`.

![Eye Protection settings](docs/screenshot-settings.png)

![Eye Protection lock screen](docs/screenshot-lock.png)

> The screenshots are captured from the running application.

---

## Features

- **Scheduled breaks** — lock the screen every *X* minutes for *Y* seconds.
- **Full-screen lock** — centered slogan, countdown, and a subtle progress bar.
- **Editable everything** — slogan, interval, break length, and background color.
- **Input lock** — keyboard, mouse, and Windows taskbar are blocked during the break.
- **Nothing is killed** — builds, downloads, music, and other processes keep running.
- **System tray / top bar** — close the settings window and the app keeps working
  in the tray. On Ubuntu GNOME (including Wayland) a top-bar menu can open
  settings, pause, test a break, change theme, and pick break colors.
- **Start with the system** — optional per-user login entry.
- **Single instance** — launching the app again reopens the settings window.
- **Multi-monitor** — one lock window per screen (best effort on mixed-DPI setups).
- **Safe defaults** — 20 minutes of work, 20 seconds of rest.
- **Sleep-aware** — a break missed because the machine was asleep is skipped, not
  fired immediately on wake.

## Requirements

### Windows
- Windows 10 or 11, x64.
- No administrator rights required.
- The built `.exe` is self-contained; the .NET runtime does not need to be installed.

### Linux
- Debian/Ubuntu, x64.
- An **X11** desktop session for strict input locking.
- Wayland is supported for the overlay only; compositors do not allow a normal
  application to capture the keyboard and mouse globally. The app shows a warning
  in Settings when it detects Wayland.

---

## Build

The build scripts need the **.NET 10 SDK**. NuGet restore requires internet access
on the first build.

| Shell | Command |
| --- | --- |
| Windows `cmd` | `build win`, `build linux`, `build all` |
| Windows PowerShell | `.\build win`, `.\build linux`, `.\build all` |
| Linux / macOS | `./build win`, `./build linux`, `./build all` |

- `build win` → portable Windows `.exe` and, when Inno Setup 6 is installed, a
  full Windows installer.
- `build linux` → `.deb` package. Cross-building the `.deb` on Windows works.
- `build all` → both.

If you copy the sources to Linux without git, mark the shell scripts executable
first:

```bash
chmod +x build build.sh
```

### Outputs

```text
artifacts/
  windows/
    eye_protection.exe                  portable single-file app
    EyeProtection-<version>-setup.exe  installer (if Inno Setup 6 is available)
  linux/
    eye-protection_<version>_amd64.deb Debian package
```

The Windows installer is built automatically when `ISCC.exe` is found on `PATH`
or in the usual Inno Setup 6 install locations. The portable `.exe` always works
without installing anything.

---

## Install and uninstall

### Windows

Portable:

1. Run `artifacts/windows/eye_protection.exe`.
2. Settings are stored per user in `%APPDATA%\eye_protection\settings.json`.

Installer:

1. Run the Setup.exe under `artifacts/windows/`.
2. It installs per user and adds Start Menu/desktop shortcuts.
3. Uninstall through **Settings → Apps → Eye Protection**, or the Start Menu
   uninstall shortcut.

The uninstaller removes the application. Personal settings and logs are left in
`%APPDATA%\eye_protection`; delete that folder to remove them too.

### Debian / Ubuntu

Double-click the `.deb` under `artifacts/linux/` in the file manager, or:

```bash
./installer/linux/install.sh
# or: sudo apt install ./artifacts/linux/eye-protection_*_amd64.deb
```

A newer `.deb` replaces the older package in place. Colors, themes, package
ids, and panel commands are defined once in `shared/product.json`.

Launch **Eye Protection** from the application menu, or run:

```bash
eye_protection
```

Uninstall:

```bash
sudo apt remove eye-protection
```

Remove personal settings/logs as well:

```bash
rm -rf ~/.config/eye_protection
```

`apt purge` additionally removes per-user autostart entries created by the app.
It does not delete personal settings files.

---

## Using the app

- **Lock every** — minutes between breaks (`1`–`480`).
- **Keep it locked for** — seconds per break (`3`–`600`).
- **Message** — the large centered text on the lock screen.
- **Background color** — swatches or a custom `#RRGGBB` value.
- **Start with the system** — adds or removes the per-user login entry.
- **Pause / Resume** — stops or restarts the schedule without quitting.
- **Lock now** — starts a break immediately.
- **Quit** — fully exits the app (also available from the tray menu).

Closing the settings window hides it to the tray; it does not quit. Start the
application again to bring the settings window back.

### Configuration

Settings are plain JSON, written atomically:

```json
{
  "schemaVersion": 1,
  "slogan": "You are focusing too much",
  "intervalMinutes": 20,
  "lockDurationSeconds": 20,
  "backgroundColor": "#000000",
  "startWithSystem": false
}
```

Locations:

- Windows: `%APPDATA%\eye_protection\settings.json`
- Linux: `~/.config/eye_protection/settings.json`
- Logs: `eye_protection.log` next to the settings file.

Invalid values are clamped to safe ranges. A corrupt file is backed up and
replaced with defaults.

---

## How the lock works

### Windows

- A borderless, topmost window per monitor displays the break.
- Low-level `WH_KEYBOARD_LL` and `WH_MOUSE_LL` hooks swallow keyboard and mouse
  events while the break is active.
- `Shell_TrayWnd` / `Shell_SecondaryTrayWnd` are hidden during the break and
  restored afterward.
- Hooks are removed and the taskbar is restored when the countdown ends, when the
  app quits, and through process-exit/unhandled-exception handlers.

### Linux

- The break window is fullscreen/topmost on every monitor.
- On X11, `XGrabKeyboard` and `XGrabPointer` capture input for the break.
- If the grabs fail, the overlay stays visible and the failure is logged and
  surfaced as a warning.
- Wayland compositors do not permit global grabs; only the overlay is shown.

### What cannot be blocked

These are operating-system boundaries, not app bugs:

- **Windows `Ctrl+Alt+Del`** and the secure desktop / UAC prompt.
- **Wayland compositor shortcuts** and global gestures.
- Operating-system-level accessibility tools running with higher privileges.
- Pulling the power cord, switching TTYs, or killing the process.

Eye Protection is a focus tool, not a parental-control or security product.

### Emergency recovery

- The break always ends after the configured number of seconds.
- On Windows, `Ctrl+Alt+Del` opens the secure desktop, where you can sign out or
  open Task Manager.
- On Linux, switch to a TTY (`Ctrl+Alt+F2`) and kill the process if needed.
- If the Windows taskbar does not return after an abnormal crash, restart
  `explorer.exe` or sign out and back in.

---

## Multi-monitor and DPI

A lock window is created per screen. The primary screen uses Avalonia fullscreen;
secondary screens use borderless, topmost windows positioned over each monitor.
Mixed-DPI layouts are best effort because window positions are specified in
physical pixels while sizes are in logical units.

---

## Project layout

```text
src/EyeProtection/
  Program.cs                 entry point, single-instance IPC
  App.axaml(.cs)             application theme and startup wiring
  Models/                    settings model
  Services/
    AppController.cs         coordinates timer, tray, settings, lock
    FocusTimerService.cs     schedule state machine and countdown ticks
    LockManager.cs           multi-monitor lock window lifecycle
    SettingsService.cs       atomic JSON persistence
    StartupService.cs        Windows Run key / Linux XDG autostart
    Platform/                Win32 hooks, X11 grabs, fallbacks
  ViewModels/                settings and lock-screen view models
  Views/                     Avalonia windows
tools/DebPacker/             cross-platform .deb writer (no dpkg-deb needed)
shared/product.json          single source for colors, themes, ids, commands
scripts/package-linux.sh     Linux .deb packaging (used by ./build and build.ps1)
scripts/render_product.py    renders the GNOME extension from product.json
installer/windows/           Inno Setup script
build, build.sh, build.ps1   build wrappers
```

---

## Development

```bash
dotnet build EyeProtection.sln -c Debug
dotnet run --project src/EyeProtection/EyeProtection.csproj
```

Useful flags:

- `--minimized` (`-m`) — start hidden in the tray (used by autostart).

### Packaging notes

- The Windows app is published self-contained, single-file, and not trimmed.
- The Linux app is published self-contained for `linux-x64`.
- `tools/DebPacker` writes a valid `ar` archive with `control.tar.gz` and
  `data.tar.gz`, including `md5sums` and maintainer scripts, so `.deb` files can
  be produced on Windows without WSL or `dpkg-deb`.

---

## License

MIT — see [LICENSE](LICENSE).
