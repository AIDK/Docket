# UI design guidelines: "Mint"

Approved direction (user, 2026-12-17): a soft, modern look with mint and teal surfaces, rounded cards, pastel status colours and a sans-serif type scale. It replaces the earlier "Ledger" editorial style (warm paper, serif headings, hairline rules, 30-day timeline). Reference renders (target designs with sample data, not screenshots of the app): `mockups/mint-dashboard.png`, `mint-upcoming.png` (list page), `mint-import.png` and `mint-settings.png`; `mint-reference-dashboard.png` is the faithful recreation of the user's reference. The earlier Ledger renders were removed. All UI uses the shared resource dictionaries; no per-view ad-hoc styling.

## Content rules (unchanged)
- The UI says **Docket** only (no product subtitle under the name).
- **Never display invoice amounts.** Do not assume invoice numbers exist. A reminder is identified by sender, subject and received date.
- Shown data: email metadata, attachments, manually entered due date, reminder time, status, notes, history.

## Principles
Light, airy surfaces; white cards on a near-white canvas; teal is the action colour; status is pastel colour plus words (never colour alone). Information stays the focus: no amounts, no decorative imagery.

## Tokens (`Themes/Colors.xaml`)
| Token | Value | Use |
|---|---|---|
| Paper | `#FAFDFC` | Window and content background |
| Surface | `#FFFFFF` | Cards |
| Panel | `#E3F5F1` | Mint panels: drop zone, hover and selected navigation item |
| Sidebar | gradient `#EAF6F4` to `#F3FAF8` | Navigation |
| Rule | `#E3ECEA` | Card borders, dividers |
| Input border | `#C9DAD7` | Text box border |
| Ink | `#0E2A47` (navy) | Titles, strong text |
| Ink 2 / Label | `#46576A` / `#5B6B7A` | Body, captions (>= 4.9:1 on Paper and Sidebar) |
| Teal / Teal dark | `#0A7F70` / `#076A5E` | Primary button (white text 4.9:1), focus, selected bar, links |
| Mint stroke | `#9FD9CF` | Dashed drop outline |
| Overdue | `#C8282E` | Overdue text, nav count |
| Due today | `#A85400` | Due-today text |
| Paid | `#0B6E55` | Paid text |
Tint backgrounds for status pills and stat tiles are defined in the same file. The teal is slightly darker than the reference render (`#0B9A87` gives only 3.5:1 with white text).

## Typography (`Themes/Typography.xaml`)
Segoe UI Variable (Display for titles, Text for body), no serif. Page title 34 bold navy; card heading 20 semibold; body 14; caption 12.5; small label 11 semibold caps. Dates are written `12 Dec 2026`; relative hints in words (`1 day before`, `Overdue, 5 days`).

## Shape and spacing
Spacing scale 4 / 8 / 12 / 16 / 24 / 32 / 56. Buttons and inputs radius 10 to 12, cards radius 16 with a soft shadow, search field fully rounded, status pills fully rounded. Window keeps the system title bar and caption buttons (rounded outer window in the reference is not reproduced).

## Controls (`Themes/Controls.xaml`)
- **Primary button:** teal fill, white semibold text, soft teal shadow. **Secondary:** 1.5 px teal outline. Keyboard focus: 2 px navy outline.
- **Text box:** white field, 1 px border, radius 10; focus = 2 px teal border. Read-only fields use the mint panel fill.
- **Card:** white, hairline border, radius 16, soft shadow.
- **Drop zone:** mint panel with a dashed mint outline (teal while dragging a valid item).

## Shell and navigation
The native title bar is tinted with Paper (caption), Ink (text) and Rule (border) via DWM on Windows 11. Because the sidebar is a slightly different mint, a faint seam at the top of the navigation is expected.

