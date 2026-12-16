# UI design guidelines

Direction: modern Windows 11 productivity app, light theme first, Fluent-inspired. Consistency across milestones is a requirement: all UI uses the shared resource dictionaries; no per-view ad-hoc styling.

## Principles
Clean white and soft grey surfaces; rounded cards (8 px) and controls (4–6 px); subtle 1 px borders; generous spacing; one accent colour; minimal decoration; no heavy gradients, no oversized cards, no dense accounting-grid look.

## Tokens (initial values, tuned in M2)
| Token | Value |
|---|---|
| Window background | `#F3F3F3` |
| Surface (cards) | `#FFFFFF`, border `#E5E5E5` |
| Text primary / secondary | `#1A1A1A` / `#5F5F5F` |
| Accent | Windows system accent, fallback `#0067C0` |
| Status | Due Today amber `#9D5D00`, Overdue red `#C42B1C`, Paid green `#0F7B0F`, Pending neutral, Cancelled grey |
| Spacing scale | 4 / 8 / 12 / 16 / 24 / 32 |
| Radius | 4 (controls), 8 (cards) |
| Font | Segoe UI Variable (fallback Segoe UI); page title 28 semibold, section 18 semibold, body 14, caption 12 |
| Icons | Segoe Fluent Icons font (single set) |

Status is never shown by colour alone: always colour plus label/icon. Contrast ≥ 4.5:1 for text.

## Structure
- Shell: persistent left sidebar (Dashboard, Due Today, Upcoming, Overdue, All Reminders, Paid, Settings) with count badges for Due Today and Overdue; content area switches by ViewModel.
- Dashboard: heading + one-line description; three compact summary cards (Due Today, Upcoming, Overdue); upcoming list; a clearly visible but modest drop zone (dashed border, icon, "Drop Outlook emails here", highlight on drag-over, error text inline).
- Registration screen: two clearly separated sections, "From the email" (read-only, grey surface) and "Reminder details" (editable, white surface); attachment list with open actions.
- Lists: sortable columns, filter box, status chips, row actions (Open email, Open attachments, Mark paid).

## Implementation
`Themes/Colors.xaml`, `Typography.xaml`, `Controls.xaml` (Button, TextBox, DatePicker, ListView, Card), `Icons.xaml`; semantic brushes (`SurfaceBrush`, `AccentBrush`) only referenced from views. Evaluate WPF-UI vs hand-rolled in M2 (see ARCHITECTURE open decisions). Keyboard navigation and screen-reader names on all interactive elements. Dark theme is a later milestone but tokens are resource-based so it remains feasible.
