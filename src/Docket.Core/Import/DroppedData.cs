namespace Docket.Core.Import;

/// <summary>
/// The platform's drag-and-drop payload, passed through untouched so Core needs no Windows types. The Infrastructure
/// import service knows what it must be (the OLE data object of the drop).
/// </summary>
public sealed record DroppedData(object NativeDataObject);
