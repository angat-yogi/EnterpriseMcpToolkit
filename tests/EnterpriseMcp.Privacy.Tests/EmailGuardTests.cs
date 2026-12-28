using EnterpriseMcp.Email.Interfaces;
using EnterpriseMcp.Email.Models;
using EnterpriseMcp.Email.Services;

namespace EnterpriseMcp.Privacy.Tests;

public class EmailGuardTests
{
    private sealed class FakeProvider : IEmailService
    {
        public int Calls { get; private set; }
        public Task<EmailSendResult> SendAsync(string recipient, string subject, string body, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(new EmailSendResult(true, recipient, "fake-id", "fake submission"));
        }
    }

    [Fact]
    public async Task DisabledAndUnauthorizedNeverReachProvider()
    {
        var fake = new FakeProvider();
        var disabled = new GuardedEmailService(fake, "approved@example.com", false);
        await Assert.ThrowsAsync<InvalidOperationException>(() => disabled.SendAsync("approved@example.com", "subject", "body"));
        var enabled = new GuardedEmailService(fake, "approved@example.com", true);
        await Assert.ThrowsAsync<InvalidOperationException>(() => enabled.SendAsync("other@example.com", "subject", "body"));
        Assert.Equal(0, fake.Calls);
    }

    [Fact]
    public async Task ApprovedSendIsAttemptedOnlyOnce()
    {
        var fake = new FakeProvider();
        var service = new GuardedEmailService(fake, "approved@example.com", true);
        var result = await service.SendAsync("APPROVED@example.com", "subject", "body");
        Assert.True(result.Success);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SendAsync("approved@example.com", "subject", "body"));
        Assert.Equal(1, fake.Calls);
    }
}
