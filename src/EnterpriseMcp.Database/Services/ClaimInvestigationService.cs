
using EnterpriseMcp.Database.Models;
using Npgsql;

namespace EnterpriseMcp.Database.Services;

public sealed class ClaimInvestigationService
{
    private readonly NpgsqlDataSource _dataSource;

    public ClaimInvestigationService(NpgsqlDataSource dataSource)
    {
        _dataSource = dataSource;
    }

    public async Task<IReadOnlyList<ClaimFailureSummary>>
        GetClaimFailureSummaryAsync(
            CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                app_version,
                total_claims,
                failed_claims,
                failure_rate
            FROM ai_safe.claim_failure_summary
            ORDER BY app_version;
            """;

        var results = new List<ClaimFailureSummary>();

        await using var command = _dataSource.CreateCommand(sql);

        await using var reader =
            await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(new ClaimFailureSummary(
                reader.GetString(0),
                reader.GetInt64(1),
                reader.GetInt64(2),
                reader.GetDecimal(3)
            ));
        }

        return results;
    }



public async Task<IReadOnlyList<ClaimFailurePattern>>
    GetClaimFailurePatternsAsync(
        CancellationToken cancellationToken = default)
{
    const string sql = """
        SELECT
            app_version,
            missing_secondary_diagnosis,
            total_claims,
            failed_claims
        FROM ai_safe.claim_failure_patterns
        ORDER BY app_version, missing_secondary_diagnosis;
        """;

    var results = new List<ClaimFailurePattern>();

    await using var command =
        _dataSource.CreateCommand(sql);

    await using var reader =
        await command.ExecuteReaderAsync(cancellationToken);

    while (await reader.ReadAsync(cancellationToken))
    {
        results.Add(new ClaimFailurePattern(
            reader.GetString(0),
            reader.GetBoolean(1),
            reader.GetInt64(2),
            reader.GetInt64(3)
        ));
    }

    return results;
}


public async Task<IReadOnlyList<ErrorSummary>>
    GetErrorSummaryAsync(
        CancellationToken cancellationToken = default)
{
    const string sql = """
        SELECT
            app_version,
            error_code,
            occurrences
        FROM ai_safe.error_summary
        ORDER BY occurrences DESC;
        """;

    var results = new List<ErrorSummary>();

    await using var command =
        _dataSource.CreateCommand(sql);

    await using var reader =
        await command.ExecuteReaderAsync(cancellationToken);

    while (await reader.ReadAsync(cancellationToken))
    {
        results.Add(new ErrorSummary(
            reader.GetString(0),
            reader.GetString(1),
            reader.GetInt64(2)
        ));
    }

    return results;
}


public async Task<DatabaseHealth> GetDatabaseHealthAsync(
    CancellationToken cancellationToken = default)
{
    try
    {
        await using var command =
            _dataSource.CreateCommand("SELECT 1;");

        await command.ExecuteScalarAsync(cancellationToken);

        return new DatabaseHealth(
            true,
            "Reachable",
            DateTimeOffset.UtcNow
        );
    }
    catch (NpgsqlException)
    {
        return new DatabaseHealth(
            false,
            "Database connection or query failed",
            DateTimeOffset.UtcNow
        );
    }
}


}
