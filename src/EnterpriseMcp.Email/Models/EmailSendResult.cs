
namespace EnterpriseMcp.Email.Models;

public sealed record EmailSendResult(
    bool Success,
    string Recipient,
    string MessageId,
    string Status
);
