# Eye Protection

A small desktop app that shows a full-screen focus break on a schedule.
While a break is active, the keyboard and mouse are blocked where the OS
allows, the desktop is covered, and every other process keeps running.

Built with **.NET 10 + Avalonia 11**. Ships as a Windows `.exe` / Setup installer
and a Debian/Ubuntu `.deb`.

![Eye Protection settings](docs/screenshot-settings.png)

![Eye Protection lock screen](docs/screenshot-lock.png)

> Screenshots are from the running application.

**Context for humans and agents**

| Doc | Purpose |
| --- | --- |
| [PRODUCT.md](PRODUCT.md) | Who it is for, what it does, constraints |
| [DESIGN.md](DESIGN.md) | Visual system (settings + break screen) |
| [AGENTS.md](AGENTS.md) | Source-of-truth map for contributors / AI |
| [shared/product.json](shared/product.json) | Colors, themes, package ids, IPC commands |

---

## Features

- **Scheduled eye breaks** — every *X* minutes for *Y* seconds.
- **Scheduled body breaks** — a longer walk break every *Y* hours for *X* minutes.
- **No overlapping breaks** — if an eye break and a body break are due together, one waits for the other to finish.
- **Full-screen lock** — slogan, countdown, progress bar; one window per monitor.
- **Editable break screens** — separate message, background (swatches, color picker, hex), and optional text color for eye and body breaks.
- **Appearance** — System / Dark / Light for the settings window (does not recolor the break).
- **Input lock** — Windows hooks; X11 grabs. Wayland gets the overlay + a clear warning.
- **Tray / top bar** — pause, test eye break, test body break, theme, colors, settings, quit. GNOME panel menu on Ubuntu.
- **Start at sign-in** — Windows Run key, Linux XDG + systemd user unit, macOS LaunchAgent.
- **Single instance** — a second launch (or `--command=…`) talks to the running app.
- **Sleep-aware** — a break missed while asleep is skipped, not fired on wake.
- **Safe defaults** — 20 minutes work / 20 seconds rest for eyes; 2 hours work / 2 minutes walking for the body.

---

## Requirements

### Windows

- Windows 10 or 11, x64.
- No administrator rights required.
- Self-contained build; .NET runtime not required on the target machine.

### Linux

- Debian/Ubuntu, x64.
- **X11** for strict input locking.
- **Wayland** (e.g. Ubuntu GNOME): overlay and tray/top-bar controls work; global grabs do not.
- Top-bar tray icons need AppIndicators (the package recommends / enables the Ubuntu extension when possible).

---

## Build

Needs the **.NET 10 SDK**. First NuGet restore needs network.

| Shell | Command |
| --- | --- |
| Windows `cmd` | `build win`, `build linux`, `build all`, `build release` |
| Windows PowerShell | `.\build win`, `.\build linux`, `.\build all`, `.\build release` |
| Linux / macOS | `./build win`, `./build linux`, `./build all`, `./build release` |

If scripts are not executable after a plain copy:

```bash
chmod +x build build.sh scripts/*.sh scripts/*.py installer/linux/install.sh
```

Version comes from the repo-root `VERSION` file. Shared names/colors/commands come from `shared/product.json`.

```bash
./build release   # build both platforms and publish a GitHub Release (needs gh auth)
```

### Outputs

```text
artifacts/
  windows/
    eye_protection.exe
    EyeProtection-<version>-setup.exe   # when Inno Setup 6 is available
  linux/
    eye-protection_<version>_amd64.deb
```

---

## Install and uninstall

### Windows

**Portable:** run `artifacts/windows/eye_protection.exe`.  
Settings: `%APPDATA%\eye_protection\settings.json`.

**Installer:** run Setup under `artifacts/windows/`. Uninstall from Settings → Apps or the Start Menu shortcut. Personal settings/logs stay until you delete that AppData folder.

Re-running Setup (upgrade or reinstall) **stops a running instance for you** — no need to quit from the tray first. The uninstaller does the same before removing files.

### Debian / Ubuntu

```bash
./installer/linux/install.sh
# or: sudo apt install ./artifacts/linux/eye-protection_*_amd64.deb
```

A newer `.deb` **replaces** the older package (same name). Maintainer scripts stop any running instance first so you do not keep two copies.

```bash
eye_protection                 # launch
sudo apt remove eye-protection # uninstall
sudo apt purge eye-protection  # also drops autostart entries
rm -rf ~/.config/eye_protection
```

---

## Using the app

