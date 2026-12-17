using System.Diagnostics;
using Docket.OutlookPoc.Models;
using Docket.OutlookPoc.Msg;
using Docket.OutlookPoc.Util;

namespace Docket.OutlookPoc.Ole;

/// <summary>
/// Runs one drop end to end: formats, descriptors, per-index fetch, save, parse, extract.
/// Runs synchronously on the UI (STA) thread inside the Drop event: the data object belongs to the source app and
/// must not be held across awaits. Whether the copy could move to another thread is a question for the findings.
/// </summary>
internal static class DropProcessor
{
    public static DropResult Process(System.Windows.IDataObject wpfData, string runFolder, int number, string scenario)
    {
        var total = Stopwatch.StartNew();
        var folder = Path.Combine(runFolder, $"drop-{number:000}");
        Directory.CreateDirectory(folder);

        var result = new DropResult { Number = number, StartedAt = DateTimeOffset.Now, Scenario = scenario, Folder = folder };

        var candidates = DataObjectAccess.GetCandidates(wpfData).ToList();
        if (candidates.Count == 0)
        {
            result.DataObjectPath = "none (no COM IDataObject reachable)";
            result.Notes.Add("Could not get a COM IDataObject from the WPF drop data. The drop target may need to be a native OLE IDropTarget.");
            Finish(result, total);
            return result;
        }

        result.Formats.AddRange(FormatInspector.List(candidates[0].Instance));

        var working = candidates[0];
        var descriptorSource = "none";
        foreach (var candidate in candidates)
        {
            var (items, source) = DescriptorReader.Read(candidate.Instance);
            if (items.Count > 0)
            {
                working = candidate;
                descriptorSource = source;
                result.Descriptors.AddRange(items);
                break;
            }
        }

        result.DataObjectPath = working.Description;
        result.Notes.Add($"Descriptors read from: {descriptorSource}");

        if (result.Descriptors.Count == 0)
        {
            ExplainNoDescriptors(result);
            Finish(result, total);
            return result;
        }

        foreach (var descriptor in result.Descriptors)
        {
            result.Items.Add(ProcessItem(descriptor, candidates, working, folder, result));
        }

        Finish(result, total);
        return result;
    }

    private static ItemResult ProcessItem(
        DescriptorInfo descriptor,
        List<DataObjectAccess.Candidate> candidates,
        DataObjectAccess.Candidate working,
        string folder,
        DropResult drop)
    {
        var item = new ItemResult { Index = descriptor.Index, DescriptorName = descriptor.FileName, DescriptorSize = descriptor.Size };

        var extension = Path.GetExtension(descriptor.FileName);
        var isMsgByName = extension.Equals(".msg", StringComparison.OrdinalIgnoreCase);
        var safeName = isMsgByName
            ? $"item-{descriptor.Index}.msg"
            : $"item-{descriptor.Index}-{FileNames.Sanitize(descriptor.FileName, "file")}";
        var destination = FileNames.CombineUnder(folder, safeName);

        // Try the candidate that produced the descriptors first, then the others.
        foreach (var candidate in new[] { working }.Concat(candidates.Where(c => c != working)))
        {
            item.FetchError = null;
            item.TymedReceived = null;
            VirtualFileReader.FetchToFile(candidate.Instance, descriptor.Index, destination, item);
            if (item.Saved)
            {
                if (candidate != working)
                {
                    drop.Notes.Add($"Item {descriptor.Index} only worked via data object path {candidate.Description}.");
                }

                break;
            }
        }

        if (!item.Saved)
        {
            return item;
        }

        if (!item.HasCompoundFileHeader)
        {
            drop.Notes.Add($"Item {descriptor.Index} is not an OLE compound file, so it is not an Outlook message. It is probably a dragged attachment or another file ({extension}).");
            return item;
        }

        var parse = Stopwatch.StartNew();
        try
        {
            item.Msg = MsgInspector.Inspect(destination, Path.Combine(folder, $"item-{descriptor.Index}-attachments"));
        }
        catch (Exception ex)
        {
            item.ParseError = $"{ex.GetType().Name}: {ex.Message}";
        }
        finally
        {
            parse.Stop();
            item.ParseMs = parse.ElapsedMilliseconds;
        }

        return item;
    }

    private static void ExplainNoDescriptors(DropResult result)
    {
        var names = result.Formats.Select(f => f.Name).ToList();
        if (names.Contains("CF_HDROP"))
        {
            result.Notes.Add("The source offered CF_HDROP (real files on disk) but no virtual-file descriptors. That is a normal file drop, not an Outlook message drag.");
        }
        else if (names.Count == 0)
        {
            result.Notes.Add("The source offered no formats at all.");
        }
        else
        {
            result.Notes.Add("No FileGroupDescriptorW/FileGroupDescriptor. If this came from New Outlook or Outlook on the web, that is expected: only Classic Outlook offers the virtual-file format. Docket will need to detect this and tell the user.");
        }
    }

    private static void Finish(DropResult result, Stopwatch total)
    {
        total.Stop();
        result.TotalMs = total.ElapsedMilliseconds;
    }
}
