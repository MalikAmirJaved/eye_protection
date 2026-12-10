# Agent context

Read this before changing Eye Protection. Prefer editing a single source of truth over copying values.

## Authority order

1. **`shared/product.json`** — display name, package/executable ids, install paths, icon name, GNOME extension UUID, AppIndicator UUID, break color presets, theme ids/labels, IPC command names.
2. **`VERSION`** — app/package version only (`X.Y.Z`). `Directory.Build.props`, `./build`, `build.ps1`, and packaging read this file.
3. **`PRODUCT.md`** — product purpose, users, constraints, principles.
4. **`DESIGN.md`** — settings/break visual system (tokens mirror `App.axaml`).
5. **`README.md`** — human install/build/usage docs.

If a value exists in `shared/product.json`, do not hardcode it again in C#, the GNOME extension, `build`, `build.ps1`, or `installer/linux/install.sh`.

## How product.json reaches the rest of the tree

| Consumer | Path |
| --- | --- |
| App runtime | Embedded as `EyeProtection.product.json` → `ProductCatalog` |
| GNOME extension | `scripts/render_product.py` + `extension.js.template` / `metadata.json.template` |
| Linux `.deb` | `scripts/package-linux.sh` (called by `./build linux` and `build.ps1`) |
| Install helper | `installer/linux/install.sh` reads keys via `render_product.py` |

After changing `shared/product.json`, rebuild (`./build linux` or `dotnet build`) so embedded resources and generated extension files refresh.

## Version

Bump only the repo-root `VERSION` file. Packaging, assemblies, and UI version labels follow that. Do not sprinkle `1.x.y` literals in code or README artifact names.

`./build release` builds Windows + Linux artifacts and publishes GitHub Release `v$VERSION` to `origin` (requires authenticated `gh`).

## Body break defaults

Body schedule defaults and safe ranges live in `src/EyeProtection/Models/AppSettings.cs`. Body break colors still use the `breakColors` presets in `shared/product.json`.

## Tests

```bash
dotnet test EyeProtection.sln -c Debug
```

Covers scheduler suppression (no overlapping locks), settings normalization, and eye/body break context selection.

## IPC / single instance

Second process sends a line over a named pipe. CLI shape:

```bash
eye_protection --command=show
eye_protection --command=toggle-pause
eye_protection --command=lock-now
eye_protection --command=body-break-now
eye_protection --command=water-break-now
eye_protection --command=quit
eye_protection --command=set-theme:dark
eye_protection --command=set-background:#211609
eye_protection --command=set-startup:1
```

Command strings come from `shared/product.json` → `ProductCatalog` / `InstanceCommand`.

## Linux / GNOME notes

- Tray needs a StatusNotifier host (Ubuntu AppIndicators). The app tries to enable it.
- Panel menu UUID is `extensionUuid` in product.json.
- Wayland: overlay works; global input grab does not. Keep the Settings warning.
- Deb upgrade must replace the same package name and stop running `eye_protection` first (`preinst` / `prerm` in `package-linux.sh`).

## Windows installer notes

- Setup and the uninstaller force-stop a running `eye_protection.exe` (`[Code]` in `installer/windows/eye_protection.iss`). `InitializeSetup` runs before Inno's `AppMutex` check, so users never see the "currently running" prompt; `PrepareToInstall` and `InitializeUninstall` cover the rest.
- Keep `AppMutexName` in the `.iss` in sync with `Program.MutexName`.
- Do not expand `{app}` from `InitializeSetup` / `InitializeUninstall`: that constant is not available yet and throws a fatal script error.

## UI rules (short)

- Operate mode: clear settings, not marketing chrome.
- Sentence-case section titles; no emoji icons; no all-caps eyebrows.
- Settings theme ≠ break-screen colors.
- Eye, water, and body health live on separate settings tabs; the shared lock must never run more than one break at once.
- Body and water breaks reset the eye schedule when they start.
- Break messages are multiline lists; the lock screen cycles without repeating until every line has been shown.
- Follow `DESIGN.md` / `App.axaml` brushes for new settings chrome.

## Do not

- Commit unless the user asks.
- Leave probe screenshots under `docs/` except the intentional product screenshots.
- Duplicate break color lists, UUIDs, or command verbs outside `shared/product.json`.
- Let eye, body, or water breaks run at the same time.
- Claim full Wayland input lock.
