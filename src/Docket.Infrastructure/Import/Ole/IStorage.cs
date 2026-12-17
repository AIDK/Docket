using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace Docket.Infrastructure.Import.Ole;

/// <summary>COM structured storage (compound file). Outlook hands over a dragged message as one of these.</summary>
[ComImport]
[Guid("0000000b-0000-0000-C000-000000000046")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IStorage
{
    void CreateStream([MarshalAs(UnmanagedType.LPWStr)] string pwcsName, uint grfMode, uint reserved1, uint reserved2, out IStream ppstm);
    void OpenStream([MarshalAs(UnmanagedType.LPWStr)] string pwcsName, IntPtr reserved1, uint grfMode, uint reserved2, out IStream ppstm);
    void CreateStorage([MarshalAs(UnmanagedType.LPWStr)] string pwcsName, uint grfMode, uint reserved1, uint reserved2, out IStorage ppstg);
    void OpenStorage([MarshalAs(UnmanagedType.LPWStr)] string? pwcsName, IStorage? pstgPriority, uint grfMode, IntPtr snbExclude, uint reserved, out IStorage ppstg);
    void CopyTo(uint ciidExclude, [In] Guid[]? rgiidExclude, IntPtr snbExclude, [MarshalAs(UnmanagedType.Interface)] IStorage pstgDest);
    void MoveElementTo([MarshalAs(UnmanagedType.LPWStr)] string pwcsName, [MarshalAs(UnmanagedType.Interface)] IStorage pstgDest, [MarshalAs(UnmanagedType.LPWStr)] string pwcsNewName, uint grfFlags);
    void Commit(uint grfCommitFlags);
    void Revert();
    void EnumElements(uint reserved1, IntPtr reserved2, uint reserved3, [MarshalAs(UnmanagedType.Interface)] out object ppenum);
    void DestroyElement([MarshalAs(UnmanagedType.LPWStr)] string pwcsName);
    void RenameElement([MarshalAs(UnmanagedType.LPWStr)] string pwcsOldName, [MarshalAs(UnmanagedType.LPWStr)] string pwcsNewName);
    void SetElementTimes([MarshalAs(UnmanagedType.LPWStr)] string? pwcsName, [In] FILETIME? pctime, [In] FILETIME? patime, [In] FILETIME? pmtime);
    void SetClass([In] ref Guid clsid);
    void SetStateBits(uint grfStateBits, uint grfMask);
    void Stat(out STATSTG pstatstg, uint grfStatFlag);
}
