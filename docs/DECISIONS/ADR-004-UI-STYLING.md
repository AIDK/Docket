# ADR-004: UI styling base

Status: **Accepted** (Milestone 2).

## Context
The Ledger design (docs/UI_DESIGN_GUIDELINES.md) is flat and editorial: no cards, shadows or icons, underline-only inputs, hairline rules, one signal colour. It overrides the control templates of almost every default control. Candidate bases: WPF's built-in Fluent theme (`Application.ThemeMode`, .NET 9+, marked experimental in .NET 10), WPF-UI (third-party Fluent library), or fully hand-written styles.

## Decision
Use the built-in Fluent theme (`ThemeMode="Light"`) as the base, with Ledger resource dictionaries on top (`Themes/Colors.xaml`, `Typography.xaml`, `Controls.xaml`). Only controls the design touches are restyled; others (for example ComboBox popups, scrollbars, DatePicker popup) keep Fluent defaults until a milestone needs them.

- No third-party UI dependency, so nothing to track for licence or maintenance.
- The window uses an opaque Paper background, so no Mica backdrop is shown.
- Brushes are referenced with `DynamicResource` so dictionaries do not depend on merge order and a later high-contrast or dark variant can swap the palette.
- The `WPF0001` experimental-API warning is suppressed in `Docket.Desktop.csproj`.

## Consequences
- The experimental `ThemeMode` API could change in a future .NET release; the fallback is merging `PresentationFramework.Fluent` resources directly.
- Not yet done: high-contrast fallback to system colours, DatePicker and timeline control (M4/M7).
- Visual correctness can only be confirmed on Windows; see docs/M2_TEST_CHECKLIST.md.
