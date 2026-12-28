
namespace EnterpriseMcp.Database.Models;

public sealed record ClaimFailurePattern(
    string AppVersion,
    bool MissingSecondaryDiagnosis,
    long TotalClaims,
    long FailedClaims
);
