# Outlook integration (drag and drop)

Scope: **Classic Outlook for Microsoft 365** (desktop, MAPI). "New Outlook" (WebView2) and Outlook on the web do not expose the same OLE formats and are out of scope; the drop zone must detect and explain this.

> Status (2026-12-18): implemented in M3 and verified on Classic Outlook for normal email drags. This document is the pre-implementation design; where it differs, the M3 decisions in `DECISIONS/ADR-002-EMAIL-IMPORT.md` apply (notably duplicate detection).

## How Outlook exposes dragged mail
Outlook does not put a real `.msg` on disk and usually does not offer `CF_HDROP`. It offers a virtual-file data object:

| Format | Meaning |
|---|---|
| `FileGroupDescriptorW` (`CFSTR_FILEDESCRIPTORW`) | `FILEGROUPDESCRIPTORW`: count + `FILEDESCRIPTORW[]` (file names, sizes, flags) |
| `FileGroupDescriptor` | ANSI variant (fallback) |
| `FileContents` (`CFSTR_FILECONTENTS`) | one item per descriptor, addressed by `FORMATETC.lindex`; **medium is typically `TYMED_ISTORAGE`** for messages (a COM structured storage that *is* the MSG), `TYMED_ISTREAM` for some items |
| `RenPrivateMessages`, `Outlook Express Message ID`, `Object Descriptor`, `CSV`, `Text`/`UnicodeText` | Outlook-private/summary data; do not rely on them |

## Why WPF's built-in API is not enough
`System.Windows.DataObject.GetData("FileContents")` returns a stream for index 0 only, cannot select `lindex`, and cannot return `TYMED_ISTORAGE`. We must go through `System.Runtime.InteropServices.ComTypes.IDataObject` directly:
1. Cast the dropped `IDataObject` to the COM `IDataObject` (WPF `DataObject` implements it).
2. Read `FileGroupDescriptorW` via `GetData` (HGLOBAL) and marshal the structure manually.
3. For each index `i`: `FORMATETC{cfFormat=FileContents, dwAspect=CONTENT, lindex=i, tymed=ISTORAGE|ISTREAM}`; call `GetData` and branch on `STGMEDIUM.tymed`.
4. `TYMED_ISTORAGE`: create a temp compound file with `StgCreateDocfile`, `IStorage.CopyTo` into it, commit; the result is the `.msg`. (Needs validation that the produced file opens in Outlook and MsgReader; M1 verifies.)
5. `TYMED_ISTREAM`: copy to file in chunks.
6. Release the `STGMEDIUM` (`ReleaseStgMedium`) and COM pointers deterministically.

## Threading
The data object is only valid during/shortly after the drop and is tied to the source app. Read and stage everything to a temp staging folder during the drop handling (STA/UI thread, but with the heavy copy done carefully and progress shown), then do parsing, hashing, DB work asynchronously. Do not hold the `IDataObject` across `await`. For very large messages, evaluate whether the copy can be moved to a dedicated STA thread (marshalled proxy) without breaking the object lifetime; M1 measures this.

## Risks and fallbacks
| Risk | Mitigation |
|---|---|
| Outlook delivers `IStorage` and the copy yields an unreadable/incomplete MSG | M1 PoC with attachment/embedded-image/large cases; fall back to the Outlook COM object model (`Selection[i].SaveAs(path, olMSG)`) as an alternative path, at the cost of an Outlook PIA/late-bound dependency and Outlook needing to be running |
| Descriptor sizes unreliable (absent in the PoC, present for every email in the M3 test) | content decides: a size only refuses early when over the limit; the copy stops at the limit or when the first bytes are not a compound file |
| Multiple emails: descriptor count > 1 | iterate by `lindex`; per-item error isolation |
| Outlook elevated vs Docket not (UIPI) | document; detect and show hint; never elevate Docket |
| Name collisions: all subjects → same filename, illegal chars, long names | sanitise; store as `original.msg`; keep subject in DB |
| Dragging an *attachment* instead of an email | detect by extension/content (OLE compound file with MAPI props) and show message |
| Dragging while Outlook is in "Cached/Online" modes, big messages are slow | progress UI, cancellation, async post-processing |
| MsgReader fails on odd MSGs (unicode vs ANSI, TNEF, signed/encrypted) | catch, keep `original.msg`, store as "imported with warnings"; metadata falls back to descriptor name |
| Inline images / `Content-ID` attachments | parse flags; store with `IsInline`; show separately from "real" attachments |
| Encrypted/IRM/S-MIME mail | out of scope for parsing, still preserved as MSG |

## MSG parsing
Preferred: **MsgReader** (MIT, maintained) for subject, sender, recipients, dates, body, attachments (incl. nested messages, inline flags). Evaluate in M1 against .NET target, trimming, and failures. Fallback: OpenMcdf plus own MAPI property-stream reading (more work).

## Duplicate detection
SHA-256 of the staged MSG is unreliable across drags (Outlook may rewrite properties), so detection is two-tier: (1) Internet Message-ID if present, (2) hash of normalised key fields (sender, subject, received time, attachment names+sizes). Content hash alone is kept as a bonus. On duplicate: tell the user and offer to open the existing reminder.

## M1 test checklist (user-run, Classic Outlook)
No attachments · one PDF · multiple attachments · embedded images · several emails at once · a large email (e.g. >25 MB) · an email already imported · dragging an attachment · New Outlook drag (expect graceful message).
