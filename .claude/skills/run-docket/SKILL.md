---
name: run-docket
description: Launch and screenshot Docket (WPF, Windows only) to see a UI change working. Use when asked to run, start or visually verify the app.
---

# Running Docket

Docket is a WPF app. It **cannot run in a cloud/Linux session** (no WPF, no Outlook). Linux sessions can only `dotnet build`/`dotnet test` the Core/Infrastructure/test projects. To actually run it, use a Remote Control session on the user's Windows PC, folder `E:\Projects\Docket` (start one with `start_remote_control`, folder `E:\Projects\Docket`, if none is running).

## Test the branch under review first

When the user wants to test a feature branch or an open PR ("run", "test the changes"), run that branch, not whatever is checked out:

1. Find the branch (for a PR: `gh api repos/aidk/docket/pulls/<n> --jq .head.ref`). If none is named, use the newest open PR's branch and say which one.
2. On the PC: `git status --porcelain`. If anything but ignored files shows, **stop and tell the user**; do not stash, discard or switch over local changes.
3. If clean: `git fetch origin <branch>`, `git switch <branch>` (tracks origin), `git pull --ff-only`. Note the HEAD commit.
4. Run the capture script below. Leave the folder on that branch afterwards and tell the user which branch it is on (they switch back with `git switch main && git pull`).
5. For new features, also capture the new screens that are not sidebar pages (forms, detail screens) with the computer-use tools, using fake data only.

## Launch + screenshot (the verified path)

From the repo root on the PC, in a non-elevated shell:

```
powershell -ExecutionPolicy Bypass -File tools\Capture-Docket.ps1 [-Width 1280 -Height 660] [-Out shots\name.png] [-NoBuild] [-SeedFrom <folder>] [-AllPages]
```

- Builds Debug, starts `Docket.exe`, waits for the main window, optionally resizes it, captures it with `PrintWindow`, then closes the app (force-kill after 5 s).
- Isolated: sets `DOCKET_ROOT` to a new temp folder, so the DB starts empty and real data is never touched. It aborts if Docket is already running or the build lacks the override.
- `-SeedFrom <folder>` copies a prepared data root (`Data\Database\reminders.db`) so screens show sample reminders (fake data only).
- `-AllPages` (with `-Out` as a folder, no extension) moves the mouse pointer to the screen corner while capturing (restored afterwards), clicks every sidebar entry via UI Automation and saves `page-NN-<slug>.png`. Update the page list in the script when menu entries are renamed.
- Screenshots go to `shots\` (git-ignored; never commit). Open the PNG with the Read tool and actually look at it; a blank frame means the launch failed.
- Minimum supported window is 1280x660 (default 1600x900).

## Not covered by the script
- Only the main window is captured (no dialogs, toasts, tray). Other interaction needs the computer-use tools.
- Outlook drag-and-drop needs Classic Outlook on the user's machine; give the user the relevant `docs/M*_TEST_CHECKLIST.md` instead of claiming it works.
- Never run Docket elevated (UIPI blocks Outlook drag-drop). Never capture with real data visible.

## Run manually (user's own use)
`Run-Docket.cmd` = `dotnet run --project src\Docket.Desktop -c Release` (needs .NET 10 SDK). Released builds come from `Publish-Docket.cmd` (self-contained zip).

## Build/test anywhere
`dotnet build Docket.sln` and `dotnet test Docket.sln` (cloud: `apt-get update && apt-get install -y dotnet-sdk-10.0`).
