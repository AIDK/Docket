# ADR-002: Email import mechanism

Status: **Accepted** (2026-12-17), confirmed by the Milestone 1 proof of concept on Classic Outlook. See `docs/M1_FINDINGS.md`.

M1 result: `IStorage` was delivered for every email and copied to a valid `.msg` in under 40 ms; MsgReader parses the result once legacy code pages are registered (`Encoding.RegisterProvider(CodePagesEncodingProvider.Instance)`). Emails come without descriptor sizes. The Outlook COM fallback (point 3) is not needed and stays only as a documented option. Large emails and New Outlook remain untested.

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
