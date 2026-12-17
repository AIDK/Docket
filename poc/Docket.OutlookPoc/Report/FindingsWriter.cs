using System.Text;
using Docket.OutlookPoc.Models;

namespace Docket.OutlookPoc.Report;

/// <summary>Builds the markdown report. Email content (subject, sender, file names) is only included when asked for.</summary>
internal static class FindingsWriter
{
    public static string BuildFull(EnvironmentInfo env, IReadOnlyList<DropResult> drops, bool includeMetadata)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Docket M1 findings: Outlook drag-and-drop proof of concept");
        sb.AppendLine();
        sb.AppendLine($"Generated: {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}");
        sb.AppendLine($"Subject, sender and file names included: **{(includeMetadata ? "yes" : "no (redacted)")}**. Email bodies are never written to this report.");
        sb.AppendLine();
        sb.AppendLine("## Environment");
        sb.AppendLine();
        sb.AppendLine($"- OS: {env.Os}");
        sb.AppendLine($"- Runtime: {env.Runtime}");
        sb.AppendLine($"- Docket PoC running elevated: {(env.IsElevated ? "**YES (drops from a normal Outlook will be blocked by UIPI)**" : "no")}");
        sb.AppendLine($"- Outlook processes seen at start: {(env.OutlookProcesses.Count == 0 ? "none" : string.Join(", ", env.OutlookProcesses))}");
        sb.AppendLine();
        sb.AppendLine("## Summary");
        sb.AppendLine();
        AppendSummary(sb, drops);
        sb.AppendLine();
        foreach (var drop in drops)
        {
            sb.Append(BuildDrop(drop, includeMetadata));
        }

