
namespace EnterpriseMcp.Database.Models;

public sealed record DatabaseHealth(
    bool IsReachable,
    string Status,
    DateTimeOffset CheckedAt
);
