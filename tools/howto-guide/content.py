# Shared content for all five designs. Text only; no amounts or invoice numbers (project UI rules).
_BASE = [
 dict(id="start", n=1, title="Before you start", kicker="The basics", icon="flag",
  lead="Docket turns the emails you get from suppliers into payment reminders. Everything stays on your computer.",
  steps=[
   ("Use Classic Outlook","To drag emails in, use Classic Outlook (the Microsoft 365 desktop app). The newer \"New Outlook\" cannot be dragged from, but you can still import saved .msg files."),
   ("Open both apps normally","Start Docket and Outlook the normal way, not \"as administrator\". Windows blocks drag and drop between programs that run at different levels."),
   ("Leave Docket running","Reminders only appear while Docket is running. Closing the window keeps it running in the tray (bottom right, next to the clock). Use Exit in the tray menu to stop it."),
  ],
  tip="Docket never changes your Outlook mailbox. It keeps its own copy of each email.",
  shot=("dashboard",0,0,1,1)),
 dict(id="register", n=2, title="Add an email as a reminder", kicker="Register", icon="inbox",
  lead="Drag an email from Outlook into Docket, tell it when the payment is due, and you are done.",
  steps=[
   ("Open the Dashboard","Choose Dashboard in the menu on the left. You will see the dashed box that says \"Drag an Outlook email here\"."),
   ("Drag the email in","Drag one or more emails from Outlook onto the box. You can also drop them anywhere in the Docket window."),
   ("No drag and drop?","Click Import Email and choose an email you saved as a .msg file."),
   ("Check the details","Docket fills in the supplier from the sender. Change it if the supplier is someone else. Pick the payment due date, choose when to be reminded and add a note if you like."),
   ("Save","Choose Save reminder. If you dropped several emails, the next one appears straight away. Choose Skip this email to leave one out."),
  ],
  tip="Docket warns you if an email was already registered, so you do not get the same reminder twice.",
  shot=("dashboard",.15,.16,.66,.32)),
 dict(id="remind", n=3, title="Choose when to be reminded", kicker="Reminder date", icon="bell",
  lead="Every reminder has a payment due date and a reminder date. You pick how far apart they are.",
  steps=[
   ("Pick the due date","Use the Payment due date box. Type the date or click the calendar icon."),
   ("Choose Remind me","On the due date, 1 day before, 3 days before, 7 days before, or a date you choose yourself."),
   ("Read the preview","Under the box Docket says exactly when you will be reminded, for example \"You will be reminded on Friday 18 December 2026\"."),
  ],
  tip="The time of day for reminders is a setting (see Settings). The default is 09:00.",
  shot=("detail",.17,.38,.5,.62)),
 dict(id="find", n=4, title="Find your reminders", kicker="Dashboard and lists", icon="grid",
  lead="The Dashboard shows what needs attention today. The menu on the left holds a list for every status.",
  steps=[
   ("Read the tiles","Due Today, Upcoming and Overdue show how many reminders are in each group. Choose View to open the list."),
   ("Use the calendar","A dot marks a day with an open payment. Click a day to see only that day's reminders; choose Show all days to clear it."),
   ("Use the menu","Due Today, Upcoming, Overdue, All Reminders, Paid and Archive each have their own list. The small numbers beside the first three are counts."),
   ("Search and sort","Type in the search box to find a supplier or subject. Use Sort to order the list by supplier, dates or status."),
  ],
  tip="Row colours follow the status: red for overdue, amber for due today, green for paid.",
  shot=("dashboard",0,0,1,1)),
 dict(id="view", n=5, title="Open the email and attachments", kicker="Viewing", icon="mail",
  lead="Docket keeps the original email and its attachments, so you can look at them any time, even if Outlook is closed.",
  steps=[
   ("Open the reminder","Double-click a row in any list. Or select a row and choose Open, or use the ... menu at the end of the row."),
   ("Open the email","In the From the email box choose Open email in Outlook to read the original message."),
   ("Open an attachment","Each attachment has its own Open button. Docket asks you to confirm before it opens a program file (such as .exe), because those can be unsafe."),
  ],
  tip="Docket never opens attachments by itself. It only opens them when you ask.",
  shot=("detail",.17,.07,.5,.4)),
 dict(id="edit", n=6, title="Edit or reschedule a reminder", kicker="Editing", icon="edit",
  lead="Payment date moved? Wrong supplier? Change it on the reminder and save.",
  steps=[
   ("Open the reminder","Double-click it in a list."),
   ("Change what you need","Edit the supplier, the payment due date, the Remind me choice or the notes. The preview line shows the new reminder date."),
   ("Save changes","Choose Save changes. The lists and the Dashboard update at once."),
  ],
  tip="Changing the due date is how you reschedule. To put a reminder off for a few days only, use Snooze instead.",
  shot=("detail",.17,.38,.5,.62)),
 dict(id="snooze", n=7, title="Snooze a reminder", kicker="Snoozing", icon="clock",
  lead="Not ready to pay yet? Snooze the reminder and Docket will remind you again later.",
  steps=[
   ("Open the reminder","Double-click it in a list."),
   ("Choose how long","Under Actions choose Snooze until tomorrow, Snooze 3 days or Snooze 1 week. A repeating reminder is never snoozed past its next date, so a weekly one has no 1 week choice."),
   ("Change your mind","Choose Remove snooze to go back to the normal reminder date."),
  ],
  tip="The Snooze button on a Windows notification does the same thing without opening Docket.",
  shot=None, mock="snooze"),
 dict(id="paid", n=8, title="Mark as paid", kicker="Finishing", icon="check",
  lead="Once you have paid, mark the reminder as paid and it stops reminding you.",
  steps=[
   ("Mark it","Open the reminder and choose Mark paid (or Mark as paid under Actions). You can also press Mark as paid on the notification. A repeating reminder has Done instead: it finishes this time and comes back on its next date."),
   ("Find it again","Paid reminders move to the Paid list, and still appear in All Reminders."),
   ("Paid by mistake?","Open it and choose Reopen."),
  ],
  tip="Marking as paid is only a note for you. Docket never makes payments. For something with no email, such as rent every month, choose + New recurring reminder at the top of a list, then choose Done each time.",
  shot=("all",.15,.08,.85,.9)),
 dict(id="archive", n=9, title="Archive, restore and delete", kicker="Tidying up", icon="archive",
  lead="Keep your lists short. Archive what you no longer need to see.",
  steps=[
   ("Archive one","Use the ... menu at the end of a row and choose Archive, or open the reminder and choose Archive."),
   ("Archive many","Select several rows (hold Ctrl or Shift) and choose Archive selected at the bottom."),
   ("Restore","Open the Archive list, open a reminder and choose Restore."),
   ("Delete for good","In the Archive choose Delete permanently. Docket asks you to confirm because this removes the stored email and attachments."),
  ],
  tip="When a payment has been overdue for a long time (30 days by default), Docket asks \"Still need to pay this?\" with Mark as paid, Archive or Keep.",
  shot=("all",.15,.08,.85,.9)),
 dict(id="notify", n=10, title="Reminders on your screen", kicker="Notifications", icon="bell",
  lead="Docket shows a Windows notification when a payment needs attention.",
  steps=[
   ("When they appear","On the reminder date, again on the due date, and then every day while the payment is overdue, at the reminder time you chose."),
   ("Several at once","If more than three are due together, Docket shows a single summary."),
   ("Use the buttons","Snooze, Mark as paid (Done for a repeating reminder, Mark as Received for a VAT reminder) or Open Docket right from the notification, even if the Docket window is closed. Clicking a notice, or Open Docket, opens that reminder."),
   ("Nothing showing?","Check that Windows notifications and Focus assist allow them. The bottom of the menu in Docket tells you whether notifications are on."),
  ],
  tip=None, shot=None, mock="toast"),
 dict(id="settings", n=11, title="Settings, colours and backups", kicker="Make it yours", icon="gear",
  lead="Open Settings at the bottom of the menu. It is grouped into cards. Choose Save settings, at the bottom of the window, after you change something.",
  steps=[
   ("Reminder time","In the Reminders card, set the time of day when reminders appear, on a 24-hour clock, for example 09:00."),
   ("Long-overdue prompt","Also under Reminders: how many days overdue before Docket asks if you still need to pay. The same card has a tick box to keep notices on screen until you act. Choose Send test notice to check that notices reach you. If Windows is blocking Docket's notices (or Do Not Disturb may be hiding them), Docket says so here and on the dashboard."),
   ("Start with Windows","In the Starting Docket card, tick Start Docket when I sign in to Windows so reminders are always on. Add Start in the tray to keep the window closed. If you move Docket to another folder, just start it from there once: Docket repairs the start-up entry itself."),
   ("Accent colour","In the Appearance card, pick one of six colours. It applies and saves at once."),
   ("Back up","In the Backup card, choose Back up now, or let Docket back up by itself once a week (Monday or Friday). To restore, pick a backup and choose Restore selected backup; it is applied the next time Docket starts."),
   ("Data folder and version","The Storage and about card shows where your data is kept and which version of Docket you have."),
  ],
  tip="Your emails, attachments and database live in the data folder shown in Settings. Nothing is sent over the internet.",
  shot=("settings",.17,.08,.55,.8)),
 dict(id="help", n=12, title="If something goes wrong", kicker="Help", icon="help",
  lead="The most common questions, answered.",
  steps=[
   ("The drag does not work","Check you are using Classic Outlook and that neither program runs as administrator. As a fallback, save the email as a .msg file and use Import Email."),
   ("I closed the window and reminders stopped","They should not. Look for the Docket icon in the tray. If you chose Exit, start Docket again."),
   ("I deleted something by mistake","Archived reminders can be restored. Permanently deleted ones cannot, but you can restore a backup from Settings."),
   ("Asking for help","The newest file in the Logs folder inside the data folder helps whoever supports you. It never contains the text of your emails."),
  ],
  tip=None, shot=None, mock="faq"),
]
ICONS = {
 "flag":"M5 21V4M5 4h11l-2 4 2 4H5","inbox":"M3 13l3-8h12l3 8M3 13v6h18v-6M3 13h5l1 3h6l1-3h5",
 "bell":"M6 17V11a6 6 0 1112 0v6l2 2H4zM10 21h4","grid":"M4 4h7v7H4zM13 4h7v7h-7zM4 13h7v7H4zM13 13h7v7h-7z",
 "mail":"M3 6h18v12H3zM3 7l9 7 9-7","edit":"M4 20h4L19 9l-4-4L4 16zM14 6l4 4",
 "clock":"M12 3a9 9 0 100 18 9 9 0 000-18zM12 7v5l3 2","check":"M12 3a9 9 0 100 18 9 9 0 000-18zM8 12l3 3 5-6",
 "archive":"M3 5h18v4H3zM5 9v10h14V9M10 13h4","gear":"M12 9a3 3 0 100 6 3 3 0 000-6zM12 2v3M12 19v3M2 12h3M19 12h3M5 5l2 2M17 17l2 2M5 19l2-2M17 7l2-2",
 "help":"M12 3a9 9 0 100 18 9 9 0 000-18zM9.5 9.5a2.5 2.5 0 115 0c0 1.5-2.5 2-2.5 3.5M12 17v.5",
}

