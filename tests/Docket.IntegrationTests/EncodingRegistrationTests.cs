using System.Text;
using Docket.Infrastructure.Text;

namespace Docket.IntegrationTests;

public class EncodingRegistrationTests
{
    [Fact]
    public void Register_ThenGetEncoding1252_Works()
    {
        EncodingRegistration.Register();

        var encoding = Encoding.GetEncoding(1252);

        Assert.Equal(1252, encoding.CodePage);
        Assert.Equal("é", encoding.GetString([0xE9]));
    }

    [Fact]
    public void Register_CalledTwice_DoesNotThrow()
    {
        EncodingRegistration.Register();
        EncodingRegistration.Register();
    }
}
