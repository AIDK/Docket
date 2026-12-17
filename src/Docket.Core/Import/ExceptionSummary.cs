namespace Docket.Core.Import;

/// <summary>A log-safe description of an exception: type names and the failing method, never the message (which can carry paths or content).</summary>
public static class ExceptionSummary
{
    public static string Describe(Exception ex)
    {
        var site = ex.TargetSite is { } method ? $" in {method.DeclaringType?.Name}.{MethodName(method)}" : string.Empty;
        var inner = ex.InnerException is null ? string.Empty : $", caused by {ex.InnerException.GetType().Name}";
        var code = ex.HResult != 0 ? $" (HRESULT 0x{ex.HResult:X8})" : string.Empty;
        return $"{ex.GetType().Name}{site}{inner}{code}";
    }

    /// <summary>Async methods show up as "&lt;Name&gt;d__5.MoveNext"; report the name the developer wrote.</summary>
    private static string MethodName(System.Reflection.MethodBase method)
    {
        var typeName = method.DeclaringType?.Name ?? string.Empty;
        var open = typeName.IndexOf('<');
        var close = typeName.IndexOf('>');
        return open == 0 && close > 1 ? typeName[1..close] : method.Name;
    }
}
