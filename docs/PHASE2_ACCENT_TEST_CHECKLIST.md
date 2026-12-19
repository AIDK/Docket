# Phase 2 accent colour: manual test checklist (Windows)

Status: **run by the user on 2026-12-19: everything checks out** (colours, text legibility in each colour, status pills). Build with `Run-Docket.cmd` or `tools\Capture-Docket.ps1 -AllPages -SeedFrom ...` (sample data). Not elevated.

1. **First, because it is unverified:** open Settings. The page must open without an error (the primary buttons use `DynamicResource` for the shadow colour). If the app fails here, the shadow line in `Themes/Controls.xaml` is the cause.
2. Settings > Accent colour shows six round swatches; Teal is ticked on a fresh start.
3. Click each colour: buttons, links, the selected menu bar and pill, sidebar gradient, calendar today disc, table header band, drop zone outline all change immediately on **every page** (Dashboard, Due Today, Upcoming, Overdue, All Reminders, Paid, Archive, a reminder detail, the registration form).
4. Status colours (red overdue, orange due today, green paid) and the logo do not change. Peach and Rose next to the orange/red pills still look distinct; note any that clash.
5. White text on buttons is readable in every colour. Tooltips show the colour name.
6. Close and restart Docket: the chosen colour is applied from the first frame.
7. Type a new reminder time in Settings without saving, click a colour: the colour changes and the typed time stays unsaved (then Save works and keeps the colour).
8. Keyboard: Tab to a swatch, Space/Enter selects it; the focus ring is visible; Narrator reads "Accent colour Blue".
9. Back up now, choose another colour, restore the backup, restart: the colour is the one from the backup.
10. 150% scaling: swatches are not clipped.
