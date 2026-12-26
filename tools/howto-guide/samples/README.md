# Sample data for the How To screenshots

Everything here is made up. No real customer, workbook or amount is used. Never replace it with real data.

- `VAT sample workbook.xlsx`: a fake VAT workbook (`control!C6` = 202611, `schedule` rows from 17: code, customer, period). 14 customers.
- `seed/Data/Database/reminders.db`: a Docket database with 9 of those 14 customers already imported as VAT reminders (a mix of Not started, Received and Captured), three email reminders, one recurring reminder, and the VAT workbook path set to `C:\Docket sample\VAT sample workbook.xlsx`. The review screen therefore shows the 5 new customers. Due dates are relative to the day the seed was made (2026-12-26), so use it the same day or re-make it.

To take screenshots: copy the workbook to `C:\Docket sample\`, copy `seed\` into a new temp folder, set `DOCKET_ROOT` to that temp folder (the app then never touches real data), run Docket, and capture the whole window at 1920 px wide or more. Do not run it while a real Docket is running.

## Recurring screenshots
`seed-recurring/Data/Database/reminders.db` is a second made-up database (no VAT): four recurring reminders (weekly timesheets on Fridays with a history of Done and Missed and "Missed 2 times", monthly rent with two Done, a weekly stock check, monthly hosting) and three email reminders. Same rules as above: copy the `seed-recurring` folder's contents into a new temp folder and point `DOCKET_ROOT` at it. Dates are relative to 2026-12-26.
