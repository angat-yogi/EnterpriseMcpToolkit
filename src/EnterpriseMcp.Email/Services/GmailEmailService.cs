
using EnterpriseMcp.Email.Interfaces;
using EnterpriseMcp.Email.Models;
using Google.Apis.Gmail.v1;
using Google.Apis.Services;
using MimeKit;

namespace EnterpriseMcp.Email.Services;

public sealed class GmailEmailService : IEmailService
{
    private readonly GmailAuthenticationService _auth;
    private readonly string _sender;
    private readonly string _allowedRecipient;
    private readonly bool _sendEnabled;

    private int _sendAttempted;

    public GmailEmailService(
        GmailAuthenticationService auth,
        string sender,
        string allowedRecipient,
        bool sendEnabled)
    {
        _auth = auth;
        _sender = sender;
        _allowedRecipient = allowedRecipient;
        _sendEnabled = sendEnabled;
    }

    public async Task<EmailSendResult> SendAsync(
        string recipient,
        string subject,
        string body,
        CancellationToken cancellationToken = default)
    {
        if (!_sendEnabled)
        {
            throw new InvalidOperationException(
                "Email sending is not enabled.");
        }

        if (!string.Equals(
            recipient,
            _allowedRecipient,
            StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Recipient is not approved.");
        }

        if (Interlocked.CompareExchange(
            ref _sendAttempted, 1, 0) != 0)
        {
            throw new InvalidOperationException(
                "Only one send attempt per server run is allowed.");
        }

        using var flow = _auth.CreateFlow();

        var credential = await _auth.GetCredentialAsync(
            flow, cancellationToken);

        using var gmail = new GmailService(
            new BaseClientService.Initializer
            {
                HttpClientInitializer = credential,
                ApplicationName = "Enterprise MCP Toolkit"
            });

        var email = new MimeMessage();

        email.From.Add(new MailboxAddress(
            "Enterprise MCP Toolkit", _sender));

        email.To.Add(MailboxAddress.Parse(recipient));

        email.Subject = subject;

        email.Body = new TextPart("plain")
        {
            Text = body
        };

        using var stream = new MemoryStream();

        email.WriteTo(stream);

        var encoded = Convert
            .ToBase64String(stream.ToArray())
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

        var message = new Google.Apis.Gmail.v1.Data.Message
        {
            Raw = encoded
        };

        var result = await gmail.Users.Messages
            .Send(message, "me")
            .ExecuteAsync(cancellationToken);

        return new EmailSendResult(
            true,
            recipient,
            result.Id,
            "Submitted to Gmail"
        );
    }
}
