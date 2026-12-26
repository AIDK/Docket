using System.Xml.Linq;

namespace Docket.Infrastructure.Startup;

/// <summary>
/// Builds the Task Scheduler definition for "start Docket when I sign in": a logon trigger for this user only, running as
/// this user with limited rights (never elevated, because drag and drop from a non-elevated Outlook into an elevated app is
/// blocked by Windows), no time limit, and not stopped on battery.
/// </summary>
public static class StartupTaskXml
{
    public const string MinimisedArgument = "--minimised";

    private static readonly XNamespace Ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";

    /// <summary>Seconds Windows waits after sign-in before starting Docket, so the taskbar exists when the tray icon is added.</summary>
    public const int LogonDelaySeconds = 10;

    /// <summary>The program an existing task starts (its first action's command), or null if the definition cannot be read.</summary>
    public static string? ReadCommand(string xml)
    {
        try
        {
            // Output from schtasks /Query /XML can start with a declaration naming UTF-16 although it reaches us as a string: parse from the root.
            var start = xml.IndexOf("<Task", StringComparison.Ordinal);
            if (start < 0)
                return null;
            var doc = XDocument.Parse(xml[start..]);
            return doc.Descendants(Ns + "Exec").Elements(Ns + "Command").Select(c => c.Value.Trim()).FirstOrDefault();
        }
        catch (System.Xml.XmlException)
        {
            return null;
        }
    }

    public static string Build(string userName, string executablePath, bool startMinimised)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userName);
        ArgumentException.ThrowIfNullOrWhiteSpace(executablePath);

        var exec = new XElement(Ns + "Exec", new XElement(Ns + "Command", executablePath));
        if (startMinimised)
            exec.Add(new XElement(Ns + "Arguments", MinimisedArgument));
        var folder = Path.GetDirectoryName(executablePath);
        if (!string.IsNullOrEmpty(folder))
            exec.Add(new XElement(Ns + "WorkingDirectory", folder));

        var task = new XElement(Ns + "Task",
            new XAttribute("version", "1.2"),
            new XElement(Ns + "RegistrationInfo", new XElement(Ns + "Description", "Starts Docket when you sign in to Windows.")),
            new XElement(Ns + "Triggers",
                new XElement(Ns + "LogonTrigger",
                    new XElement(Ns + "Enabled", "true"),
                    new XElement(Ns + "UserId", userName),
                    new XElement(Ns + "Delay", $"PT{LogonDelaySeconds}S"))),
            new XElement(Ns + "Principals",
                new XElement(Ns + "Principal", new XAttribute("id", "Author"),
                    new XElement(Ns + "UserId", userName),
                    new XElement(Ns + "LogonType", "InteractiveToken"),
                    new XElement(Ns + "RunLevel", "LeastPrivilege"))),
            new XElement(Ns + "Settings",
                new XElement(Ns + "MultipleInstancesPolicy", "IgnoreNew"),
                new XElement(Ns + "DisallowStartIfOnBatteries", "false"),
                new XElement(Ns + "StopIfGoingOnBatteries", "false"),
                new XElement(Ns + "AllowHardTerminate", "true"),
                new XElement(Ns + "StartWhenAvailable", "false"),
                new XElement(Ns + "AllowStartOnDemand", "true"),
                new XElement(Ns + "Enabled", "true"),
                new XElement(Ns + "Hidden", "false"),
                new XElement(Ns + "ExecutionTimeLimit", "PT0S"),
                new XElement(Ns + "Priority", "7")),
            new XElement(Ns + "Actions", new XAttribute("Context", "Author"), exec));

        // XDocument.ToString() leaves the declaration out, and schtasks wants it (UTF-16, matching how the file is written).
        return $"<?xml version=\"1.0\" encoding=\"UTF-16\"?>{Environment.NewLine}{task}";
    }
}
