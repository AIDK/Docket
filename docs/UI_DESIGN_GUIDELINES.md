# UI design guidelines: "Ledger"

Approved direction (user, 2026-12-17): an editorial, paper-and-ink desktop app, not a dashboard. Reference renders for layout: `mockups/J-ledger-timeline-dashboard.png` and `K-ledger-detail-page.png`. Palette updated 2026-12-17 to the company colours (brand red and charcoal on a warm off-white); those renders are not in the repo. Other files in `mockups/` are explorations and are not the design. All UI uses the shared resource dictionaries; no per-view ad-hoc styling. UI implementation starts in Milestone 2 and only after approval.

## Content rules
- The UI says **Docket** only.
- **Never display invoice amounts.** Do not assume invoice numbers exist. A reminder is identified by sender, subject and received date.
- Shown data: email metadata, attachments, manually entered due date, reminder time, status, notes, history.

## Principles
Typography and rules do the work: no cards, tiles, chips, gradients, shadows or imagery. One ink colour, one signal colour (brand red) for what needs attention. Hairline rules separate; whitespace groups. Status is always text plus a glyph, never colour alone.

## Tokens
| Token | Value | Use |
|---|---|---|
| Paper | `#F8F5EF` | Window and content background |
| Panel | `#EFEBE2` | Inline expansion of a selected row |
| Rule | `#DDD8CC` | Hairline dividers (1 px) |
| Ink | `#272727` (company charcoal) | Text, strong rules, primary button |
| Ink 2 | `#45423D` | Secondary text |
| Label | `#6F6A60` | Captions, small-caps labels, placeholders (>= 4.5:1 on Paper) |
| Overdue | `#A71E22` (company brand red) | Overdue text, today marker, nav count |
| Due today | `#9A5B00` | Due-today status text |
| Paid | `#2F6B3A` | Paid status text |
| Archived | `#6F6A60` | Archived status text |
| Focus | Ink 2 px outline, offset 2 | Keyboard focus |

Window chrome keeps the native title bar and caption buttons (snap layouts, keyboard, accessibility), but on Windows 11 the bar is tinted with Paper, its text with Ink and its border with Rule through DWM (`DWMWA_CAPTION_COLOR`), so it does not pick up the system accent colour. Older Windows and high-contrast themes keep the system title bar. Mica is not used (opaque paper background). Light theme only for now; tokens are resource-based.

## Typography
- **Georgia** (ships with Windows): page title 34 regular (-0.8 letter-spacing), detail title 44, sender names 19 bold, big day numbers 34, wordmark 26 bold with an brand red full stop.
- **Segoe UI Variable** (fallback Segoe UI): body 14, subtitle 15, secondary 13.5, status 13 semibold, captions 12, small-caps labels 11 with 0.1 em tracking, uppercase.
- Dates are written `12 Dec 2026`; relative hints in words: `in 5 days`, `due today`, `Overdue, 5 days`.

## Shape and spacing
Spacing scale 4 / 8 / 12 / 16 / 24 / 32 / 56. Radius 0 to 2 px (buttons, inputs); no rounded cards. Inputs are underline-only (1.5 px Ink). Rows separated by 1 px Rule. Buttons: primary = Ink fill with Paper text; secondary = 1 px Ink outline; tertiary = plain text.

## Shell
Title bar with the system caption buttons. Left navigation (210 px), text only, no icons: **Today, Overdue (count in brand red), Upcoming, Everything**, group label **Filed**: **Paid, Archive**, then **Settings** at the bottom. Selected item: bold with a short ink rule on its left. The wordmark "Docket." sits at the top of the navigation.

## Dashboard ("Today")
1. **Header:** the full date as the title (Georgia), one plain sentence below ("One payment is overdue and one falls due today. Four more are coming up.") with the attention part in brand red. Top right: underline search field and the primary **Register email** button.
2. **30-day timeline:** a full-width strip under a strong rule. Caption "Next 30 days" left and the date range plus drop hint right. One horizontal line, a tick per day, a taller tick per week, week labels beneath, a red "TODAY" marker. Each reminder is a dot with the sender name above: filled ink = upcoming, brand red = overdue (placed in the "earlier" zone before today), ringed brand red = due today. Weekends are **not** shaded. Names stagger; when they would collide, they collapse to a count ("3 due") that expands on hover or click. Clicking a dot selects the row below.
3. **Ledger list:** one block per due date: big Georgia day number with `MON · DAY` small caps on the left; on the right sender (Georgia bold), subject, file count, and status text (`● Overdue, 5 days`, `◐ Due today`, `in 22 days`). Ordered by due date, overdue first.
4. **Selection:** a single click expands the row inline in a Panel block: From, Received, Attachment (name, size), Notes, with **Mark as paid** and **Open email**. **Double-click or Enter opens the detail page.**
5. **Footer:** count of open reminders and a one-line hint.

## Detail page
Breadcrumb, large Georgia sender name, status sentence ("Overdue by 5 days. Due Saturday, 12 December 2026."), actions top right (**Mark as paid**, **Open email**, text link **Archive**). Below a strong rule, three columns: (1) **From the email** (read-only: sender, subject, received) and **Attachments** (name, size, Open; warning and confirmation for executable types); (2) **Payment due** (underline date field with quick links Today / +7 / +14 / +30 days), **Remind me** (time), **Notes**; (3) **History** (date, event; relevant dates in brand red). Esc returns.

## Registration (after drop or Register email)
Same layout as the detail page with the heading "New reminder", the due date field focused, **Save reminder** as the primary action. Inline error text (no dialogs) for duplicates and unreadable files. The drop target is the whole window; while dragging, the timeline strip shows an ink dashed outline and the text "Drop to register".

## Other lists
Overdue, Upcoming, Everything, Paid and Archive reuse the ledger list with the same inline expansion. Multi-select with a bulk **Archive**. Search (Ctrl+F) matches sender, subject, attachment names and notes across all reminders and shows results in the same ledger layout.

## Archive and long overdue
Archive (the stored Cancelled status) hides a reminder from Today, counts, the timeline and notifications; the Archive view offers **Restore** and **Delete permanently** (confirmation dialog). After N days overdue (Settings, default 30) the expanded row and detail page show an inline notice, "Overdue for N days. Still need to pay this?", with **Mark as paid**, **Archive**, **Keep**. Never auto-hidden.

## Windows conventions and accessibility
System title bar, snap layouts, DPI-aware (tested 125 to 200 %), full keyboard operation (arrows move selection, Enter opens, Del archives, Ctrl+F search), screen-reader names and states on all controls, high-contrast theme honoured by falling back to system colours, toasts use native Windows notifications.

## Implementation
`Themes/Colors.xaml`, `Typography.xaml`, `Controls.xaml` (flat button, underline TextBox, DatePicker, ledger row, timeline control), `Icons.xaml` (only a few glyphs: status, paperclip). Semantic brushes only referenced from views. A custom timeline control is the one non-standard component; evaluate base theme (built-in WPF Fluent vs WPF-UI) at the start of M2, noting the Ledger style overrides most default control templates.
