# Branding guidelines

Rules for the Docket logo, icon and wordmark. For colours, type and layout of the app itself see `UI_DESIGN_GUIDELINES.md` and ADR-004.

## Status
Applied in M8 (user decision, 2026-12-18). The masters are in `assets/branding/` byte-identical to what was supplied. `docket.ico` is the exe, window and tray icon; the sidebar uses `docket-icon.svg` through `Themes/Logo.xaml`, a hand conversion to a WPF drawing (WPF cannot render SVG; update it if the master changes). The logo gradients (`#08766F`, `#00B99F`, `#54D9C1`) are the brand's own mint/teal and are kept as supplied; the app's action teal (`#0A7F70`) is deliberately darker for text contrast. Not yet done: logo on toasts, wordmark in the README, checks at 200% scaling.

## Source assets
Supplied by the user, kept in the project files at `Docket_Brand_Assets/` (not in this repo yet):

| File | Purpose |
|---|---|
| `docket.ico` | Multi-resolution Windows application icon |
| `docket-icon.svg`, `docket-icon-1024.png` | Standalone symbol (colour) |
| `docket-icon-monochrome.svg`, `docket-icon-monochrome-1024.png` | Single-colour symbol |
| `docket-wordmark.svg`, `docket-wordmark-2100.png` | Horizontal logo (symbol plus "Docket") |
| `README.txt` | Supplier notes: the SVGs are editable vector masters; the PNGs have transparent backgrounds; the mark is a first-pass interpretation, so review it at small sizes and adjust geometry and wordmark typography before treating it as final |

## Rules (user, 2026-12-18)
1. **`docket.ico` is the Windows app icon** (executable, and the tray and toast identity once those exist).
2. **`docket-icon.svg` is the sidebar branding** where appropriate (replaces the placeholder mark above the word "Docket").
3. **`docket-wordmark.svg` is for documentation and branding** (README, docs, marketing-style material), not for in-app chrome.
4. **Keep the logo colours consistent with the application theme.** The assets use the mint/teal family (`#00A991`, `#00B99F`, `#08766F`, `#42D6BD`, `#54D9C1`, `#79DDCD`, `#A5F0E1`, wordmark text `#073F3D`). Check them against `Themes/Colors.xaml` in the final pass; if the theme and logo diverge, adjust a derived copy of the logo, never the master.
5. **Never modify the original SVG assets.** They are source files. Any variant (recoloured, resized, simplified for small sizes) is a derived copy with its own name, for example under `assets/branding/derived/`, and the masters stay byte-identical to what was supplied.

## When applying (final look-and-feel pass)
- Copy the masters unchanged into the repo (suggested `assets/branding/`), then wire up: `ApplicationIcon` in `Docket.Desktop.csproj` (`docket.ico`), the sidebar mark, and the README wordmark.
- Check the icon at 16, 24, 32 and 48 px and at 100%, 150% and 200% scaling; take screenshots with `tools\Capture-Docket.ps1`.
- Update this document, `UI_DESIGN_GUIDELINES.md` (sidebar wordmark line) and the roadmap's "Later to-dos" when done.