Left navigation 236 px on the mint gradient. Wordmark: the Docket logo (`Themes/Logo.xaml`, see `BRANDING_GUIDELINES.md`) above the word "Docket". Items have an outline icon (`Themes/Icons.xaml`) and a label, in the mockup order with no group labels: Dashboard, Due Today, Upcoming, Overdue, All Reminders, Paid, Archive, and Settings pinned at the bottom. Items are 16 px text with 24 px icons. Selected item: mint pill (rounded on the right) with a 4 px teal bar on the left, semibold. Overdue count in the Overdue colour. The mockup's footer is below Settings (M6): quiet caption text (no card, no big button; changed 2026-12-18 after the user's feedback) with a teal dot and "Running in background", a second line read from Windows ("Notifications on", or in the Overdue red "Windows notifications are off" / "Notification status unavailable"), and a small teal "↓ Minimise to tray" text link that hides the window; the menu list scrolls when the window is short.

Due Today, Upcoming and Overdue show a count pill in the matching status style, hidden at zero. The counts refresh on navigation and when reminders change (`ReminderChangeNotifier`).

## Reminder lists
Every list page uses the card table (`CardGrid` styles): a rounded white card, a rounded light header band (`#EEF4F2`) without dividers, a hairline between rows, a status pill, a status-coloured bar at the start of each row and a `...` row menu (Open, and Archive where allowed). Bar colours follow the status; the Due Today bar is a brighter amber (`#E8912D`) than the pill text, which looks brown on a thin bar. Selected rows are blue-grey (`#E6EEF5`) so the pills stay visible.

## Supported screens (user decision, 2026-12-18)
Docket is designed for screens of **1920 x 1080 pixels or larger, at up to 150% Windows scaling**. At 150% that screen offers only 1280 x 720 usable units, so the window minimum is **1280 x 660** (default 1600 x 900, capped to 90% of the work area). Smaller screens or higher scaling are not supported and may clip. The user did not like the layout in smaller windows, so layouts are tuned for this minimum and up.

## Dashboard (built in M7; deviations from the target are listed below)
Follows `mockups/mint-dashboard.png`: title and one-line subtitle; top-right search field, notification bell and initials badge; three tinted stat tiles (Due Today, Upcoming, Overdue: counts only, each with a View link); a dashed drop zone with an **Import Email** button; an "Upcoming Payments" card (table: Supplier, Email Subject, Received, Due Date, Reminder, Status pill, row menu; coloured left bar per row); a month calendar with today highlighted; a Recent Activity card (from the history table); a dismissible tip bar. The 30-day timeline and inline row expansion of the Ledger design are **not** part of this direction.

Decisions and open points (user, 2026-12-17):
- **Initials badge:** keep only if the initials can be derived from the Windows profile (display name via the Windows user API, falling back to the account name); there is no login. If neither yields a letter, hide the badge.
- **Calendar (decided in M7):** a small custom 7x6 grid (the fallback named earlier), not the WPF `Calendar`: Monday first, today as a teal disc, neighbouring-month days muted, a coloured dot on days with an open payment (red overdue, orange due today, teal upcoming). Clicking a day lists that day's payments in the table; clicking it again clears the filter (user accepted the recommendation, 2026-12-18).
- **Import (done in M7):** the **Import email** menu entry is gone. Emails are dropped anywhere in the window, or a saved .msg is chosen with the Import Email button; the Import page (registration form) is shown after a drop, and the dashboard shows a banner with a Continue link while emails still wait for their due dates. Dropping while an open reminder or an edited settings form could lose changes asks first.
- **Stat tile colours (M7):** follow the status colours of the lists (Due Today orange, Upcoming teal, Overdue red), as the list bars do (PR 12); the mockup had Due Today teal and Upcoming orange.
- **Notification bell:** dropped (nothing to show). The dashboard table has no row menu; "View All" opens the list.
- **Lists (M7):** a search box (subject, supplier, sender), a Sort box and an Ascending/Descending button sit in one row above every list table (the dashboard is laid out for the 1280 px minimum window: flexible left column, right column 280, no horizontal scroll; its table omits the Reminder column, which the lists show).
- **Search, bell and badge** are not shown on Import email or Settings.

