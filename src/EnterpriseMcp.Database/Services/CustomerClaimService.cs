
using EnterpriseMcp.Database.Models;
using Npgsql;

namespace EnterpriseMcp.Database.Services;

public sealed class CustomerClaimService
{
    private readonly NpgsqlDataSource _dataSource;

    public CustomerClaimService(NpgsqlDataSource dataSource)
    {
        _dataSource = dataSource;
    }

    public async Task<IReadOnlyList<CustomerClaim>>
        GetCustomerClaimsAsync(
            int customerNumber,
            CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                customer_number,
                claim_id,
                status,
                missing_secondary_diagnosis,
                error_code,
                app_version
            FROM internal.customer_claim_details
            WHERE customer_number = @customerNumber
            ORDER BY claim_id
            LIMIT 100;
            """;

        var results = new List<CustomerClaim>();

        await using var command =
            _dataSource.CreateCommand(sql);

        command.Parameters.AddWithValue(
            "customerNumber", customerNumber);

        await using var reader =
            await command.ExecuteReaderAsync(cancellationToken);

        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(new CustomerClaim(
                reader.GetInt32(0),
                reader.GetInt32(1),
                reader.GetString(2),
                reader.GetBoolean(3),
                reader.IsDBNull(4)
                    ? null
                    : reader.GetString(4),
                reader.GetString(5)
            ));
        }

        return results;
    }
}
