
namespace EnterpriseMcp.Database.Models;

public sealed record CustomerClaim(
    int CustomerNumber,
    int ClaimId,
    string Status,
    bool MissingSecondaryDiagnosis,
    string? ErrorCode,
    string AppVersion
);
