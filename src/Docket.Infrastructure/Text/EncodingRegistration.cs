using System.Text;

namespace Docket.Infrastructure.Text;

/// <summary>
/// .NET does not register legacy Windows code pages (such as 1252) by default. MSG parsing needs them
/// (found in M1: parsing failed with NotSupportedException until this was registered).
/// Must run once at startup, before any MSG is parsed.
/// </summary>
public static class EncodingRegistration
{
    public static void Register() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
}