| Control | Behavior |
| --- | --- |
| Eye health: work / rest | Minutes between eye breaks; seconds locked |
| Eye break message | Centered text during an eye break |
| Break background / message color | Eye break swatches, picker, or `#RRGGBB`; optional text color |
| Body health: work / rest | Hours between body breaks; minutes locked |
| Body break message | Centered text during a body break |
| Body background / message color | Separate body break swatches, picker, or `#RRGGBB` |
| Body health toggle | Turns the body schedule on or off |
| Test body break | Starts a body break immediately |
| Appearance | System / Dark / Light (settings only; saved immediately) |
| Start when you sign in | Saved immediately |
| Pause / Eye break now / Save / Quit | Schedule control and persistence |

Closing settings hides to the tray / top bar; it does not quit.

### Tray and GNOME top bar

- Open settings, Pause/Resume, Test eye break now, Test body break now
- Appearance submenu, Break color submenu
- Start at sign-in on/off, Quit

### CLI / second-instance commands

```bash
eye_protection --minimized
eye_protection --command=show
eye_protection --command=toggle-pause
eye_protection --command=lock-now
eye_protection --command=body-break-now
eye_protection --command=quit
eye_protection --command=set-theme:dark
eye_protection --command=set-background:#211609
eye_protection --command=set-startup:1
```

Exact command verbs are defined in `shared/product.json`.

### Configuration

```json
{
  "schemaVersion": 2,
  "slogan": "You are focusing too much",
  "intervalMinutes": 20,
  "lockDurationSeconds": 20,
  "backgroundColor": "#000000",
  "foregroundColor": "",
  "theme": "system",
  "startWithSystem": false,
  "bodyBreakEnabled": true,
  "bodyIntervalHours": 2,
  "bodyDurationMinutes": 2,
  "bodySlogan": "For body health, you should probably take a short walk of 2 minutes.",
  "bodyBackgroundColor": "#0C1B14",
  "bodyForegroundColor": ""
}
```

- Windows: `%APPDATA%\eye_protection\settings.json`
- Linux / macOS: `~/.config/eye_protection/settings.json`
- Log: `eye_protection.log` beside settings

Invalid values are clamped. A corrupt file is backed up and replaced with defaults. Empty `foregroundColor` / `bodyForegroundColor` means automatic contrast.

---

## How the lock works

Eye breaks and body breaks share one full-screen lock. If both are due at the
same time, the second waits until the first break ends; they never stack.

### Windows

Borderless topmost window per monitor; low-level keyboard/mouse hooks; taskbar windows hidden for the break and restored after. Hooks are cleared on countdown end, quit, and process-exit handlers.

### Linux

Fullscreen/topmost overlay per monitor. On X11, `XGrabKeyboard` / `XGrabPointer` (with size-fit workarounds for XWayland). Wayland: overlay only.

### What cannot be blocked

OS boundaries, not app bugs: Windows `Ctrl+Alt+Del` / secure desktop; Wayland compositor shortcuts; higher-privilege accessibility tools; power / TTY / kill.

Eye Protection is a focus tool, not a parental-control or security product.

### Emergency recovery

Breaks end when the timer ends. Windows: `Ctrl+Alt+Del`. Linux: TTY (`Ctrl+Alt+F2`) and stop the process. If the Windows taskbar sticks after a crash, restart `explorer.exe` or sign out.

---

## Project layout

```text
PRODUCT.md / DESIGN.md / AGENTS.md
shared/product.json              single source for colors, themes, ids, commands
VERSION                          version
Directory.Build.props            reads VERSION for assemblies
src/EyeProtection/
  Program.cs                     entry, single-instance IPC
  App.axaml(.cs)                 theme dictionaries + startup
  Models/                        AppSettings, ProductCatalog
  Services/                      timer, lock, tray, settings, startup, Linux panel helpers
  ViewModels/  Views/            settings + lock UI
installer/linux/
  install.sh
  gnome-shell-extension/         templates → generated extension
installer/windows/               Inno Setup
scripts/package-linux.sh         .deb packaging
scripts/render_product.py        extension render from product.json
tests/EyeProtection.Tests/       scheduler, settings, and break-context tests
tools/DebPacker/                 ar/.deb writer (no dpkg-deb required)
build, build.sh, build.ps1
docs/                            screenshots
```

---

## Development

```bash
dotnet build EyeProtection.sln -c Debug
dotnet test EyeProtection.sln -c Debug
dotnet run --project src/EyeProtection/EyeProtection.csproj
dotnet run --project src/EyeProtection/EyeProtection.csproj -- --minimized
```

Change presets or IPC names in `shared/product.json`, then rebuild. Do not duplicate those lists in C# or the GNOME extension by hand.

---

## License

MIT — see [LICENSE](LICENSE).
