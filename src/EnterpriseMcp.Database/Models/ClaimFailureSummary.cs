
namespace EnterpriseMcp.Database.Models;

public sealed record ClaimFailureSummary(
    string AppVersion,
    long TotalClaims,
    long FailedClaims,
    decimal FailureRate
);
