# Docket roadmap (visual)

A picture of everything built so far and what could come next, as of v1.5.7 (2026-12-26, Phase 3 VAT reminders, PRs 41 to 46, the roadmap refresh 47 and the Start with Windows repair 48); the client pilot is still on v1.1.0. The text version, with all details, decisions and test notes, is [DEVELOPMENT_ROADMAP.md](DEVELOPMENT_ROADMAP.md).

![Docket timeline: milestones M0 to M8, the pilot fixes, Phase 2 and the planned items](roadmap/roadmap-timeline.png)

- **Full page** (timeline, every screen, what is verified, planned items): [roadmap/roadmap-full.png](roadmap/roadmap-full.png)
- **Interactive version** (click a bar for details and a screenshot): open [roadmap/index.html](roadmap/index.html) from a local clone in a browser. GitHub shows the HTML as source only; it can be served with GitHub Pages if wanted.

## Keeping it current
The page reads its content from `roadmap/data.js` (milestones, test counts, verification list, planned items). After a milestone or release, update that file, then re-export the two PNGs (a full-page screenshot of `roadmap/index.html` at 1300 px wide; the timeline image is the top of the page down to the end of the timeline chart). Screenshots of the app are in `roadmap/img/` (sample data; the Settings shot predates the accent colour and automatic backup additions).
