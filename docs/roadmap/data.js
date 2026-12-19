window.D={
stats:[["9","milestones + 3 releases"],["v1.1.0","current version"],["527","automated tests","326 unit, 201 integration"],["26","pull requests","through PR 26"]],
lanes:[
 ["Plan & prove","#7c8cf8"],["Foundation","#00a991"],["Core features","#00b99f"],["Experience","#f0a43a"],["Release & safety","#e5605f"],["Planned","#9fb0ad"]],
days:["Wed 16 Dec","Thu 17 Dec","Fri 18 Dec","Sat 19 Dec","Next"],
items:[
 {id:"M0",t:"Planning",lane:0,s:0,e:0,ic:"📐",sum:"Spec, architecture, ADRs and design mockups.",pts:["Full specification and architecture docs, three ADRs","Decisions: .NET 10, entity PaymentReminder, Serilog, src/tests layout","UI direction chosen through mockups (later replaced by the Mint look)"],st:"done"},
 {id:"M1",t:"Outlook drag-and-drop proof",lane:0,s:1,e:1,ic:"🧪",sum:"The riskiest assumption, tested first: can a Classic Outlook email be dragged into a WPF window?",pts:["Throwaway proof-of-concept app run on a real Outlook machine","Verdict: GO. Findings documented in M1_FINDINGS.md","Works with Classic Outlook only (not New Outlook)"],st:"done"},
 {id:"M2",t:"Foundation",lane:1,s:1,e:1,ic:"🧱",sum:"The skeleton everything else sits on.",pts:["Five projects: Desktop, Core, Infrastructure and two test projects","SQLite with EF Core migrations, settings, Serilog logging, navigation","Mint theme and menu; self-contained build"],st:"done",img:"page-08-settings.png",tests:"76 unit, 68 integration at the time"},
 {id:"M3",t:"Email import & storage",lane:2,s:1,e:2,ic:"📥",sum:"Reads a dropped .msg email and stores it safely.",pts:["Original email plus attachments saved, never modified","Staging then atomic move, rollback on failure","Duplicate detection, safe file names, clear error messages"],st:"done",tests:"66 unit, 60 integration at the time"},
 {id:"M4",t:"Reminder management",lane:2,s:2,e:2,ic:"✅",sum:"Register and manage payment reminders.",pts:["Registration form, edit, mark paid, reopen, snooze","Archive, bulk archive and permanent delete","Six list views with status-coloured rows and menu count badges"],st:"done",img:"page-03-upcoming.png",tests:"148 unit, 97 integration"},
 {id:"M5",t:"Background engine",lane:2,s:2,e:2,ic:"⚙️",sum:"Decides when to notify, even after restarts.",pts:["Reminder-date, due-today and daily overdue notices","No duplicates; survives restarts and clock changes","Missed notices recovered on start; digest for many at once"],st:"done",tests:"172 unit, 120 integration"},
 {id:"M6",t:"Toasts, tray & startup",lane:2,s:2,e:2,ic:"🔔",sum:"Reminders you actually see.",pts:["Native Windows toasts with Snooze, Mark as paid and Open Docket","Tray icon, single instance, graceful exit","Start with Windows through a per-user scheduled task"],st:"done",tests:"201 unit, 145 integration"},
 {id:"M7",t:"Dashboard",lane:3,s:2,e:2,ic:"📊",sum:"The home screen.",pts:["Stat tiles, drop zone, upcoming payments, month calendar, recent activity","Drop an email anywhere in the window, or pick a .msg file","Search and sort on every list; open email and attachments"],st:"done",img:"page-01-dashboard.png",tests:"244 unit, 150 integration"},
 {id:"M8",t:"Backup, restore & release",lane:4,s:2,e:2,ic:"📦",sum:"Safe to hand to a client.",pts:["Backup and restore from Settings, with rollback if a restore fails","Official logo and icon applied","Self-contained zip that runs with no .NET installed, plus install guide"],st:"done",tests:"244 unit, 170 integration"},
 {id:"1.0.1",t:"Pilot fixes",lane:4,s:3,e:3,ic:"🩹",sum:"First feedback from the pilot.",pts:["Back to the dashboard after the last email is saved","Double-click a dashboard row to open it","Version shown in Settings"],st:"done",img:"page-09-reminder-detail.png"},
 {id:"P2-A",t:"Accent colours",lane:3,s:3,e:3,ic:"🎨",sum:"Pick your own accent colour.",pts:["Six colours, applied and saved instantly","Text contrast re-checked for every colour","Verified by you on Windows"],st:"done"},
 {id:"P2-B",t:"Automatic weekly backups",lane:4,s:3,e:3,ic:"💾",sum:"Backups without remembering.",pts:["Weekly on Monday (default) or Friday, on by default","Automatic and manual backups kept separately, free-disk check","Every backup is complete; restore accepts both kinds"],st:"done",tests:"326 unit, 201 integration"},
 {id:"NOW",t:"Client pilot",lane:4,s:4,e:4,ic:"🚀",sum:"Running now: real use, toast pop-ups on the Outlook machine.",pts:["Started 19 Dec","Fixes ship as 1.0.x patch releases"],st:"now"},
 {id:"G",t:"Toast logo + sign-in check",lane:5,s:4,e:4,ic:"🖼️",sum:"Toasts still show Windows' default icon. Also check a real sign-in start.",pts:["Effort: small"],st:"plan"},
 {id:"F",t:"Auto-archive old paid",lane:5,s:4,e:4,ic:"🗄️",sum:"A view and auto-archive for paid items older than 90 days.",pts:["Effort: small"],st:"plan"},
 {id:"E",t:"Export to CSV",lane:5,s:4,e:4,ic:"📤",sum:"Hand a list to a bookkeeper. No email body or attachment content.",pts:["Effort: small"],st:"plan"},
 {id:"D",t:"Recurring reminders",lane:5,s:4,e:4,ic:"🔁",sum:"Rent and subscriptions: the next occurrence appears after Paid.",pts:["Effort: medium to large","Changes status rules"],st:"plan"}
],
shots:[["page-01-dashboard.png","Dashboard"],["page-02-due-today.png","Due Today"],["page-03-upcoming.png","Upcoming"],["page-04-overdue.png","Overdue"],["page-05-all-reminders.png","All Reminders"],["page-06-paid.png","Paid"],["page-07-archive.png","Archive"],["page-09-reminder-detail.png","Reminder detail"],["page-08-settings.png","Settings (before Phase 2 additions)"]],
ver:[
 ["ok","Drag-and-drop from Classic Outlook, registration, edit, paid, snooze, archive, delete"],
 ["ok","Toasts, Snooze, Mark as paid, Open Docket, tray and Exit"],
 ["ok","Dashboard, calendar, open email and attachments, overdue shown correctly"],
 ["ok","Accent colours and automatic backup settings on Windows"],
 ["warn","Sleep and wake, due-today by clock change, digest of 4+ notices: automated tests only"],
 ["warn","Attachment drag, Explorer file drag and 25 MB+ email: not run"],
 ["todo","Run on a PC with no .NET, restore round trip, a real sign-in start"],
 ["todo","Settings backup layout on screen, a real Monday or missed Monday backup"]],
plan:[
 ["G","Toast logo + sign-in start check","S","Toasts still show Windows' default icon."],
 ["F","Auto-archive old paid items","S","Archive view for paid older than 90 days."],
 ["E","Export list to CSV","S","Hand a list to a bookkeeper."],
 ["D","Recurring reminders","M-L","Rent, subscriptions: next occurrence after Paid."],
 ["C","Optional manual amount","M","Needs your decision: the UI never shows amounts today."],
 ["H","Matching date-picker format","M","Detail form uses the Windows short date, lists use 3 Nov 2026."],
 ["I","Dashboard extras","S-M","Status filter, notification bell, if pilot users ask."],
 ["+","Second backup folder","S","USB or OneDrive copy of backups."]]
};
