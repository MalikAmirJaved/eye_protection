# VERSION file + GitHub release design

**Intent:** One version string for the whole project; one command builds installers and publishes a GitHub Release.

**Goals:**
- Canonical version in repo-root `VERSION` (semver `X.Y.Z`).
- MSBuild, `./build`, `build.ps1`, and Linux packaging all read that file.
- `./build release` builds Windows + Linux artifacts and creates/updates a GitHub Release on `origin` (`MalikAmirJaved/eye_protection`).

**Non-goals:**
- Auto-bumping version.
- Building Windows Setup.exe without Inno Setup.
- Changing app behavior beyond version source.

**Approaches considered:**
1. Keep version only in `Directory.Build.props` — rejected; user asked for a `VERSION` file.
2. Duplicate version in `VERSION` and props — rejected; two sources drift.
3. **`VERSION` file + props/scripts read it** — chosen.

**Builder calls:**
- Release tag: `v$VERSION`.
- Assets: Linux `.deb`, Windows portable `.exe`, and Setup.exe when present.
- If `gh` auth fails, stop with a clear login instruction after artifacts are built.
