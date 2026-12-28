using EnterpriseMcp.Email.Interfaces;
using EnterpriseMcp.Email.Models;

namespace EnterpriseMcp.Email.Services;

// A process-local guard, not a distributed idempotency or approval service.
public sealed class GuardedEmailService(IEmailService provider, string allowedRecipient, bool sendEnabled) : IEmailService
{
    private int _attempted;

    public Task<EmailSendResult> SendAsync(string recipient, string subject, string body, CancellationToken cancellationToken = default)
    {
        if (!sendEnabled) throw new InvalidOperationException("Email sending is not enabled.");
        if (string.IsNullOrWhiteSpace(allowedRecipient) || !string.Equals(recipient, allowedRecipient, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Recipient is not approved.");
        if (Interlocked.CompareExchange(ref _attempted, 1, 0) != 0)
            throw new InvalidOperationException("Only one send attempt per server run is allowed.");
        return provider.SendAsync(recipient, subject, body, cancellationToken);
    }
}