## Detail page and registration
Built in M4 with the card, field and button styles above: the registration form on the Import page (due date, reminder preference, notes) and the reminder detail screen (edit, **Mark as paid**, Reopen, Snooze, Archive, long-overdue banner). The Settings page also carries the start-with-Windows checkboxes (M6) and the Backup section (M8). The date picker shows the Windows short date (for example 2026/11/03) while lists show "3 Nov 2026" (user decision, 2026-12-18: leave as is).

## Settings page layout (2026-12-20)
Sections are cards in two equal columns (page content capped at 1120): **Reminders** (reminder time, long-overdue days, and "Keep notices on screen until I act", which sets the toast scenario to Reminder so toasts stay until acted on (verified on Windows 2026-12-21: stays until acted on, Snooze closes it; Mark as paid and Open Docket not yet checked); plus a warning line when Windows blocks Docket's notices or Do Not Disturb may be hiding them, and a **Send test notice** button), **Starting Docket** and **Appearance** on the left; **Backup**, **Storage and about** and (test builds only) **Testing** on the right. Card titles use `HeadingText`. A save bar stays pinned below the scrolling cards and says what Save settings applies; accent colour and Back up now act immediately. The scroll area is declared before the save bar so Tab reaches Save last. Status messages sit under their buttons and wrap. The sidebar spacing is tight enough to need no scrollbar at the 1280 x 660 minimum window (100% scaling).

## Phase 2: accent colour
**Accent colour (Phase 2, 2026-12-19).** Settings > Accent colour lets the person choose Teal (default), Blue, Lavender, Rose, Peach or Sage. Each is a hand-tuned entry in `Docket.Core/Appearance/AccentPalette.cs`: a mid-tone action colour (white text 4.5:1 or better, also as text on the paper background) with pastel surfaces for the sidebar, panel, drop zone, table header and row hover. A choice applies at once and is saved at once (`ISettingsService.SetAccentAsync`, only that column). `ThemeService` replaces the accent brushes (`TealBrush`, `TealDarkBrush`, `MintStrokeBrush`, `PanelBrush`, `HeaderBandBrush`, `RowHoverBrush`, `SidebarBrush`) and `TealColor` in the application resources at start-up and on change; views must reference them with `DynamicResource`. The brush keys keep their "Teal" names and now mean "the accent". The teal values in `Themes/Colors.xaml` are the Teal entry of the palette; a unit test keeps the two equal. **Never changed by the accent:** status colours (overdue, due today, paid, archived), text colours, the paper background and title bar, the logo (user decision: the brand mark stays as is). New colours must pass the contrast tests in `AccentPaletteTests`.

## Archive and long overdue (unchanged behaviour)
Archive (stored Cancelled status) hides a reminder from Today, counts and notifications; the Archive view offers **Restore** and **Delete permanently** (confirmation). After N days overdue (Settings, default 30, max 365) an inline notice asks "Still need to pay this?" with **Mark as paid**, **Archive**, **Keep**. Never auto-hidden.

## Windows conventions and accessibility
System title bar, snap layouts, DPI-aware (tested 125 to 200 %), full keyboard operation, screen-reader names and states on all controls, high-contrast theme honoured by falling back to system colours (not yet implemented), native Windows toasts.

### Notification warning
When Windows blocks Docket's notifications (the reliable notifier setting), the dashboard shows a red-tinted banner above the stat tiles and Settings repeats it in the Reminders card. Do Not Disturb / Focus is read from an undocumented Windows state (WNF quiet-hours profile) and is best effort only: the wording says notices *may* be hidden, it never appears when the reliable setting could not be read, and an unrecognised value counts as unknown. Logic and wording live in `Docket.Core.Notifications` (`NotificationWarning`, `DoNotDisturbParser`) and are unit-tested; the Windows calls are in `Docket.Desktop/Notifications`. Verified by the user on Windows (2026-12-21): the warning shows with Do Not Disturb on, and the test notice toast is shown.
