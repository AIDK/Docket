# Docket M1: Outlook drag-and-drop proof of concept

Throwaway WPF app (.NET 10). It is **not** the Docket application and none of it is shipped as is; M3 productionises what works.
It proves (or disproves) that Docket can receive emails dragged from **Classic Outlook** via the OLE virtual-file formats
(`FileGroupDescriptorW` + `FileContents`, usually `IStorage`), save them as `.msg`, read them with MsgReader and extract attachments.

## What it does on each drop
1. Lists every data format the source offers (with tymed).
2. Reads the file descriptors (names, sizes, flags) by hand.
3. Fetches `FileContents` per index; handles `IStorage` (copied to a new compound file), `IStream` and `HGLOBAL`.
4. Saves each item as `item-N.msg`, checks the OLE signature, opens it with MsgReader (subject, sender, attachments).
5. Extracts attachments (sanitised names, never opened or executed) and nested messages.
6. Appends everything to `findings.md`. Email bodies are never written.

## Run it (Windows 11, Classic Outlook for Microsoft 365)
Prerequisites: .NET 10 SDK. Start Docket PoC and Outlook **normally (not as administrator)**.
```
cd poc\Docket.OutlookPoc
dotnet run
```
Outlook must be **Classic Outlook** (the "Try the new Outlook" toggle off). Output goes to `Documents\DocketPoc\run-<timestamp>\`.

## Test matrix (from docs/OUTLOOK_INTEGRATION.md)
Type a label in "Scenario label" before each drop so the report shows what you did, then drag from the Outlook message list:

| # | Scenario |
|---|---|
| 1 | One email, no attachments |
| 2 | One email with one PDF |
| 3 | One email with several attachments |
| 4 | One email with embedded (inline) images |
| 5 | Several emails selected at once |
| 6 | A large email (over 25 MB, if you have one) |
| 7 | The same email dragged twice |
| 8 | An **attachment** dragged from the reading pane (expect "not an email" note) |
| 9 | Drag from New Outlook (expect no descriptors; optional) |

## What to send back
1. `findings.md` from the run folder. By default subject, sender and file names are redacted; tick "Include subject and sender" only if you are happy to share them.
2. Which Outlook build you used (File > Office Account > About Outlook) and whether it was Classic.
3. For anything that failed: what you saw on screen, and whether Outlook or the PoC hung.
4. Optional: open one saved `item-N.msg` by double-clicking it. Does Outlook show it correctly, with attachments?

Do not send the `.msg` files themselves.
