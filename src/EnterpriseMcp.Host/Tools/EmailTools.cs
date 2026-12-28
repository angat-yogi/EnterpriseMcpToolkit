
using System.ComponentModel;
using EnterpriseMcp.Database.Services;
using EnterpriseMcp.Email.Interfaces;
using EnterpriseMcp.Email.Models;
using ModelContextProtocol.Server;

namespace EnterpriseMcp.Host.Tools;

[McpServerToolType]
public sealed class EmailTools
{
    private readonly IEmailService _email;
    private readonly ClaimInvestigationService _claims;

    public EmailTools(
        IEmailService email,
        ClaimInvestigationService claims)
    {
        _email = email;
        _claims = claims;
    }

    [McpServerTool]
    [Description(
        "Previews or, if explicitly requested and enabled, sends an insurance claim incident summary " +
        "to the approved recipient. Uses live aggregate " +
        "database statistics without customer identifiers. " +
        "Invoke only when the user explicitly requests " +
        "sending an email.")]
    public async Task<EmailSendResult> SendIncidentEmail(
        [Description("Approved recipient email address")]
        string recipient,
        CancellationToken cancellationToken,
        [Description("Set true only after the user explicitly approves sending; default previews the aggregate report.")] bool send = false)
    {
        var summary =
            await _claims.GetClaimFailureSummaryAsync(
                cancellationToken);

        var patterns =
            await _claims.GetClaimFailurePatternsAsync(
                cancellationToken);

        var errors =
            await _claims.GetErrorSummaryAsync(
                cancellationToken);

        var lines = new List<string>
        {
            "Hello,",
            "",
            "Insurance Claim Incident Report",
            "",
            $"Generated: {DateTimeOffset.UtcNow:u}",
            "",
            "Application Version Summary",
            "---------------------------"
        };

        foreach (var row in summary)
        {
            lines.Add(
                $"Version: {row.AppVersion}");

            lines.Add(
                $"Total claims: {row.TotalClaims}");

            lines.Add(
                $"Failed claims: {row.FailedClaims}");

            lines.Add(
                $"Failure rate: {row.FailureRate}%");

            lines.Add("");
        }

        lines.Add("Failure Patterns");
        lines.Add("----------------");

        foreach (var row in patterns)
        {
            lines.Add(
                $"Version: {row.AppVersion}, " +
                $"Missing secondary diagnosis: " +
                $"{row.MissingSecondaryDiagnosis}, " +
                $"Claims: {row.TotalClaims}, " +
                $"Failed: {row.FailedClaims}");
        }

        lines.Add("");
        lines.Add("Error Summary");
        lines.Add("-------------");

        foreach (var error in errors)
        {
            lines.Add(
                $"{error.AppVersion}: " +
                $"{error.ErrorCode} - " +
                $"{error.Occurrences} occurrences");
        }

        lines.Add("");
        lines.Add(
            "These statistics identify associations " +
            "but do not establish a code-level root cause.");

        lines.Add("");
        lines.Add("Regards,");
        lines.Add("Enterprise MCP Toolkit");

        if (!send)
            return new EmailSendResult(false, recipient, "", "Preview only; no email submitted.\n\n" + string.Join(Environment.NewLine, lines));

        return await _email.SendAsync(
            recipient,
            "Incident Report - Claim Processing Failures",
            string.Join(Environment.NewLine, lines),
            cancellationToken);
    }
}
