
using EnterpriseMcp.Email.Models;

namespace EnterpriseMcp.Email.Interfaces;

public interface IEmailService
{
    Task<EmailSendResult> SendAsync(
        string recipient,
        string subject,
        string body,
        CancellationToken cancellationToken = default);
}
