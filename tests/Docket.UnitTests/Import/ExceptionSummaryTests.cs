using Docket.Core.Import;

namespace Docket.UnitTests.Import;

public class ExceptionSummaryTests
{
    [Fact]
    public void Describe_ThrownException_NamesTypeAndMethodButNotMessage()
    {
        var ex = Record.Exception((Action)(() => throw new InvalidOperationException("secret path C:\\mail")))!;

        var text = ExceptionSummary.Describe(ex);

        Assert.Contains("InvalidOperationException", text);
        Assert.DoesNotContain("secret", text);
    }

    [Fact]
    public void Describe_NeverThrownException_HasNoSiteOrHResult()
        => Assert.Equal("ArgumentException", ExceptionSummary.Describe(new ArgumentException("x") { HResult = 0 }));

    [Fact]
    public void Describe_InnerException_IsNamed()
    {
        var ex = new InvalidOperationException("a", new FormatException("b"));

        Assert.Contains("caused by FormatException", ExceptionSummary.Describe(ex));
    }

    [Fact]
    public async Task Describe_ExceptionFromAsyncMethod_ShowsMethodNameNotStateMachine()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(ThrowingAsync);

        Assert.Contains("ThrowingAsync", ExceptionSummary.Describe(ex));
        Assert.DoesNotContain("MoveNext", ExceptionSummary.Describe(ex));
    }

    private static async Task ThrowingAsync()
    {
        await Task.Yield();
        throw new InvalidOperationException("x");
    }
}
