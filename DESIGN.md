# MalasBangun — Design Direction (`DESIGN.md`)

> Design Read: Reading this as a hybrid remote-assistance web & desktop application (`MalasBangun`) grounded in senior-friendly, brain-friendly UX (`gehirngerecht.digital/ux-design-for-older-people/`) for both non-technical help-seekers and remote helpers, in a high-contrast warm paper-and-forest utility style, dial **ENERGY 1 / RHYTHM 2 / MOTION 1**.

## Identity & Character
- **Product Name:** MalasBangun
- **Wordmark Logo:** Plain typographic wordmark `MalasBangun` in bold Atkinson Hyperlegible (no fabricated mascot or generic emblem per R-23).
- **Audience:**
  1. **Help-seeker (Client `.exe`):** Older adults or non-technical laptop users (including 2010–2012 hardware like Acer Aspire V5-431 with Celeron 887 & 2GB RAM). Needs huge targets, plain Indonesian, zero jargon, 1 clear primary action.
  2. **Helper (Controller Studio):** Anyone helping remotely over the same Wi-Fi (LAN) or across cities (Internet). Needs immediate room connection, clear live screen canvas, effortless toggle between Full Control and Visual Pointer Guide, and honest live diagnostics.

## Dials
- **Dial:** `ENERGY 1 / RHYTHM 2 / MOTION 1`
- **ENERGY 1 (Calm):** Zero visual clutter, steady utility focus, single clear focal point per view so neither older users nor helpers feel overwhelmed.
- **RHYTHM 2 (Balanced with deliberate breaks):** Asymmetric split between primary task focus (entering a 6-digit code / viewing the live remote screen) and secondary supporting utilities (nearby LAN devices, quality presets, quick keys).
- **MOTION 1 (Minimal purposeful):** Instant state transitions and crisp focus/hover cues only. No endless pulses, bouncing, or floating loops that cause eye strain or waste CPU on old laptops.

## Color Palette (Core + 1 Functional Accent + Neutrals)
### Light Mode (Default — Warm Paper for Eye Comfort)
- **Background (`--bg`):** `#FBF9F5` (warm paper off-white to reduce glare for aging eyes)
- **Surface (`--surface`):** `#FFFFFF`
- **Muted Surface (`--surface-2`):** `#F2EEE6`
- **Border (`--border`):** `#D5CFC4` (clear visible boundaries, no blurry glassmorphism)
- **Primary Ink (`--ink`):** `#1A1D19` (contrast > 14:1 on `--bg`)
- **Secondary Ink (`--ink-muted`):** `#4B5149` (contrast > 7.4:1 on `--bg`, WCAG AAA)
- **Primary Brand (`--pine`):** `#14532D` with `#FFFFFF` ink (contrast 9.3:1) — trustworthy primary action & active connection
- **Functional Accent (`--terracotta`):** `#B45309` with `#FFFFFF` ink (contrast 5.0:1) — Laser Pointer Guide mode & attention callouts
- **Danger (`--danger`):** `#B91C1C` with `#FFFFFF` ink (contrast 6.4:1) — strictly reserved for Stop/Disconnect actions

### Dark Mode (Verified Toggle)
- **Background (`--bg`):** `#141714`
- **Surface (`--surface`):** `#1D211D`
- **Muted Surface (`--surface-2`):** `#262B26`
- **Border (`--border`):** `#3D453D`
- **Primary Ink (`--ink`):** `#F5F2EB` (contrast > 14:1)
- **Secondary Ink (`--ink-muted`):** `#C5C2B8` (contrast > 9.5:1)
- **Primary Brand (`--pine`):** `#22864B` with `#FFFFFF` ink (contrast 4.6:1) / `#15803D`
- **Functional Accent (`--terracotta`):** `#D97706` with `#141714` ink (contrast 6.9:1)
- **Danger (`--danger`):** `#DC2626` with `#FFFFFF` ink (contrast 4.8:1)

## Typography
- **Primary Font:** `Atkinson Hyperlegible`, `Segoe UI`, sans-serif — designed specifically by the Braille Institute to distinguish easily confused characters (`0`/`O`, `1`/`I`/`l`), directly supporting senior-friendly readability for 6-digit Room Codes.
- **Body Size & Leading:** `17px` base body text with `1.55` line-height (150%+ line spacing per `gehirngerecht.digital`).
- **Tabular Numerals:** `font-variant-numeric: tabular-nums` on 6-digit Room Codes and real telemetry readouts so digits stay aligned without jumping.

## Identity Motif & Accessibility Rules
- **Explicit Text Labels on Every Action:** Every icon is paired with clear Indonesian text (`gehirngerecht.digital` rule: never rely on abstract icons alone).
- **Large Click/Tap Targets:** Minimum `48px` height on all interactive buttons in the web app, `64px+` on the Windows Client primary CTA.
- **Visual + Text Feedback:** Every connection change, error, and pointer guide produces clear visible text feedback (never relying on audio alone).
- **Radius Discipline:** `8px` on cards/panels, `6px` on buttons/inputs, `4px` on status tags (no uniform pill-everything).
- **No Slop Patterns:** No gradients, no glassmorphism, no decorative glow, no decorative emoji in UI copy, no fake metrics, no em dashes in UI copy.
