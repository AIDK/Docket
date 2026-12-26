# How To guide (in the app)

The user guide is one self-contained HTML page, built into `Docket.exe`. **How To** in the menu (above Settings) opens it in the default browser. It works offline: the screenshots are inside the page and it loads nothing from the internet.

## Design
"Midnight Spotlight" (chosen by the user, 2026-12-20): dark by default with a **light mode toggle** (follows the Windows setting on the first visit, then remembers the choice), a Ctrl+K chapter search, and a highlight ring on the screenshot when a step is hovered. Every screenshot is the full, uncropped window; clicking one shows it full size. The registration form and the Windows notification are drawn mock-ups with made-up data, because the form needs a real Outlook drop to appear on screen.

## How it works in the app
- `src/Docket.Desktop/Guide/how-to.html` is an embedded resource (`Docket.Guide.how-to.html`).
- `ShellGuideOpener` writes it to `<data folder>\Guide\how-to-<app version>.html` (`GuideFileStore` in Infrastructure: rewrites only when missing or different, removes copies from older versions) and starts it through the Windows shell. Nothing is opened except when the person clicks the menu entry.
- If the file cannot be written or no browser is set up, a message box explains it and the details go to the log.
- The Guide folder is not part of backups (it is rebuilt from the exe on demand).

## Rebuilding the guide
Needs Python 3 with Pillow. From the repo root:
```
python tools/howto-guide/build_guide.py
```
- Text and chapters: `tools/howto-guide/content.py` (`SECTIONS`). Highlight rectangles per step (fractions of each screenshot): `SPOTS` in the same file.
- Screenshots: `docs/howto-guide/screenshots/*.png`. They were taken with `tools\Capture-Docket.ps1` against **made-up sample data only** (never real data). When the UI changes, retake them (1920 wide; Settings and the reminder detail page taller so nothing is cut off), then adjust `SPOTS` if a button moved.
- The screenshots were taken from the 1.1.0 build (before the How To entry existed), so the menu in them has no How To item, except `settings.png`, retaken on 2026-12-20 (1920x1300, Release build) for the grouped layout. Retake the others when their pages change. The profile initials and the data-folder path in them were replaced with neutral ones (JD, C:\Users\You\...).
- Never include real names, amounts or invoice numbers in the screenshots or text.
- Raise `<Version>` in `Docket.Desktop.csproj` for every client build (v1.2.0 adds this guide).

## Not verified
The page was checked in a desktop browser (light and dark, hover rings, enlarge, search). The menu entry and opening the page from the real exe were clicked on Windows on 2026-12-20 and worked; the checklist below stays for later builds.

## Windows check
1. Start Docket. The menu shows **How To** (help icon) just above Settings; hovering shows a tooltip.
2. Click it. The guide opens in your browser, in your Windows light or dark setting. Use the sun/moon button to switch; reload and check it remembers.
3. Press Ctrl+K, type "snooze", press Enter: it jumps to the Snooze chapter.
4. Hover a step: a ring appears on the screenshot. Click a screenshot: it opens full size; Esc or a click closes it.
5. Click How To again: the same page opens again (no error). Check `Data\Guide\` holds one `how-to-1.2.0.html`.
6. With the exe only (no repo, no internet): the guide still opens with all pictures.


## VAT reminders chapter (v1.5.0)
A "VAT reminders" chapter (after Recurring reminders; 15 chapters now) now uses five real full-window screenshots (`vat-*.png`, 1920x1080, taken from the v1.5.3 build with a made-up workbook and customers kept in `tools/howto-guide/samples/`; the dashboard badge was set to the same "JD" as the older shots) instead of a drawn mock-up. See `tools/howto-guide/samples/README.md` to retake them. The guide was rebuilt with `python tools/howto-guide/build_guide.py` in the cloud thread (Python is not installed on the user's PC); the output differs from the old file only by the new chapter and the chapter numbers. Replace the mock-up with a real screenshot when convenient.

## Recurring reminders chapter (v1.4.0)
The "Recurring reminders" chapter now uses four real full-window screenshots (`rec-*.png`, 1920x1080, from the v1.5.3 build with a made-up database in `tools/howto-guide/samples/seed-recurring/`; the dashboard initials badge was set to "JD" and a text cursor was painted out of `rec-detail.png`) instead of the drawn mock-up.
