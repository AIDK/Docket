# Phase 2 plan (draft for discussion)

Status: **Phase 2 is done (v1.1.0, 2026-12-19, now with the client pilot): items A and B are built, merged and verified.** The rest of this document is the original planning text; candidates C to J (and the second backup folder) remain unscheduled. Original status: planning only. Nothing here is approved or scheduled. Per CLAUDE.md, no Phase 2 item starts without the user's explicit approval, and nothing outside the spec is built without discussing it first. Branch: `claude/phase-2-planning` (from `main` at 5617386, v1.0.1).

## Inputs
- Roadmap "Phase 2" entry: pastel accent colour choice in Settings (user, 2026-12-17).
- Items recorded as "not done" or "open" in the M3 to M8 status notes of the roadmap.
- The spec's remark that amounts may be shown only through "a future feature" with manual entry (5.6).
- **Pilot feedback** (client starts 2026-12-19). This is the main input and does not exist yet: the scope below is provisional until it arrives. v1 fixes keep going to `main` as patch releases (1.0.x); Phase 2 is 1.1.0 and later.

## Scope decision (user, 2026-12-19)
In scope for Phase 2: **A (accent colour choice)** and **B (automatic scheduled backups)**. All other candidates below stay unscheduled until the user says otherwise. One PR per item (user, 2026-12-19). Still open: order relative to pilot fixes.
Design decisions are recorded in the two design docs (2026-12-19).

Detailed drafts: [accent colour](PHASE_2_ACCENT_COLOUR_DESIGN.md), [automatic backups](PHASE_2_AUTOMATIC_BACKUPS_DESIGN.md).

## Candidate items
Effort: S under a day, M a few days, L about a week or more. "Spec" says whether it touches a spec rule that would need the user's decision.

| # | Item | Why | Effort | Spec / risk |
|---|---|---|---|---|
| A | Accent colour choice (predefined pastel set) | User idea. Needs one accent source in the theme dictionaries, derived tints, contrast re-check | M | None. Visual check on the PC |
| B | Automatic scheduled backups (e.g. weekly, keep N) | Manual backup exists from M8; the "no automatic backups" call was deferred, not rejected | S-M | Not in spec: discuss first |
| C | Optional manual amount field (never parsed from email) | Spec 5.6 anticipates it. Allows an "amount due this week" figure | M | Overrides the UI rule "never show invoice amounts": needs an explicit decision. Schema migration |
| D | Recurring reminders (monthly rent, subscriptions) | Common need for payment tracking | M-L | Not in spec; changes status rules (next occurrence after Paid) |
| E | Export the list to CSV | Hand over to a bookkeeper | S | Not in spec; no email body or attachment content |
| F | Archive view "paid older than 90 days" and auto-archive of old paid items | Listed as not done in M7 | S | In spec text of M7 |
| G | Toast logo and a real sign-in start check | Open from M6/M8: toasts show Windows' default icon | S | None. Needs the user's PC |
| H | Date picker shown in the same format as the lists | Open question from M8 (user kept Windows short date) | M | Needs a custom DatePicker template |
| I | Dashboard extras: status filter, notification bell | Dropped in M7 for lack of content | S-M | Only if pilot users ask |
| J | Sleep/wake and time-zone verification of the engine | Skipped by the user (M5), covered by automated tests only | S | Needs a machine that can sleep |
| K | Installer (MSIX or Inno Setup) instead of the zip | Zip chosen in M8 | M | New tooling/licence check (rule 10) |
| L | Support for New Outlook / other mail clients | Spec limits to Classic Outlook | L | Infeasible for drag-and-drop today; separate research spike first |

## Suggested order (if the user agrees)
1. **Wait for pilot feedback**, then re-rank. Anything the client trips over beats new features.
2. Small polish bundle: F, G, H, J (low risk, closes known open items), released as 1.1.0.
3. A (accent colour), since the user proposed it. B next, as the cheapest data-safety win.
4. C, D, E only with an explicit decision on each, since they change the product's scope.
5. K and L only if distribution or Outlook changes demand them.

## Working rules for Phase 2
- Same milestone discipline: one milestone at a time, outline with risks first, user approval before each, code review loop per the project rule, docs and ADRs kept current.
- Each item that changes the schema gets an EF migration and a backup/restore check (the pre-migration backup already exists).
- Version raised in `Docket.Desktop.csproj` before each client build.

## Decisions needed from the user
1. Which candidates are in scope for Phase 2, and which are out (C, D and E need a yes because they go beyond the spec)?
2. Wait for the pilot's first findings before fixing the order?
3. Decided: one PR per item.
4. Decided: branch pushed.
