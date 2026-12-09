# VERSION + GitHub Release Implementation Plan

> **For agentic workers:** Use native execution in this session (user asked to make it). Steps use checkbox syntax for tracking.

**Goal:** Single `VERSION` file drives the whole project; `./build release` builds Windows+Linux artifacts and publishes a GitHub Release.

**Architecture:** Root `VERSION` is the only editable version string. `Directory.Build.props` loads it for assemblies; bash/PowerShell packaging reads the same file. `release` target builds `all`, then `gh release create` with produced artifacts.

**Tech Stack:** bash, PowerShell, MSBuild, `gh`, dpkg/DebPacker, optional Inno Setup.

**Spec:** `docs/superpowers/specs/2026-12-07-version-release-design.md`

## Global Constraints

- Do not hardcode `1.x.y` outside `VERSION`.
- Do not commit unless the user asks.
- Eye/body breaks must not run together (unchanged).
- Product ids stay in `shared/product.json`.

## Review Focus

- Empty/malformed `VERSION` → build fails early with a clear error.
- Release with no auth → artifacts exist; command explains `gh auth login`.
- Existing tag/release → update assets or fail clearly (use `--clobber` / recreate).
- Missing Inno Setup → release still ships portable Windows exe + Linux deb.
- Linux install on this PC → app launches and shows version from `VERSION`.

---

### Task 1: VERSION source of truth

**Files:**
- Create: `VERSION`
- Modify: `Directory.Build.props`
- Modify: `build`, `build.ps1`, `scripts/package-linux.sh`
- Modify: `AGENTS.md`, `README.md`, `PRODUCT.md`

- [ ] Write `VERSION` with current `1.2.0`
- [ ] Make `Directory.Build.props` set `<Version>` from that file
- [ ] Make bash/PowerShell/package scripts read `VERSION`
- [ ] Update docs authority order

### Task 2: `./build release`

**Files:**
- Modify: `build`, `build.ps1`

- [ ] Add `release` target: build win+linux, then publish GitHub Release `v$VERSION` with artifacts
- [ ] Require `gh`; clear error if missing/unauthenticated

### Task 3: Linux verify + fix

- [ ] `./build linux`, install deb, launch, confirm version, fix breakages
- [ ] Run `dotnet test EyeProtection.sln -c Debug`
