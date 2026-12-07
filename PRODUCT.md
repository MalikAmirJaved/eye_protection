# Product

<!-- impeccable:product-schema 1 -->

## Platform

adaptive

## Stack

.NET 10 + Avalonia 11 desktop app. Packaged as a self-contained Windows `.exe` / Inno Setup installer and a Debian/Ubuntu `.deb`. Shared product facts live in `shared/product.json`.

## Users

People who work long stretches at a computer and want short, unavoidable rest breaks for their eyes without quitting apps, killing processes, or installing heavy parental-control software.

Primary situation: desk work on Windows or Linux (including Ubuntu GNOME Wayland), with the app running quietly in the tray / top bar.

## Product Purpose

Eye Protection schedules full-screen focus breaks. While a break runs, it covers the desktop and, where the OS allows, blocks keyboard and mouse so the user must rest for a few seconds. Everything else on the machine keeps running.

Success means: breaks fire on schedule, the overlay is readable, settings are easy to change, the app survives sign-in, and upgrades do not leave duplicate installs.

## Positioning

A small, single-purpose focus break tool — not a time tracker, not DRM, not parental controls. It never kills other processes. The lock is a focus aid with known OS limits (Windows `Ctrl+Alt+Del`, Wayland compositor shortcuts).

## Operating Context

- Settings window for schedule, slogan, break colors, appearance, and sign-in startup.
- System tray (Windows / AppIndicator hosts) and a GNOME top-bar menu on Ubuntu.
- Optional start-at-sign-in via Windows Run key, Linux XDG autostart + systemd user unit, or macOS LaunchAgent.
- Single-instance control over a named pipe (`--command=…`) so a second launch or the panel menu talks to the running app.
- Per-user JSON settings under the OS config directory (`eye_protection`).

## Capabilities and Constraints

**Capabilities**

- Configurable work interval and break length (safe ranges enforced).
- Editable break message, background color (swatches, picker, hex), optional custom message color.
- Settings appearance: system / dark / light (independent of break-screen colors).
- Pause / resume, lock now (test break), quit from UI, tray, or top-bar menu.
- Multi-monitor lock windows (best effort on mixed DPI).
- Sleep-aware scheduling: a break missed while asleep is skipped, not fired on wake.
- Versioned Linux package replaces the previous install; running processes are stopped before file replace.

**Constraints**

- Strict global input capture requires Windows hooks or an X11 session. Wayland shows the overlay and a clear warning; compositor shortcuts can still leak.
- Product colors, themes, package ids, extension UUID, and IPC command names are defined once in `shared/product.json` — do not hardcode duplicates.
- App version is defined once in `Directory.Build.props`.

**Terminology**

- **Break / lock** — the full-screen rest period.
- **Work interval** — minutes between breaks.
- **Tray / top bar** — background control surface while settings are closed.

## Brand Commitments

- Name: **Eye Protection**
- Voice: calm, direct, sentence case; no emoji chrome in the UI.
- Icon: eye mark in `src/EyeProtection/Assets/` (`eye_protection.svg`, `icon.png`, symbolic SVG for the panel).

## Evidence on Hand

- Screenshots: `docs/screenshot-settings.png`, `docs/screenshot-lock.png`
- Product catalog: `shared/product.json`
- License: MIT (`LICENSE`)

Do not invent testimonials, medical claims, or “blocks everything” security promises.

## Product Principles

1. One job: scheduled rest breaks that interrupt focus briefly and safely.
2. One source of truth for shared product facts (`shared/product.json` + `Directory.Build.props` for version).
3. Prefer clear OS warnings over pretending Wayland or secure-desktop limits do not exist.
4. Settings and break appearance stay independent; changing theme must not silently recolor the lock screen.
5. Upgrades replace; never leave two competing installs fighting the same files.

## Accessibility & Inclusion

- Break text uses automatic contrast unless the user sets a custom message color.
- Countdown uses tabular figures where supported.
- No reliance on color alone for pause/active state in the header status text.
