
namespace EnterpriseMcp.Database.Models;

public sealed record ErrorSummary(
    string AppVersion,
    string ErrorCode,
    long Occurrences
);
