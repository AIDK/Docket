# ADR-002: Email import mechanism

Status: **Accepted** (2026-12-17), confirmed by the Milestone 1 proof of concept on Classic Outlook. See `docs/M1_FINDINGS.md`.

M1 result: `IStorage` was delivered for every email and copied to a valid `.msg` in under 40 ms; MsgReader parses the result once legacy code pages are registered (`Encoding.RegisterProvider(CodePagesEncodingProvider.Instance)`). Descriptor sizes are unreliable (absent in the PoC, present for every email in the M3 test), so content decides. The Outlook COM fallback (point 3) is not needed and stays only as a documented option. Large emails and New Outlook remain untested.

## Context
Classic Outlook exposes dragged mail as virtual files (`FileGroupDescriptorW` + `FileContents`, usually `TYMED_ISTORAGE`). WPF's managed data-object API cannot fetch these correctly. See OUTLOOK_INTEGRATION.md.

## Decision
1. Primary: read the COM `IDataObject` directly, enumerate descriptors, fetch each `FileContents` by `lindex`, convert `IStorage` to an `.msg` file via `StgCreateDocfile`/`CopyTo`, copy `IStream` items to file.
2. Stage to a temp folder, parse with MsgReader, then move atomically into `Emails/{yyyy}/{MM}/{ReminderId}/` inside one DB transaction + file-move unit; clean up staging on failure.
3. Fallback (only if M1 shows R1 is unworkable): Outlook COM object model `Selection.SaveAs(.., olMSG)` triggered when a drop is detected.
4. Never modify the stored MSG; attachments are extracted copies.

## Consequences
Direct COM interop code is the riskiest piece; it is isolated behind `IEmailImportService` so the UI, storage and database do not depend on how the MSG was obtained. Outlook cannot be automated in CI, so correctness relies on fixture MSGs plus the manual M1/M3 checklist.

## Alternatives
Outlook COM only (requires Outlook running and security prompts, more dependencies); Outlook add-in (out of scope, deployment burden); watching an export folder (changes the user's workflow).

## M3 implementation decisions (2026-12-17)
- **Two-step import.** `IEmailImportService.PrepareAsync` copies the dragged items to `Staging/{id}/`, parses them (MsgReader), extracts attachments, hashes the file and checks for duplicates, without touching the database. `CommitAsync` runs once the registration screen (M4) has a due date: it re-checks duplicates, renames the staging folder to `Emails/yyyy/MM/{id}/` and inserts the reminder and attachments in one database transaction. If the insert fails the folder is moved back to staging and nothing is saved. `DiscardAsync` and `CleanStagingAsync` (run at startup) remove staging folders. A reminder is never saved without a due date, so no draft state or nullable due date was added.
- **Thread rule.** The OLE data object belongs to Outlook and is only valid during the drop, so the `FileContents` copy runs synchronously on the UI thread before the first await (typically under 40 ms in M1). Parsing, hashing, duplicate lookup and the final move run off the UI thread. Very large emails will block the UI for the length of the copy; this is the open large-email item from M1 and is on the M3 test checklist.
- **Attachment drags** are rejected when the copied content is not an Outlook compound file. ~~Rejecting on a descriptor size~~ was tried first and was wrong: the M3 manual test (2026-12-18) showed a real Classic Outlook sends a size flag for every email, so all four test emails were rejected as attachments. The size flag is now only logged. A dragged `.msg` attachment is a valid message and is accepted; a compound file that is not a message (an old .doc, say) fails later as "unreadable". If Outlook offers a stream first, the reader asks once for a storage.
- **Duplicates** are detected by content hash, then Message-ID (stored normalised), then normalised subject + sender + received time. A duplicate is reported and not imported; there is no override in M3. Two copies in one drop are detected against each other.
- **Error taxonomy** (`ImportErrorKind`): not an Outlook email, attachment dragged, Outlook read failed, unreadable message, too large (256 MB), disk full, storage failed, duplicate, unexpected. Each has a plain-language message. An elevated/non-elevated mismatch (UIPI) cannot be detected: Windows blocks the drop before Docket sees it.
- **Reflection fallback removed.** The M1 PoC's second route to the COM object (WPF internals) was never needed and is not in the product.
- **Verification (updated 2026-12-18):** normal email drags through this code were verified on Classic Outlook. Still not run: emails over 25 MB, attachment drag and Explorer file import. Message-ID extraction from real Outlook messages has not been separately confirmed.
