namespace Docket.Core.Import;

/// <summary>Which attachments can run code when opened, so the person is warned first. Judged by the last extension only ("invoice.pdf.exe" is an .exe).</summary>
public static class ExecutableFiles
{
    private static readonly HashSet<string> Risky = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".com", ".scr", ".pif", ".bat", ".cmd", ".msi", ".msp", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".ps1", ".psm1",
        ".lnk", ".hta", ".cpl", ".jar", ".reg", ".dll", ".appx", ".msix", ".iso", ".img", ".chm",
        ".url", ".scf", ".xll", ".msc", ".sct", ".inf", ".application", ".gadget", ".vb", ".wsc", ".ws", ".ps1xml", ".library-ms",
        ".settingcontent-ms", ".diagcab", ".appref-ms", ".htm", ".html", ".xhtml", ".mht", ".mhtml", ".svg", ".py", ".pyw", ".one", ".slk", ".ade", ".adp", ".mde", ".mdb",
        ".jnlp", ".msh", ".msh1", ".msh2", ".mshxml", ".ps2", ".bas", ".mst", ".msu", ".rdp", ".vhd", ".vhdx", ".ocx", ".sys", ".drv", ".hlp", ".sh", ".cab", ".website",
        ".docm", ".dotm", ".xlsm", ".xlam", ".xltm", ".pptm", ".ppam", ".potm", ".sldm", ".ppsm",
    };

    public static bool IsRisky(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return false;

        // Trailing dots and spaces are ignored by Windows ("a.exe." runs as a.exe).
        var trimmed = fileName.TrimEnd(' ', '.');
        var extension = Path.GetExtension(trimmed);
        return extension.Length > 0 && Risky.Contains(extension);
    }
}
