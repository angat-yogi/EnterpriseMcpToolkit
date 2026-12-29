using System.ComponentModel;
using ModelContextProtocol.Server;

namespace EnterpriseMcp.Host.Tools;

// These tools return no downstream data. They exercise the local group policy only.
[McpServerToolType]
public sealed class GroupAccessDemoTools
{
    [McpServerTool]
    [Description("Tests access to the claims readers group without accessing a database.")]
    public string GetClaimsAccessDemo() => "Claims group access permitted; no database was accessed.";

    [McpServerTool]
    [Description("Tests access to the on-call readers group without accessing a document.")]
    public string GetOncallAccessDemo() => "On-call group access permitted; no document was accessed.";
}