import copy
OLD=_BASE
S={s["id"]:copy.deepcopy(s) for s in OLD}
def sec(id,**kw):
    d=S[id]; d.update(kw); return d
register=sec("register",shot=("dashboard",0,0,1,1),mock_after="regform")
register["steps"]=[("Open the Dashboard","Choose Dashboard in the menu on the left. You will see the dashed box that says \"Drag an Outlook email here\"."),
 ("Drag the email in","Drag one or more emails from Outlook onto the box. You can also drop them anywhere in the Docket window."),
 ("No drag and drop?","Click Import Email and choose an email you saved as a .msg file."),
 ("Check the details","Docket fills in the supplier from the sender. Change it if the supplier is someone else. Pick the payment due date, choose when to be reminded and add a note if you like."),
 ("Save","Choose Save reminder. If you dropped several emails, the next one appears straight away. Choose Skip this email to leave one out.")]
snooze=sec("snooze",shot=("detail",0,0,1,1),mock=None)
snooze["steps"]=[("Open the reminder","Double-click it in a list."),
 ("Choose how long","Under Actions choose Snooze until tomorrow, Snooze 3 days or Snooze 1 week."),
 ("Change your mind","Once a reminder is snoozed, a Remove snooze button appears next to the snooze buttons. Choose it to go back to the normal reminder date.")]
