# MalasBangun - Design Direction (`DESIGN.md`)

> Design Read: Reading this as a lightweight hybrid remote-assistance Windows desktop application (`MalasBangun.exe`) blending the light monochrome component language of `shadcn.com-DESIGN.md` with senior-friendly readability principles (`gehirngerecht.digital/ux-design-for-older-people/`), dial **ENERGY 1 / RHYTHM 2 / MOTION 1**.

## Identity & Character
- **Product Name:** MalasBangun
- **Wordmark Logo:** Plain typographic wordmark `MalasBangun` in bold grotesk (`Segoe UI` on Windows desktop, `Atkinson Hyperlegible` on web).
- **Visual Language:** Light monochrome neutral canvas (`#FFFFFF` panels over `#F5F5F5` stage) with crisp `1px` `#E5E5E5` hairline borders, `#0A0A0A` solid black primary actions, `#F5F5F5` secondary controls, and chromatic color restricted strictly to small functional status indicators and destructive/pointer states.

## Dials
- **Dial:** `ENERGY 1 / RHYTHM 2 / MOTION 1`
- **ENERGY 1 (Calm):** Uncluttered monochrome hierarchy so older users and helpers immediately see the single primary task.
- **RHYTHM 2 (Balanced with deliberate breaks):** White opening header band over `#F5F5F5` card stage; asymmetric 2-column Helper Lobby (6-digit code input + live nearby Wi-Fi devices); minimal white toolbar over full-bleed dark remote screen canvas.
- **MOTION 1 (Minimal purposeful):** Crisp hover/focus color transitions only, zero perpetual animations that strain aging eyes or consume CPU on 2012 laptops.

## Color Palette (Monochrome Neutral Core + Functional Status Signals)
- **Canvas & Soft Panels:** `#FFFFFF`
- **Interface Wash / Stage:** `#F5F5F5` (hover `#EAEAEA`)
- **Hairline Edge:** `#E5E5E5` (hover/strong `#A3A3A3`)
- **Primary Ink & Black Actions:** `#0A0A0A` with `#FAFAFA` inverse text
- **Secondary Action Ink:** `#171717`
- **Muted Copy:** `#666666` on `#FFFFFF` (contrast 5.7:1) and `#525252` on `#F5F5F5` (contrast 7.1:1, WCAG AA+)
- **Functional Signals Only:**
  - Connected / Ready dot: `#16A34A`
  - Active Helper / Mode Tunjuk banner: `#FEF3C7` surface with `#78350F` ink and `#B45309` dot
  - Stop / Disconnect & Pointer Ring: `#DC2626` with `#FFFFFF` text

## Corner Radius Hierarchy
- **Soft Panels / Choice Cards:** `16px`
- **Nested Wash Containers (Code Box, Empty State, Device Cards):** `12px`
- **Segmented Track (`Wi-Fi Rumah | Internet`, `Kontrol Penuh | Mode Tunjuk`):** `10px` outer track with `6px` `#FFFFFF` selected chip
- **Utility Buttons & Inputs:** `8px` to `10px`
- **Primary Action Pills on Choice Cards & Status Pills:** `17px` / capsule

## Senior-Friendly Accessibility Integration
- Explicit Indonesian text labels on every control (no icon-only mystery buttons).
- Generous click targets (`44px` to `58px` primary buttons, `138px` Home choice cards).
- Instant `ESC` keyboard stop + giant red disconnect button during active sharing.
- 1-click **Salin Kode** button next to the large `34pt` spaced 6-digit Room Code.
