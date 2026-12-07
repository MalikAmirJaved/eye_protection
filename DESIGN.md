---
name: Eye Protection
description: Calm teal-on-charcoal settings UI with an independent break-screen palette
colors:
  dark-bg: "#0B0E12"
  dark-header: "#0E1319"
  dark-surface: "#111820"
  dark-surface-raised: "#18212B"
  dark-border: "#222C38"
  dark-text: "#E8EEF5"
  dark-muted: "#8C9AA8"
  dark-accent: "#4FD1C5"
  dark-accent-strong: "#2BB3A3"
  dark-accent-hover: "#3EC7B7"
  dark-accent-pressed: "#26A191"
  dark-accent-button-fg: "#04110F"
  dark-warning-bg: "#2C2414"
  dark-warning-border: "#6B5420"
  dark-warning-text: "#E8C77A"
  dark-error: "#FF7B72"
  light-bg: "#F3F5F7"
  light-header: "#FFFFFF"
  light-surface: "#FFFFFF"
  light-surface-raised: "#E7ECEF"
  light-border: "#D5DDE3"
  light-text: "#12171C"
  light-muted: "#4A5966"
  light-accent: "#0F766E"
  light-accent-hover: "#0C615B"
  light-accent-pressed: "#0A524D"
  light-accent-button-fg: "#FFFFFF"
  light-warning-bg: "#FFF6E0"
  light-warning-border: "#E4C56A"
  light-warning-text: "#6B4E10"
  light-error: "#B42318"
  break-black: "#000000"
  break-midnight: "#0B1220"
  break-forest: "#0C1B14"
  break-plum: "#1B1026"
  break-amber: "#211609"
  break-light: "#F2F4F7"
typography:
  body:
    fontFamily: "Inter, Segoe UI, Noto Sans, sans-serif"
    fontSize: "14px"
    fontWeight: 400
    lineHeight: 1.4
  heading:
    fontFamily: "Inter, Segoe UI, Noto Sans, sans-serif"
    fontSize: "16px"
    fontWeight: 600
    lineHeight: 1.3
  title:
    fontFamily: "Inter, Segoe UI, Noto Sans, sans-serif"
    fontSize: "22px"
    fontWeight: 600
    lineHeight: 1.2
  hint:
    fontFamily: "Inter, Segoe UI, Noto Sans, sans-serif"
    fontSize: "12px"
    fontWeight: 400
    lineHeight: 1.35
  lock-slogan:
    fontFamily: "Inter, Segoe UI, Noto Sans, sans-serif"
    fontSize: "42px"
    fontWeight: 600
    lineHeight: 1.15
  lock-countdown:
    fontFamily: "Inter, Segoe UI, Noto Sans, sans-serif"
    fontSize: "84px"
    fontWeight: 500
    lineHeight: 1
rounded:
  sm: "8px"
  md: "10px"
  lg: "12px"
  swatch: "999px"
spacing:
  xs: "4px"
  sm: "8px"
  md: "12px"
  lg: "16px"
  xl: "28px"
components:
  button-primary:
    backgroundColor: "{colors.dark-accent-strong}"
    textColor: "{colors.dark-accent-button-fg}"
    rounded: "{rounded.md}"
    padding: "8px 16px"
  button-secondary:
    backgroundColor: "{colors.dark-surface}"
    textColor: "{colors.dark-text}"
    rounded: "{rounded.md}"
    padding: "8px 16px"
  card:
    backgroundColor: "{colors.dark-surface}"
    textColor: "{colors.dark-text}"
    rounded: "{rounded.lg}"
    padding: "16px"
  warning-banner:
    backgroundColor: "{colors.dark-warning-bg}"
    textColor: "{colors.dark-warning-text}"
    rounded: "{rounded.md}"
    padding: "12px 14px"
---

## Overview

Operate-mode desktop settings UI: quiet charcoal/teal in dark mode, clean gray/teal in light mode. The break screen is a separate visual surface — full-bleed background from the user’s chosen break color, large centered slogan, tabular countdown, thin accent rule, bottom progress bar. Eye and body breaks share the lock mechanics but keep independent messages and colors. Settings theme never recolors the break screen.

Source tokens live in `src/EyeProtection/App.axaml` (`DynamicResource` theme dictionaries). Break color presets live in `shared/product.json`.

## Colors

- **Settings chrome** uses theme dictionaries (`Dark` / `Light`) keyed as `AppBackgroundBrush`, `SurfaceBrush`, `AccentBrush`, warning/error brushes.
- **Accent** is teal: brighter on dark (`#4FD1C5` / `#2BB3A3`), deeper on light (`#0F766E`).
- **Break presets** (Black, Midnight, Forest, Plum, Amber, Light) are product data, not settings-theme tokens. Edit them only in `shared/product.json`. Eye and body breaks can pick different presets.
- Message text on the break screen defaults to automatic contrast against the background unless the user sets a custom foreground.

## Typography

- UI font stack: Inter → Segoe UI → Noto Sans.
- Sentence-case headings (`Appearance`, `Eye health`, `Break screen`, `Body health`, `Body break screen`) — no all-caps section eyebrows, no emoji icons.
- Lock screen: large slogan (~42) and countdown (~84) with tabular numbers where available.

## Layout

- Settings window ~980×800 (min ~900×700), header / scrollable body / footer.
- First content row: Appearance | Start when you sign in.
- Second row: Eye health | Break screen (message, swatches, color picker, optional text color, live preview).
- Third row: full-width Body health card with its own work/rest schedule, on/off toggle, and body break-screen editing.
- Cards are interactive grouping surfaces with soft radius; avoid nested card clutter in new screens.
- Lock window is edge-to-edge per monitor; content centered; progress bar full width at the bottom.

## Elevation & Depth

- Flat surfaces with 1px borders; no multi-layer shadows or glow.
- Header and footer use the header/surface brushes to separate chrome from content.
- Selected color swatch uses an accent ring, not a floating badge.

## Shapes

- Cards and banners: ~10–12px radius.
- Inputs and buttons: ~8–10px.
- Color swatches: circular.
- Avoid pill clusters and rounded-full marketing chips.

## Components

- **Primary button** (`Save`): accent fill, high-contrast label.
- **Secondary / ghost**: surface or transparent with hover border/fill.
- **ToggleSwitch**: sign-in autostart; saves immediately. Body health toggle; saved with the schedule.
- **Radio group**: System / Dark / Light appearance; saves immediately.
- **ColorPicker + hex field + swatches**: one bound background value per break context.
- **Warning banner**: Wayland / platform limits; amber tint, readable text.
- **Tray / GNOME menu**: same actions as the footer where practical (settings, pause, test eye break, test body break, theme, colors, quit).

## Do's and Don'ts

**Do**

- Keep settings theme and break colors independent.
- Keep eye and body break-screen messages and colors independent.
- Prefer `DynamicResource` brushes from `App.axaml` for new settings UI.
- Reuse presets and command names from `shared/product.json`.
- Use calm, short UX copy.
- Let one break finish before the other starts; never stack locks.

**Don't**

- Don’t invent a second palette in a one-off control.
- Don’t put stats strips, emoji, or all-caps eyebrows in settings.
- Don’t make the break screen follow the settings light/dark theme automatically.
- Don’t duplicate hex lists in C#, JS, or shell scripts — change `shared/product.json`.
- Don’t let eye and body breaks overlap or share one message/color setting.