paid=sec("paid",shot=("detail",0,0,1,1))
archive=sec("archive",shot=("all",0,0,1,1),title="Archive reminders",lead="Keep your lists short. Archive what you no longer need to see.")
archive["steps"]=[("Archive one","Use the ... menu at the end of a row and choose Archive, or open the reminder and choose Archive."),
 ("Archive many","Select several rows (hold Ctrl or Shift) and choose Archive selected at the bottom. If one of them repeats, Docket asks first, because archiving stops it repeating.")]
archive["tip"]="When a payment has been overdue for a long time (30 days by default), Docket asks \"Still need to pay this?\" with Mark as paid, Archive or Keep."
restore=dict(id="restore",title="Restore or delete for good",kicker="Tidying up",icon="archive",
 lead="Archived reminders are not lost. You can bring one back, or remove it for good.",
 steps=[("Open the Archive","Choose Archive in the menu, then double-click the reminder."),
        ("Restore","Choose Restore and the reminder goes back to your normal lists."),
        ("Delete for good","Choose Delete permanently. Docket asks you to confirm, because this removes the stored email and attachments and cannot be undone.")],
 tip="Archived reminders never remind you and never show in the counts.",shot=("detail_archived",0,0,1,1))
recurring=dict(id="recurring",title="Recurring reminders",kicker="Things that come round again",icon="clock",
 lead="For rent, a weekly task or anything else with no email: make a reminder once and Docket brings it back every week or every month.",
 steps=[
  ("Create one","Choose + New recurring reminder, at the top of the Dashboard next to the search box or at the top of any list. Type a title, choose Every week or Every month, and pick the day: Monday to Sunday, or a day from 1 to 31."),
  ("Month-end days","A monthly reminder on the 29th, 30th or 31st falls on the last day of shorter months, for example the 28th of February."),
  ("Files and notes","Add notes if you like. Choose Add files to keep a PDF, a spreadsheet or any other file with the reminder; you can add more later from the reminder."),
  ("Spot it","Recurring reminders have a Recurring tag in the lists and show how they repeat (for example Every Friday). They appear on the Dashboard, the calendar and in the counts like any other reminder."),
  ("Press Done","When you have done it, open the reminder and choose Done, or press Done on the notification. It finishes this time and returns on the next date. Each Done is kept in the History on the reminder."),
  ("If you miss one","A reminder you have not finished shows as Overdue and reminds you every day, just like an unpaid invoice. When its next date arrives, Docket records the missed one in the History as Missed, moves to the new date and shows how many you missed."),
  ("Snoozing","Snooze works as usual, but never past the next date, so a weekly reminder cannot be snoozed for a week and no date is skipped."),
  ("Stop repeating","Open the reminder and choose Stop repeating. Docket warns you first, then moves it to the Archive. From the Archive you can delete it for good, or restore it to make it repeat again. Archiving it from a list does the same."),
 ],
 tip="A repeating reminder is never marked as paid and never appears in the Paid list. Done is just your own note for that date.",
 shot=("rec_dashboard",0,0,1,1),
 more=[("rec_new","Creating one: + New recurring reminder"),("rec_all","All Reminders: how each one repeats and what you missed"),
       ("rec_detail","A recurring reminder opened: History, Done and Stop repeating")])
