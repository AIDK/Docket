# Docket visual system: proposal (for approval, nothing implemented)

> **Superseded (2026-12-17):** the approved design was "Ledger", itself replaced by "Mint" on 2026-12-17; see UI_DESIGN_GUIDELINES.md for the current design. This proposal is kept for the reasoning only.

Status: draft, 2026-12-17. Extends `UI_DESIGN_GUIDELINES.md`; if approved, that file is updated to match.

## 1. What I take from the mockups, and what I drop

**Keep**
- Persistent left navigation, content on the right, detail as a pane or page (mockup 2's side pane is the better pattern for a list-driven app).
- Status chips with label and icon, a "Due in N days" phrasing, a quiet empty state ("All caught up"), a dismissible hint.
- Attachments as a first-class block on the detail screen.

**Drop**
- Pastel-tinted KPI tiles (blue, red, green, purple). This is the generic SaaS look you want to avoid, and four hues compete before any data is read.
- Photo/landscape/building imagery, glossy gradients, big drop shadows, rounded 16 px+ cards.
- Greeting headline ("Good afternoon") and marketing tagline. The page title says where you are.
- **Amount column, amount in headers, amount on detail: removed everywhere.**
- **Invoice number** (INV-xxxx) as a column or subtitle. Not extracted, so it is not assumed. The row's identity is: sender / supplier name, email subject, received date.
- "Add Invoice" button. Registration is by Outlook drag-and-drop (plus manual due date entry), so the primary action is "Register email".

## 2. Design stance

A calm, document-like Windows 11 tool, closer to Outlook, Files or Settings than to a web dashboard. Hierarchy comes from type weight, alignment and whitespace, not from coloured boxes. One accent colour. Status is the only place semantic colour appears, and it is always paired with a label and a glyph.

## 3. Colour (light theme first; all values are resource tokens)

| Token | Light | Use |
|---|---|---|
| `Window` | `#F3F3F3` | App background (Mica where supported, solid fallback) |
| `Surface` | `#FFFFFF` | Lists, panes, cards |
| `SurfaceSubtle` | `#FAFAFA` | Read-only "From the email" block, table header |
| `Stroke` | `#E5E5E5` | 1 px borders and row dividers |
| `StrokeStrong` | `#D1D1D1` | Input borders, drop zone dash |
| `Text` / `TextSecondary` / `TextDisabled` | `#1A1A1A` / `#5F5F5F` / `#8A8A8A` | |
| `Accent` | system accent, fallback `#0067C0` | Primary button, selection, focus ring, links |
| `Overdue` | `#C42B1C` on `#FDE7E9` | |
| `DueToday` | `#9D5D00` on `#FFF4CE` | |
| `Paid` | `#0F7B0F` on `#DFF6DD` | |
| `Upcoming` / `Pending` | `#5F5F5F` on `#F0F0F0` | Neutral; most rows are neutral so exceptions stand out |
| `Cancelled` | `#8A8A8A` on `#F0F0F0`, strikethrough | |

Navigation stays light (no dark navy sidebar): the dark sidebar in both mockups is the strongest "template" signal and clashes with Windows 11 apps. Sidebar uses `Window` colour with a 3 px accent indicator on the selected item.

All text pairs meet 4.5:1. Dark theme is a later milestone; the same token names get a second dictionary.

## 4. Typography (Segoe UI Variable, fallback Segoe UI)

| Role | Size / weight |
|---|---|
| Page title | 28 / Semibold |
| Section heading | 16 / Semibold |
| Row primary (sender) | 14 / Semibold |
| Body, row secondary | 14 / Regular, secondary text colour for subject lines |
| Column header, caption, chip | 12 / Semibold (header, chip) or Regular (caption) |
| Numerals | tabular figures for dates and counts so columns align |

Dates render as `24 Apr 2026` (day, short month, year), relative hint as caption: `in 7 days`, `due today`, `3 days overdue`.

## 5. Spacing, shape, elevation

- Spacing scale 4 / 8 / 12 / 16 / 24 / 32. Page margin 24, list row height 56 (comfortable) with a 44 compact option later.
- Radius: 4 controls and chips, 8 panes and cards. Nothing larger.
- Borders: 1 px `Stroke` for structure. No shadows except the OS window shadow and flyouts/dialogs (Windows default).
- No gradients. No decorative imagery. Empty states use a single Fluent glyph and one line of text.
- Icons: Segoe Fluent Icons only, 16 px in rows, 20 px in navigation.

## 6. Components

- **Status chip**: 12 px, glyph + label, tinted background, 4 px radius. Glyphs: Overdue (error), Due today (clock), Paid (check), Upcoming (calendar, neutral), Cancelled (dismiss).
- **Summary strip** (replaces KPI tiles): one line of three plain figures, `1 Overdue · 2 Due this week · 5 Upcoming`, number in Semibold, each clickable as a filter. No boxes.
- **List row**: status glyph, sender (semibold) over subject (secondary), due date with relative hint, attachment count with paperclip, status chip, overflow menu. Selected row: accent indicator bar plus subtle fill. Overdue rows get only the red date text and chip, not a red row background.
- **Buttons**: one primary (accent fill) per view; secondary = outlined; tertiary = text. 32 px height.
- **Drop zone**: dashed `StrokeStrong` border, 8 px radius, glyph + "Drop Outlook emails here", accent border and tint on drag-over, inline error text on failure. Modest height (96), collapses to a slim strip when the list is non-empty.
- **Date field**: CalendarDatePicker styled to match, with "today / +7 / +14 / +30 days" quick buttons since the due date is manual.
- **Attachment row**: file-type glyph, sanitised name, size, Open button; a warning glyph and confirmation for executable extensions.
- **Info bar**: Fluent InfoBar pattern (hint, error, "Outlook not running") instead of the coloured tip banner.
- **Toast**: Windows native notification, no custom chrome.

## 7. Layouts

Shell: left navigation (240 px, collapsible to 48 icon rail), title bar with Docket name and a search box, content area.

Navigation: Dashboard, Due Today (count), Overdue (count), Upcoming, All Reminders, Paid, then Settings at the bottom. Counts only on Due Today and Overdue.

```
Dashboard
+--------------+------------------------------------------------------+
| Docket       |  Dashboard                          [Register email] |
|              |  1 Overdue · 2 Due this week · 5 Upcoming            |
| > Dashboard  |  +- - - - - - - - - - - - - - - - - - - - - - - - -+ |
|   Due Today 1|  : (glyph) Drop Outlook emails here                : |
|   Overdue  1 |  +- - - - - - - - - - - - - - - - - - - - - - - - -+ |
|   Upcoming   |  Needs attention                                     |
|   All        |  ! Acme Supplies   Re: April statement  28 Apr  [Overdue]|
|   Paid       |  o Tech Solutions  Invoice attached     2 May   [Due today]|
|              |  ...                                                 |
| Settings     |  Upcoming  (next 30 days)                            |
+--------------+------------------------------------------------------+
```

```
List view (Overdue / Upcoming / All / Paid)         Detail pane (opens on select, 360 px)
Filter box · sort by due date (default)             Sender            [status chip]
columns: Sender+Subject | Due | Attach | Status     Due 28 Apr 2026 · 3 days overdue
                                                     [Open email] [Mark as paid]
                                                     From the email (read-only block)
                                                       From / Subject / Received
                                                     Reminder details (editable)
                                                       Due date, Reminder time, Notes
                                                     Attachments  [Open] per file
                                                     History (received, registered, paid)
```

Registration (after drop): same detail layout as a page, two clearly separated sections ("From the email" grey, "Reminder details" white), due date field focused, primary button "Save reminder". Duplicate-email and unreadable-file errors appear as an inline InfoBar.

Settings: single column, grouped sections (Notifications, Startup, Data location, About).

## 8. Windows 11 conventions

Mica backdrop and system title bar (caption buttons, snap layouts), system accent colour and light/dark preference, Segoe Fluent Icons, standard focus visuals, full keyboard navigation (Ctrl+F search, Del, Enter opens detail), screen-reader names on all controls, high-contrast theme honoured, 125–200 % DPI tested, minimise to tray with a tray menu.

Implementation note: WPF on .NET 10 now has a built-in Fluent theme (`ThemeMode`). I recommend using it as the base and layering our token dictionaries on top rather than hand-rolling every control; WPF-UI remains the fallback. To be decided at the start of M2 per ADR process; not decided here.

## 9. Open questions

1. Display name: the mockups show "Docket" as the brand with "Invoice Reminder" as a small label. Your standing rule is "Docket everywhere". Do you want "Invoice Reminder" anywhere at all (e.g. a subtitle), or just "Docket"? I assume just "Docket" until told otherwise.
2. Light sidebar instead of the dark navy one in the mockups: OK?
3. Summary strip instead of four tinted tiles: OK?
4. Detail as a right-hand pane (mockup 2) rather than a separate page: OK, with the page layout used only for registration?
