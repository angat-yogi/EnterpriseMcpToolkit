
using System.ComponentModel;
using EnterpriseMcp.Database.Models;
using EnterpriseMcp.Database.Services;
using EnterpriseMcp.Privacy.Services;
using ModelContextProtocol.Server;

namespace EnterpriseMcp.Host.Tools;

[McpServerToolType]
public sealed class CustomerPrivacyTools
{
    private readonly CustomerClaimService _service;
    private readonly AesEncryptionService _encryption;

    public CustomerPrivacyTools(
        CustomerClaimService service,
        AesEncryptionService encryption)
    {
        _service = service;
        _encryption = encryption;
    }

    [McpServerTool]
    [Description(
        "Experimental tool that returns customer claims " +
        "with AES-encrypted customer and claim identifiers.")]
    public async Task<IReadOnlyList<EncryptedCustomerClaim>>
        GetCustomerClaimsEncrypted(
            [Description("Synthetic customer number")]
            int customerNumber,
            CancellationToken cancellationToken)
    {
        var claims = await _service.GetCustomerClaimsAsync(
            customerNumber, cancellationToken);

        return claims.Select(claim =>
            new EncryptedCustomerClaim(
                _encryption.Encrypt(
                    claim.CustomerNumber.ToString()),
                _encryption.Encrypt(
                    claim.ClaimId.ToString()),
                claim.Status,
                claim.MissingSecondaryDiagnosis,
                claim.ErrorCode,
                claim.AppVersion
            )).ToList();
    }
}

public sealed record EncryptedCustomerClaim(
    string EncryptedCustomerNumber,
    string EncryptedClaimId,
    string Status,
    bool MissingSecondaryDiagnosis,
    string? ErrorCode,
    string AppVersion
);

[McpServerToolType]
public sealed class RawCustomerPrivacyTools(CustomerClaimService service)
{
    [McpServerTool]
    [Description(
        "Experimental tool for synthetic data only. " +
        "Returns customer claims with original identifiers.")]
    public async Task<IReadOnlyList<CustomerClaim>>
        GetCustomerClaimsRaw(
            [Description("Synthetic customer number")]
            int customerNumber,
            CancellationToken cancellationToken)
    {
        return await service.GetCustomerClaimsAsync(
            customerNumber, cancellationToken);
    }

}