vat=dict(id="vat",title="VAT reminders",kicker="Customers who must pay VAT",icon="clock",
 lead="Docket reads your VAT workbook once a period and makes one reminder for each customer, so you can follow each one from Received to VAT Captured.",
 steps=[
  ("Choose the workbook","Open Settings and, in the VAT workbook card, choose Browse and pick your VAT Excel file. Docket never changes that file: it copies it into its own folder and reads only the copy. It reads customer codes and names, never amounts."),
  ("Import the customers","Choose Import VAT customers, here or at the top of the Dashboard. Docket shows the VAT period from the workbook and the customers listed for it."),
  ("Pick the ones you need","Remove the customers you do not want a reminder for. Type a due date for each one, or choose one date and Apply to all. Choose when you want to be reminded, then Create reminders."),
  ("Next period","When the workbook has a new period, choose Import VAT customers again. Customers that already have a reminder for that period are skipped; only new customers are shown."),
  ("Spot them","VAT reminders show their title where the supplier would be, with a VAT tag beside it, and the period and VAT status. Tick VAT only above a list to see just those. On the Dashboard, the VAT, Recurring and Standard buttons above the table narrow it to one kind; click the active one again to show everything."),
  ("Follow the steps","Each VAT row carries a coloured status label beside its VAT tag: grey for Not started, blue for Received, violet for Captured. On the Dashboard each VAT row has a button beside its due date that offers the next step; you can also open a reminder and choose Mark as Received, then Mark as Captured, then Mark as VAT Captured. The steps go in that order and cannot be undone. Once you mark Received, Docket stops sending notices for that customer."),
  ("Finish","Mark as VAT Captured finishes the reminder and moves it straight to the Archive. Reminders from earlier periods that are not finished are left as they are."),
  ("Notes","Use the Notes box on the reminder for anything you want to remember about the customer."),
 ],
 tip="A VAT reminder is never marked as paid. Its own status (Received, Captured, VAT Captured) is how you finish it.",
 shot=("vat_dashboard",0,0,1,1),
 more=[("vat_settings","Settings: the VAT workbook card"),("vat_review","After Import VAT customers: the review screen"),
       ("vat_all","All Reminders with VAT only ticked"),("vat_detail","A VAT reminder opened")])
