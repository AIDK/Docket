using Docket.Core.Import;
using Docket.Infrastructure.Import;
using Docket.IntegrationTests.Support;
using static Docket.IntegrationTests.Support.MsgFixtures;

namespace Docket.IntegrationTests.Import;

public sealed class MsgParserTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "docket-tests", Guid.NewGuid().ToString("N"));

    public MsgParserTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private ParsedEmail Parse(byte[] msg)
    {
        var path = Path.Combine(_folder, "original.msg");
        File.WriteAllBytes(path, msg);
        return new MsgParser().Parse(path, Path.Combine(_folder, "attachments"), CancellationToken.None);
    }

    [Fact]
    public void Parse_PlainEmail_ReadsMetadata()
    {
        var email = Parse(Create(
            subject: "Invoice 1001", senderName: "Acme Supplies", senderEmail: "Billing@Acme.test",
            receivedUtc: new DateTime(2026, 12, 1, 8, 30, 0, DateTimeKind.Utc), body: "Pay soon."));

        Assert.Equal("Invoice 1001", email.Subject);
        Assert.Equal("Acme Supplies", email.SenderName);
        Assert.Equal("billing@acme.test", email.SenderEmail);
        Assert.Equal(new DateTime(2026, 12, 1, 8, 30, 0, DateTimeKind.Utc), email.ReceivedUtc);
        Assert.Contains("Pay soon.", email.Body);
        Assert.Equal(["me@example.test", "accounts@example.test"], email.Recipients);
        Assert.Empty(email.Attachments);
    }

    [Fact]
    public void Parse_EmailWithMessageId_ReturnsNormalisedMessageId()
        => Assert.Equal("fixture-1@acme.test", Parse(Create(messageId: "<Fixture-1@Acme.test>")).MessageId);

    [Fact]
    public void Parse_EmailWithoutMessageId_ReturnsNull()
        => Assert.Null(Parse(Create(messageId: null)).MessageId);

    [Fact]
    public void Parse_EmptySubject_UsesPlaceholder()
        => Assert.Equal("(no subject)", Parse(Create(subject: "")).Subject);

    [Fact]
    public void Parse_Attachments_AreExtractedWithSafeUniqueNames()
    {
        var email = Parse(Create(attachments:
        [
            new Attach("invoice:1.pdf", [1, 2, 3]),
            new Attach("invoice?1.pdf", [4, 5]),
            new Attach("..\\..\\evil.exe", [6]),
            new Attach("CON.txt", [7]),
        ]));

        Assert.Equal(4, email.Attachments.Count);
        // MsgReader may already strip ':' and '?' on Windows, so only the shape of the first two names is fixed.
        var names = email.Attachments.Select(a => a.StoredFileName).ToList();
        Assert.StartsWith("invoice", names[0]);
        Assert.EndsWith(".pdf", names[0]);
        Assert.EndsWith(" (2).pdf", names[1]);
        Assert.Equal(["evil.exe", "_CON.txt"], names.Skip(2));
        var directory = Path.Combine(_folder, "attachments");
        Assert.Equal([1, 2, 3], File.ReadAllBytes(Path.Combine(directory, names[0])));
        Assert.Equal([4, 5], File.ReadAllBytes(Path.Combine(directory, names[1])));
        Assert.Equal(4, Directory.GetFiles(directory).Length);
        Assert.False(File.Exists(Path.Combine(_folder, "evil.exe")));
        Assert.Equal(3, email.Attachments[0].Size);
    }

    [Fact]
    public void Parse_InlineImage_IsFlaggedInlineAndKept()
    {
        var email = Parse(Create(attachments: [new Attach("logo.png", [9, 9], Inline: true, ContentId: "logo@cid")]));

        var attachment = Assert.Single(email.Attachments);
        Assert.True(attachment.IsInline);
        Assert.Equal("logo@cid", attachment.ContentId);
        Assert.True(File.Exists(Path.Combine(_folder, "attachments", "logo.png")));
    }

    [Fact]
    public void Parse_ExchangeDistinguishedNameSender_HasNoSenderEmailButKeepsName()
    {
        var email = Parse(Create(senderName: "Internal Person", senderEmail: "/O=EXCHANGELABS/OU=X/CN=RECIPIENTS/CN=abc"));

        Assert.Equal("Internal Person", email.SenderName);
        Assert.Null(email.SenderEmail);
    }

    [Fact]
    public void Parse_NotAMsgFile_ThrowsUnreadableMessage()
    {
        var ex = Assert.Throws<EmailImportException>(() => Parse([1, 2, 3, 4, 5, 6, 7, 8, 9, 10]));

        Assert.Equal(ImportErrorKind.UnreadableMessage, ex.Kind);
    }

    [Fact]
    public void Parse_TruncatedMsg_ThrowsUnreadableMessage()
    {
        var full = Create(attachments: [new Attach("a.bin", new byte[5000])]);

        var ex = Assert.Throws<EmailImportException>(() => Parse(full[..(full.Length / 3)]));

        Assert.Equal(ImportErrorKind.UnreadableMessage, ex.Kind);
    }

    [Fact]
    public void Parse_LargeAttachment_IsExtractedIntact()
    {
        var data = new byte[8 * 1024 * 1024];
        new Random(42).NextBytes(data);

        var email = Parse(Create(attachments: [new Attach("big.bin", data)]));

        Assert.Equal(data.Length, email.Attachments[0].Size);
        Assert.Equal(data, File.ReadAllBytes(Path.Combine(_folder, "attachments", "big.bin")));
    }
}
