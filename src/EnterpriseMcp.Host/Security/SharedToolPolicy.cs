using System.Security.Claims;

namespace EnterpriseMcp.Host.Security;

public static class SharedToolPolicy
{
    // Every tool exposed in shared mode must have an explicit policy.
    private static readonly IReadOnlyDictionary<string, string[]> Groups = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["get_claims_access_demo"] = ["/claims-readers"],
        ["get_oncall_access_demo"] = ["/oncall-readers"],
        ["get_random_number"] = ["/claims-readers", "/oncall-readers", "/privacy-readers"]
    };

    public static bool IsAllowed(ClaimsPrincipal user, string tool) =>
        user.Identity?.IsAuthenticated == true && Groups.TryGetValue(tool, out var permitted) &&
        user.FindAll("groups").Any(claim => permitted.Contains(claim.Value, StringComparer.Ordinal));
}
