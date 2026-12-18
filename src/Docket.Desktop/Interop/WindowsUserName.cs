using System.Runtime.InteropServices;
using System.Text;

namespace Docket.Desktop.Interop;

/// <summary>The signed-in person's display name from Windows (for the initials badge), or the account name if there is none.</summary>
public static class WindowsUserName
{
    private const int NameDisplay = 3;

    public static string? Get()
    {
        try
        {
            var size = 0u;
            GetUserNameEx(NameDisplay, null, ref size);
            if (size > 0)
            {
                var buffer = new StringBuilder((int)size);
                if (GetUserNameEx(NameDisplay, buffer, ref size) && buffer.Length > 0)
                    return buffer.ToString();
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or MarshalDirectiveException)
        {
            // Fall through to the account name.
        }

        return string.IsNullOrWhiteSpace(Environment.UserName) ? null : Environment.UserName;
    }

    [DllImport("secur32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetUserNameEx(int nameFormat, StringBuilder? nameBuffer, ref uint size);
}
