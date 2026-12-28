using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Util.Store;

namespace EnterpriseMcp.OnCall;

public sealed class GoogleDocsAuthentication
{
    public const string Scope = "https://www.googleapis.com/auth/documents.readonly";
    public const string EditScope = "https://www.googleapis.com/auth/documents";
    private readonly string _userKey;
    private readonly string _scope;
    private readonly string _credentialsPath;
    private readonly FileDataStore _tokenStore;

    public GoogleDocsAuthentication(string credentialsPath, string tokenDirectory, bool allowEdits = false)
    {
        EnsureOutsideRepository(credentialsPath);
        EnsureOutsideRepository(tokenDirectory);
        _credentialsPath = credentialsPath;
        _scope = allowEdits ? EditScope : Scope;
        _userKey = allowEdits ? "oncall-docs-editor" : "oncall-docs-user";
        _tokenStore = new FileDataStore(tokenDirectory, true);
    }

    private static void EnsureOutsideRepository(string path)
    {
        for (var directory = new DirectoryInfo(Directory.GetCurrentDirectory()); directory is not null; directory = directory.Parent)
        {
            if (!Directory.Exists(Path.Combine(directory.FullName, ".git")) && !File.Exists(Path.Combine(directory.FullName, ".git"))) continue;
            var relative = Path.GetRelativePath(directory.FullName, Path.GetFullPath(path));
            if (relative == "." || (!Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar)))
                throw new InvalidOperationException("Google Docs credentials and tokens must be stored outside the repository.");
            break;
        }
    }

    public async Task AuthorizeAsync(CancellationToken cancellationToken = default)
    {
        var secrets = GoogleClientSecrets.FromFile(_credentialsPath).Secrets;
        await GoogleWebAuthorizationBroker.AuthorizeAsync(secrets, [_scope], _userKey, cancellationToken, _tokenStore);
    }

    public async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        using var flow = new GoogleAuthorizationCodeFlow(new GoogleAuthorizationCodeFlow.Initializer
        {
            ClientSecrets = GoogleClientSecrets.FromFile(_credentialsPath).Secrets,
            Scopes = [_scope],
            DataStore = _tokenStore
        });
        var token = await flow.LoadTokenAsync(_userKey, cancellationToken);
        if (token is null) throw new InvalidOperationException("Google Docs authorization is missing for the requested operation.");
        var credential = new UserCredential(flow, _userKey, token);
        return await credential.GetAccessTokenForRequestAsync(cancellationToken: cancellationToken);
    }
}