        return sb.ToString();
    }

    public static string BuildDrop(DropResult drop, bool includeMetadata)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"## Drop {drop.Number}: {(string.IsNullOrWhiteSpace(drop.Scenario) ? "(no scenario label)" : drop.Scenario)}");
        sb.AppendLine();
        sb.AppendLine($"- Time: {drop.StartedAt:HH:mm:ss}, total {drop.TotalMs} ms");
        sb.AppendLine($"- COM data object obtained via: {drop.DataObjectPath}");
        sb.AppendLine($"- Output folder: `{drop.Folder}`");
        sb.AppendLine();

        sb.AppendLine("### Formats offered by the source");
        sb.AppendLine();
        sb.AppendLine("| Id | Format | Tymed | Aspect |");
        sb.AppendLine("|---|---|---|---|");
        foreach (var f in drop.Formats)
        {
            sb.AppendLine($"| {f.Id} | `{f.Name}` | {f.Tymeds} | {f.Aspect} |");
        }

        sb.AppendLine();
        sb.AppendLine("### File descriptors");
        sb.AppendLine();
        if (drop.Descriptors.Count == 0)
        {
            sb.AppendLine("None. No FileGroupDescriptorW/FileGroupDescriptor was offered.");
        }
        else
        {
            sb.AppendLine("| # | Name | Size reported | Flags | Attributes |");
            sb.AppendLine("|---|---|---|---|---|");
            foreach (var d in drop.Descriptors)
            {
                sb.AppendLine($"| {d.Index} | {Name(d.FileName, includeMetadata)} | {(d.Size is { } s ? s.ToString() : "not provided")} | 0x{d.Flags:X} | 0x{d.Attributes:X} |");
            }
        }

        sb.AppendLine();
        foreach (var item in drop.Items)
        {
            AppendItem(sb, item, includeMetadata);
        }

        if (drop.Notes.Count > 0)
        {
            sb.AppendLine("### Notes");
            sb.AppendLine();
            foreach (var n in drop.Notes)
            {
                sb.AppendLine($"- {n}");
            }

            sb.AppendLine();
        }

        return sb.ToString();
    }

    private static void AppendItem(StringBuilder sb, ItemResult item, bool includeMetadata)
    {
        sb.AppendLine($"### Item {item.Index}");
        sb.AppendLine();
        sb.AppendLine($"- QueryGetData(FileContents, lindex={item.Index}): {item.TymedSupport}");
        sb.AppendLine($"- Medium received: {item.TymedReceived ?? "none"}; fetch took {item.FetchMs} ms");
        sb.AppendLine($"- Descriptor size: {(item.DescriptorSize is { } s ? s.ToString() : "not provided")}; bytes saved: {item.BytesSaved}");
        sb.AppendLine($"- Saved file starts with OLE compound-file signature: {(item.HasCompoundFileHeader ? "yes" : "no")}");
        if (item.FetchError is not null)
        {
            sb.AppendLine($"- **Fetch error:** {item.FetchError}");
        }

        if (item.ParseError is not null)
        {
            sb.AppendLine($"- **MsgReader error:** {item.ParseError}");
        }

        if (item.Msg is { } msg)
        {
            sb.AppendLine($"- MsgReader parse OK in {item.ParseMs} ms");
            sb.AppendLine($"- Subject: {(includeMetadata ? msg.Subject ?? "(none)" : $"(redacted, {msg.Subject?.Length ?? 0} chars)")}");
            sb.AppendLine($"- Sender: {(includeMetadata ? $"{msg.SenderName} <{msg.SenderEmail}>" : $"(redacted, address {(string.IsNullOrEmpty(msg.SenderEmail) ? "missing" : "present")})")}");
            sb.AppendLine($"- Attachments: {msg.AttachmentCount} ({msg.InlineAttachmentCount} inline, {msg.NestedMessageCount} nested messages)");
            if (msg.Attachments.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("| Name | Saved as | Bytes | Inline | Nested msg | Executable ext | Error |");
                sb.AppendLine("|---|---|---|---|---|---|---|");
                foreach (var a in msg.Attachments)
                {
                    sb.AppendLine($"| {Name(a.OriginalName, includeMetadata)} | {Name(a.SavedAs, includeMetadata)} | {a.Bytes} | {a.IsInline} | {a.IsNestedMessage} | {a.IsExecutableExtension} | {a.Error ?? ""} |");
                }
            }
        }

        sb.AppendLine();
    }

    private static void AppendSummary(StringBuilder sb, IReadOnlyList<DropResult> drops)
    {
        if (drops.Count == 0)
        {
            sb.AppendLine("No drops yet.");
            return;
        }

        var items = drops.SelectMany(d => d.Items).ToList();
        var noDescriptor = drops.Count(d => d.Descriptors.Count == 0);
        sb.AppendLine($"- Drops: {drops.Count} ({noDescriptor} without any file descriptor)");
        sb.AppendLine($"- Items fetched and saved: {items.Count(i => i.Saved)} of {items.Count}");
        sb.AppendLine($"- Items that look like OLE compound files: {items.Count(i => i.HasCompoundFileHeader)}");
        sb.AppendLine($"- Items parsed by MsgReader: {items.Count(i => i.Parsed)} of {items.Count(i => i.Saved)} saved");
        var mediums = items.Where(i => i.TymedReceived is not null).GroupBy(i => i.TymedReceived).Select(g => $"{g.Key} x{g.Count()}");
        sb.AppendLine($"- Media received: {string.Join(", ", mediums.DefaultIfEmpty("none"))}");
        sb.AppendLine($"- Slowest fetch: {(items.Count == 0 ? 0 : items.Max(i => i.FetchMs))} ms");
        sb.AppendLine();
        var allOk = items.Count > 0 && items.All(i => i.Saved && i.Parsed);
        sb.AppendLine(allOk
            ? "**Indicative result: every dropped item was fetched, saved and parsed. The OLE virtual-file approach looks viable.** (Needs the full test matrix before ADR-002 is closed.)"
            : "**Indicative result: not every item succeeded. See the per-item errors below; the Outlook COM fallback may be needed.**");
    }

    private static string Name(string? name, bool includeMetadata)
    {
        if (string.IsNullOrEmpty(name))
        {
            return "";
        }

        if (includeMetadata)
        {
            return $"`{name}`";
        }

        var ext = Path.GetExtension(name);
        return $"(redacted, {name.Length} chars, ext `{ext}`)";
    }
}
