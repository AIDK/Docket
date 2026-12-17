using System.Text;
using Docket.Infrastructure.Import.Ole;

namespace Docket.IntegrationTests.Import;

public class DescriptorReaderTests
{
    private static byte[] Build(params (string Name, uint Flags, long Size)[] items)
    {
        var bytes = new List<byte>(BitConverter.GetBytes((uint)items.Length));
        foreach (var (name, flags, size) in items)
        {
            var entry = new byte[592];
            BitConverter.GetBytes(flags).CopyTo(entry, 0);
            BitConverter.GetBytes((uint)(size >> 32)).CopyTo(entry, 64);
            BitConverter.GetBytes((uint)(size & 0xFFFFFFFF)).CopyTo(entry, 68);
            Encoding.Unicode.GetBytes(name).CopyTo(entry, 72);
            bytes.AddRange(entry);
        }

        return [.. bytes];
    }

    [Fact]
    public void Parse_EmailsWithoutSize_ReturnsNamesAndNullSize()
    {
        var result = DescriptorReader.Parse(Build(("Invoice one.msg", 0, 0), ("Invoice two.msg", 0, 0)), unicode: true);

        Assert.Equal(2, result.Count);
        Assert.Equal("Invoice one.msg", result[0].FileName);
        Assert.Equal(1, result[1].Index);
        Assert.All(result, d => Assert.Null(d.Size));
    }

    [Fact]
    public void Parse_AttachmentWithSizeFlag_ReturnsSize()
    {
        var result = DescriptorReader.Parse(Build(("scan.pdf", 0x8000006C, 5_000_000_000)), unicode: true);

        Assert.Equal(5_000_000_000, Assert.Single(result).Size);
    }

    [Fact]
    public void Parse_TruncatedData_ReturnsOnlyCompleteEntries()
    {
        var full = Build(("a.msg", 0, 0), ("b.msg", 0, 0));

        var result = DescriptorReader.Parse(full[..(4 + 592 + 100)], unicode: true);

        Assert.Single(result);
    }

    [Fact]
    public void Parse_EmptyOrTinyBuffer_ReturnsNothing()
        => Assert.Empty(DescriptorReader.Parse([1, 0], unicode: true));
}
