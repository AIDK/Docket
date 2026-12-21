using System.Runtime.InteropServices;
using Docket.Core.Notifications;

namespace Docket.Desktop.Notifications;

/// <summary>
/// Reads the Windows "quiet hours" state (Do Not Disturb / Focus) from the undocumented WNF state WNF_SHEL_QUIETHOURS_ACTIVE_PROFILE_CHANGED.
/// Undocumented means Windows may change it, so every failure is reported as <see cref="DoNotDisturbState.Unknown"/>.
/// </summary>
public sealed class WnfDoNotDisturbProbe : IDoNotDisturbProbe
{
    [StructLayout(LayoutKind.Sequential)]
    private struct WnfStateName
    {
        public uint Data1;
        public uint Data2;
    }

    [DllImport("ntdll.dll")]
    private static extern int NtQueryWnfStateData(ref WnfStateName stateName, IntPtr typeId, IntPtr explicitScope, out uint changeStamp, out uint buffer, ref int bufferSize);

    // 0x0D83063EA3BF1C75
    private static WnfStateName QuietHoursProfile => new() { Data1 = 0xA3BF1C75, Data2 = 0x0D83063E };

    public DoNotDisturbState Read()
    {
        try
        {
            var name = QuietHoursProfile;
            var size = sizeof(uint);
            var status = NtQueryWnfStateData(ref name, IntPtr.Zero, IntPtr.Zero, out _, out var value, ref size);
            return status == 0 && size == sizeof(uint) ? DoNotDisturbParser.Parse(value) : DoNotDisturbState.Unknown;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or SEHException)
        {
            return DoNotDisturbState.Unknown;
        }
    }
}
