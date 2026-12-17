using System.Runtime.InteropServices.ComTypes;
using Docket.OutlookPoc.Models;

namespace Docket.OutlookPoc.Ole;

internal static class FormatInspector
{
    public static List<FormatInfo> List(IDataObject data)
    {
        var result = new List<FormatInfo>();
        IEnumFORMATETC enumerator;
        try
        {
            enumerator = data.EnumFormatEtc(DATADIR.DATADIR_GET);
        }
        catch (Exception ex)
        {
            result.Add(new FormatInfo(-1, $"(EnumFormatEtc failed: {ex.GetType().Name} 0x{ex.HResult:X8})", "", ""));
            return result;
        }

        var buffer = new FORMATETC[1];
        var fetched = new int[1];
        while (enumerator.Next(1, buffer, fetched) == 0 && fetched[0] == 1)
        {
            var f = buffer[0];
            var id = (ushort)f.cfFormat;
            result.Add(new FormatInfo(id, NativeMethods.FormatName(id), f.tymed.ToString(), f.dwAspect.ToString()));
        }

        return result;
    }
}