order=["start","register","remind","find","view","edit","snooze","paid"]
out=[S[i] for i in order]
out[1]=register; out[6]=snooze; out[7]=paid
out+= [recurring,vat,archive,restore,S["notify"],S["settings"],S["help"]]
for i,s in enumerate(out,1): s["n"]=i
SECTIONS=out
# rects as fractions of each screenshot (dashboard/all 1920x1080, detail 1920x1200, settings 1920x1300)
SPOTS={
 "start":[None,None,(.021,.92,.089,.06)],
 "register":[(.004,.157,.115,.039),(.14,.271,.689,.084),(.746,.293,.068,.039),None,None],
 "remind":[(.157,.515,.115,.027),(.157,.574,.135,.027),(.157,.6075,.151,.015)],
 "find":[(.14,.143,.689,.109),(.8375,.143,.146,.34),(.004,.157,.115,.287),(.855,.058,.102,.05)],
 "view":[(.157,.11,.225,.05),(.166,.26,.091,.03),(.166,.302,.332,.05)],
 "edit":[(.157,.11,.225,.05),(.157,.408,.35,.327),(.157,.751,.071,.035)],
 "snooze":[(.157,.11,.225,.05),(.232,.833,.269,.038),None],
 "paid":[(.157,.833,.07,.038),(.004,.328,.115,.035),None],
 "archive":[(.95,.60,.025,.03),(.909,.93,.0745,.037)],
 "restore":[(.004,.361,.115,.035),(.157,.385,.052,.038),(.214,.385,.102,.038)],
 "settings":[(.168,.187,.264,.048),(.168,.251,.264,.048),(.168,.396,.182,.054),(.167,.61,.158,.052),(.467,.426,.262,.16),(.467,.682,.262,.099)],
}
