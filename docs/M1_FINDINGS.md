# M1 findings: Outlook drag-and-drop proof of concept

Date: 2026-12-17. Machine: Windows 11 (build 26300), Classic Outlook (OUTLOOK.EXE), PoC not elevated, .NET 10.0.16.
Six drops: one email, one email without attachments, one with several attachments, an attachment, the same email twice, three emails at once. No email content is stored in the repo.

## Verdict: GO for the OLE virtual-file approach (ADR-002 accepted)
Every dragged email was delivered, saved as a valid compound file (8 of 8 items fetched, 7 emails) in 16-35 ms each.
Once the encoding fix below was applied, MsgReader parsed all 7 saved `.msg` files offline (verified with a test harness on the user's saved files: subject, sender, text/HTML/RTF bodies, attachments with inline flags all present).
The Outlook COM `SaveAs` fallback is **not needed**.

## What Outlook actually offers
- Formats: `FileGroupDescriptor(W)`, `FileContents` (`TYMED_ISTORAGE` and `TYMED_ISTREAM` both accepted for messages; `HGLOBAL` refused), `FileNameW` (`TYMED_FILE`), `RenPrivate*`, `CSV`, `CF_TEXT/UNICODETEXT`, `DragImageBits`, `DragContext`. No `CF_HDROP` for emails.
- Descriptors: one per email, name is the subject plus `.msg`. **Flags were 0 in the PoC; real Outlook later sent a size for every email (M3 test).** Never trust or require a size; stream until the end.
- `IStorage` was received for every email; `StgCreateDocfile` + `CopyTo` + `Commit` produced the file. This is the primary path.
- The plain cast of the WPF `DataObject` to COM `IDataObject` worked every time (path A). The reflection fallback was never needed and should be dropped from the product.
- Multi-select (3 emails) gives 3 descriptors and works by `lindex`.
- Dragging an attachment gives a different shape: `CF_HDROP`, `Shell IDList Array`, a descriptor with a size and flags `0x8000006C`, `FileContents` as `ISTREAM` only, and the content is not a compound file. Detection rule: ~~the descriptor has a size~~ (found wrong in M3 testing: real emails also carry a size) / no compound-file signature, so reject with a message ("drag the email, not an attachment"). Only the content decides.
- Same email dragged twice: **different bytes** (same size, different SHA-256). A content hash cannot detect duplicates, which confirms the two-tier plan (Message-ID, then normalised key fields).

## Problems found and fixes
| Problem | Cause | Fix |
|---|---|---|
| All 7 parses failed (`TypeInitializationException` in `MsgReader.Rtf.Font`, `NotSupportedException` encoding 1252) | .NET does not register legacy code pages by default | `Encoding.RegisterProvider(CodePagesEncodingProvider.Instance)` at startup. Fixed in the PoC; **must be in Docket's composition root** and covered by an integration test |

## Not verified
- Emails over 25 MB, emails with only inline images, New Outlook drag, Outlook with an elevated/non-elevated mismatch, and the "does Outlook open the saved `.msg` correctly" check.
- Whether the real attachment extraction (with the encoding fix) works inside the published single-file exe on Windows. Re-run the PoC once with the fixed build and send back the new `findings.md`.
- `IStream` from `FileContents` for an email (accepted by `QueryGetData`) was not exercised; not needed.
- Message-ID extraction from MsgReader (`Headers`) not yet checked; needed for M3 duplicate detection.
- Threading: all copies ran on the UI thread and took under 40 ms; moving the copy off the UI thread is not necessary for typical mail. Large mail untested.

## Consequences for M3
Keep the OLE reader as designed. Do not read sizes from descriptors. Add the code-page registration. Detect attachment drags. Write fixture-based tests from generated MSG files (never from real emails).
