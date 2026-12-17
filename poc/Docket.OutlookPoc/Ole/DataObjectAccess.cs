using System.Reflection;
using System.Windows;
using IComDataObject = System.Runtime.InteropServices.ComTypes.IDataObject;

namespace Docket.OutlookPoc.Ole;

/// <summary>
/// WPF wraps the dropped OLE data object in <see cref="System.Windows.DataObject"/>. We need the raw COM interface
/// because the WPF API cannot pick a FileContents index or receive IStorage. Two ways to get it are tried; which one
/// worked is recorded in findings.md because it decides how the real import service must be written.
/// </summary>
internal static class DataObjectAccess
{
    public sealed record Candidate(string Description, IComDataObject Instance);

    public static IEnumerable<Candidate> GetCandidates(System.Windows.IDataObject wpfData)
    {
        if (wpfData is IComDataObject direct)
        {
            yield return new Candidate("A: WPF DataObject cast to COM IDataObject", direct);
        }

        var inner = TryUnwrapInner(wpfData);
        if (inner is not null)
        {
            yield return new Candidate("B: inner OLE object via reflection (WPF internals)", inner);
        }
    }

    private static IComDataObject? TryUnwrapInner(object wpfData)
    {
        try
        {
            // WPF internals (not a public contract): DataObject._innerData -> OleConverter._oleDataObject.
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var innerData = wpfData.GetType().GetField("_innerData", flags)?.GetValue(wpfData);
            if (innerData is null)
            {
                return null;
            }

            if (innerData is IComDataObject alreadyCom && !ReferenceEquals(innerData, wpfData))
            {
                // Some WPF versions expose the OLE converter itself as the COM object.
                var ole = innerData.GetType().GetField("_innerData", flags)?.GetValue(innerData);
                return ole as IComDataObject ?? alreadyCom;
            }

            var oleData = innerData.GetType().GetField("_innerData", flags)?.GetValue(innerData);
            return oleData as IComDataObject;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
