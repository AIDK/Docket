using MsgKit;

namespace Docket.IntegrationTests.Support;

/// <summary>Builds synthetic .msg files with MsgKit. Fixtures are generated; no real email is ever used.</summary>
internal static class MsgFixtures
{
    public sealed record Attach(string FileName, byte[] Data, bool Inline = false, string? ContentId = null);

    public static byte[] Create(
        string subject = "Invoice 1001",
        string senderName = "Acme Supplies",
        string senderEmail = "billing@acme.test",
        DateTime? receivedUtc = null,
        string? messageId = "<fixture-1@acme.test>",
        string body = "Please pay by the end of the month.",
        IEnumerable<Attach>? attachments = null)
    {
        using var email = new Email(new Sender(senderEmail, senderName), subject, draft: false)
        {
            BodyText = body,
            ReceivedOn = receivedUtc ?? new DateTime(2026, 12, 1, 8, 30, 0, DateTimeKind.Utc),
            SentOn = receivedUtc ?? new DateTime(2026, 12, 1, 8, 30, 0, DateTimeKind.Utc),
            InternetMessageId = messageId,
        };
        email.Recipients.AddTo("me@example.test", "Me");
        email.Recipients.AddCc("accounts@example.test", "Accounts");

        foreach (var a in attachments ?? [])
        {
            if (a.Inline)
                email.Attachments.Add(new MemoryStream(a.Data), a.FileName, -1, true, a.ContentId ?? "cid-1");
            else
                email.Attachments.Add(new MemoryStream(a.Data), a.FileName);
        }

        using var output = new MemoryStream();
        email.Save(output);
        return output.ToArray();
    }
}
