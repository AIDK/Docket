# Phase 2, item A: accent colour choice (design draft)

Status: **built, merged and verified (v1.1.0, 2026-12-19; in the client pilot).** Original status: proposal, not approved. Parent: `PHASE_2_PLAN.md`. One PR.

## Goal
Settings lets the user pick the app's accent colour from a small predefined set of pastel colours. The choice is saved and applied at the next start of the window, preferably live.

## What the code looks like today
- `Themes/Colors.xaml` holds one teal family: `TealColor #0A7F70` (buttons, links, selected bar, today disc), `TealDarkColor` (hover/pressed), `MintStrokeColor`, `PanelColor` (selected nav item, drop zone), `SidebarTop/BottomColor` (sidebar gradient), `HeaderBandColor`, `RowHoverColor`. Views use the brushes (`TealBrush` and so on), 39 uses outside Colors.xaml. `DashboardView.xaml.cs` reads `TealBrush` by key.
- Status colours (Overdue red, Due Today orange, Paid green, Archived grey) are separate and **must not change** with the accent.
- `Themes/Logo.xaml` has hard-coded teal gradient stops. Branding rule: the logo masters are never modified, and the logo colours "stay consistent with the theme". The logo is brand identity, so it stays teal in all choices (decision needed, see below).
- `AppSettings` is one DB row; adding a field means an EF migration (a pre-migration backup already exists).

## Design
**Accent set, defined as data, not computed.** Each choice is a hand-tuned entry in Core (`AccentPalette`: id, display name, and the seven derived colours: `Accent`, `AccentDark`, `OnAccent`, `MintStroke`, `Panel`, `SidebarTop/Bottom`, `HeaderBand`, `RowHover`). Why not compute tints from one colour: pastel colours fail contrast as button fills, so each entry has a deliberately darker action colour and a light tint, and a formula would hide that. Cost: more values to review.

**"Pastel" and contrast.** A true pastel (for example #A8D8C9) cannot carry white text. Proposal: the action colour (`Accent`) is a **mid-tone of the pastel hue with white text at 4.5:1 or better**, and the pastel itself is used for the large surfaces (sidebar, panel, drop zone, header band). This is the same structure as today's teal and keeps text readable. Contrast is checked per entry by a unit test over `AccentPalette` (WCAG ratio for `OnAccent` on `Accent`, and for `Accent` text/links on the paper and panel colours).

**Proposed set (default plus 5, to confirm with the user, possibly with swatch mockups first):** Teal (current, default), Blue, Lavender, Rose, Peach, Sage. Six keeps Settings simple.

**Applying it.** Brushes in `Colors.xaml` become `DynamicResource` consumers; at start and on change, a small `ThemeService` (Desktop) writes the chosen colours into the application resource dictionary. Static brush lookups (`StaticResource TealBrush`) freeze at load, so every usage must become `DynamicResource` (39 places to touch and to verify visually). Fallback if that proves fragile: apply on next start only, which is simpler and safe. Recommendation: build live switching, but accept restart-only if a control (for example the calendar or DWM title bar tint) does not follow.

**Windows chrome.** The title bar caption colour is set through DWM (`WindowCaptionColors`); it must follow the chosen panel colour. The tray icon and `docket.ico` stay as they are.

**Persistence.** New `AppSettings.AccentId` (string, default `"teal"`), one migration. Unknown ids (hand-edited DB, a palette entry removed later) fall back to teal and log a warning. Backups carry it automatically (it is in the DB). The setting validator rejects unknown ids on save.

**Settings UI.** A row of round swatches under a new "Appearance" heading, with the name of the selected colour and a check mark. Selection previews immediately; it is saved with the page's existing Save (consistent with the other settings), Cancel reverts the preview.

## Not changing
Status colours, the logo masters, the toast appearance (native Windows toasts), layout and typography.

## Risks
| Risk | Plan |
|---|---|
| A control does not follow the dynamic colours (calendar, selected row, focus visuals) | Screenshot every page for every palette entry with `tools\Capture-Docket.ps1 -AllPages`; fall back to restart-only |
| Low contrast in one entry | Automated contrast test; user eyeballs the screenshots |
| Pastel look clashes with fixed status colours (for example orange next to peach) | Review the Peach and Rose entries against Due Today and Overdue pills; drop or retune the entry |
| Logo teal beside a non-teal sidebar | Decision below |
| Theming code scattered | One `ThemeService`, one palette class in Core, no colour literals in views |

## Tests
Unit: every palette entry has a unique id, a valid contrast ratio, and the default exists; unknown id falls back; validator. Integration: the setting round-trips through SQLite and a backup. Manual on Windows (cannot be verified from the cloud): switching live, restart, each page, 150% scaling, title bar, Settings preview/cancel.

## Decisions (user, 2026-12-19)
1. Set of six colours: approved (Teal default, Blue, Lavender, Rose, Peach, Sage).
2. The logo stays unchanged (teal) in every choice.
3. Live switching (the user's answer was "Yes"; taken as live, restart-only is the fallback if a control does not follow).
4. Preview then Save: not answered; proceeding as proposed unless the user says otherwise.
