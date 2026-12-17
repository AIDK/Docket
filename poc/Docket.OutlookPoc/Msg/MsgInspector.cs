using Docket.OutlookPoc.Models;
using Docket.OutlookPoc.Util;
using MsgReader.Outlook;

namespace Docket.OutlookPoc.Msg;

/// <summary>Opens a saved .msg with MsgReader, reads subject/sender and extracts attachments.</summary>
internal static class MsgInspector
{
    private static readonly HashSet<string> ExecutableExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".bat", ".cmd", ".com", ".scr", ".msi", ".ps1", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh",
        ".lnk", ".jar", ".hta", ".reg", ".dll", ".cpl", ".pif",
    };

    public static MsgInfo Inspect(string msgPath, string attachmentsDirectory)
    {
        using var message = new Storage.Message(msgPath);

        var extracted = new List<ExtractedAttachment>();
        var inline = 0;
        var nested = 0;
        var position = 0;

        foreach (var attachment in message.Attachments)
        {
            position++;
            switch (attachment)
            {
                case Storage.Attachment file:
                {
                    if (file.IsInline)
                    {
                        inline++;
                    }

                    extracted.Add(Save(file.FileName, file.Data, file.IsInline, false, attachmentsDirectory, position));
                    break;
                }

                case Storage.Message nestedMessage:
                {
                    nested++;
                    var name = string.IsNullOrWhiteSpace(nestedMessage.FileName)
                        ? $"{nestedMessage.Subject ?? "nested message"}.msg"
                        : nestedMessage.FileName;
                    extracted.Add(SaveNested(nestedMessage, name, attachmentsDirectory, position));
                    break;
                }

                default:
                    extracted.Add(new ExtractedAttachment(
                        attachment?.GetType().Name ?? "(null)", "", 0, false, false, false, "Unknown attachment type"));
                    break;
            }
        }

        return new MsgInfo(
            message.Subject,
            message.Sender?.DisplayName,
            message.Sender?.Email,
            extracted.Count,
            inline,
            nested,
            extracted);
    }

    private static ExtractedAttachment Save(
        string? originalName, byte[]? data, bool isInline, bool isNested, string directory, int position)
    {
        try
        {
            Directory.CreateDirectory(directory);
            var safe = FileNames.Sanitize(originalName, $"attachment-{position}");
            var unique = FileNames.MakeUnique(directory, safe);
            var path = FileNames.CombineUnder(directory, unique);
            File.WriteAllBytes(path, data ?? []);
            return new ExtractedAttachment(
                originalName ?? "", unique, data?.LongLength ?? 0, isInline, isNested,
                ExecutableExtensions.Contains(Path.GetExtension(unique)), null);
        }
        catch (Exception ex)
        {
            return new ExtractedAttachment(originalName ?? "", "", 0, isInline, isNested, false, ex.GetType().Name + ": " + ex.Message);
        }
    }

    private static ExtractedAttachment SaveNested(Storage.Message nestedMessage, string name, string directory, int position)
    {
        try
        {
            Directory.CreateDirectory(directory);
            var safe = FileNames.Sanitize(name, $"attachment-{position}.msg");
            if (!safe.EndsWith(".msg", StringComparison.OrdinalIgnoreCase))
            {
                safe += ".msg";
            }

            var unique = FileNames.MakeUnique(directory, safe);
            var path = FileNames.CombineUnder(directory, unique);
            using (var output = File.Create(path))
            {
                nestedMessage.Save(output);
            }

            return new ExtractedAttachment(name, unique, new FileInfo(path).Length, false, true, false, null);
        }
        catch (Exception ex)
        {
            return new ExtractedAttachment(name, "", 0, false, true, false, ex.GetType().Name + ": " + ex.Message);
        }
    }
}
