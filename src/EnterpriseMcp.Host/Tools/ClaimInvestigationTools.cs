
using System.ComponentModel;
using EnterpriseMcp.Database.Models;
using EnterpriseMcp.Database.Services;
using ModelContextProtocol.Server;

namespace EnterpriseMcp.Host.Tools;

[McpServerToolType]
public sealed class ClaimInvestigationTools
{
    private readonly ClaimInvestigationService _service;

    public ClaimInvestigationTools(
        ClaimInvestigationService service)
    {
        _service = service;
    }

    [McpServerTool]
    [Description(
        "Retrieves aggregated insurance claim failure statistics " +
        "grouped by application version. Use this tool to investigate " +
        "deployment regressions and claim processing incidents. " +
        "Does not return customer information.")]
    public async Task<IReadOnlyList<ClaimFailureSummary>>
        GetClaimFailureSummary(
            CancellationToken cancellationToken)
    {
        return await _service.GetClaimFailureSummaryAsync(
            cancellationToken);
    }


[McpServerTool]
[Description(
    "Analyzes insurance claim failure patterns by application " +
    "version and whether the secondary diagnosis is missing. " +
    "Use this tool to investigate validation regressions and " +
    "identify conditions associated with failed claims.")]
public async Task<IReadOnlyList<ClaimFailurePattern>>
    GetClaimFailurePatterns(
        CancellationToken cancellationToken)
{
    return await _service.GetClaimFailurePatternsAsync(
        cancellationToken);
}

[McpServerTool]
[Description(
    "Retrieves aggregated application error codes and their " +
    "occurrence counts by application version. Use this tool " +
    "to identify common claim processing errors.")]
public async Task<IReadOnlyList<ErrorSummary>>
    GetErrorSummary(
        CancellationToken cancellationToken)
{
    return await _service.GetErrorSummaryAsync(
        cancellationToken);
}

[McpServerTool]
[Description(
    "Checks whether the insurance PostgreSQL database is " +
    "reachable and can execute a basic query. Does not " +
    "perform a comprehensive database health assessment.")]
public async Task<DatabaseHealth>
    GetDatabaseHealth(
        CancellationToken cancellationToken)
{
    return await _service.GetDatabaseHealthAsync(
        cancellationToken);
}

}
