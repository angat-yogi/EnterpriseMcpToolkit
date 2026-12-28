
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Gmail.v1;
using Google.Apis.Util.Store;

namespace EnterpriseMcp.Email.Services;

public sealed class GmailAuthenticationService
{
    private readonly string _credentialsPath;
    private readonly FileDataStore _tokenStore;

    private const string UserKey = "gmail-user";

    public GmailAuthenticationService(
        string credentialsPath,
        string tokenDirectory)
    {
        EnsureOutsideRepository(credentialsPath);
        EnsureOutsideRepository(tokenDirectory);
        _credentialsPath = credentialsPath;

        _tokenStore = new FileDataStore(
            tokenDirectory, true);
    }

    private static void EnsureOutsideRepository(string path)
    {
        for (var directory = new DirectoryInfo(Directory.GetCurrentDirectory()); directory is not null; directory = directory.Parent)
        {
            if (!Directory.Exists(Path.Combine(directory.FullName, ".git")) && !File.Exists(Path.Combine(directory.FullName, ".git"))) continue;
            var relative = Path.GetRelativePath(directory.FullName, Path.GetFullPath(path));
            if (relative == "." || (!Path.IsPathRooted(relative) && relative != ".." && !relative.StartsWith(".." + Path.DirectorySeparatorChar)))
                throw new InvalidOperationException("Gmail credentials and tokens must be stored outside the repository.");
            break;
        }
    }

    public async Task AuthorizeAsync(
        CancellationToken cancellationToken = default)
    {
        var secrets = GoogleClientSecrets
            .FromFile(_credentialsPath).Secrets;

        await GoogleWebAuthorizationBroker.AuthorizeAsync(
            secrets,
            new[] { GmailService.Scope.GmailSend },
            UserKey,
            cancellationToken,
            _tokenStore);
    }

    public GoogleAuthorizationCodeFlow CreateFlow()
    {
        return new GoogleAuthorizationCodeFlow(
            new GoogleAuthorizationCodeFlow.Initializer
            {
                ClientSecrets = GoogleClientSecrets
                    .FromFile(_credentialsPath).Secrets,

                Scopes = new[] 
                {
                    GmailService.Scope.GmailSend
                },

                DataStore = _tokenStore
            });
    }

    public async Task<UserCredential> GetCredentialAsync(
        GoogleAuthorizationCodeFlow flow,
        CancellationToken cancellationToken = default)
    {
        var token = await flow.LoadTokenAsync(
            UserKey, cancellationToken);

        if (token is null)
        {
            throw new InvalidOperationException(
                "Gmail has not been authorized.");
        }

        return new UserCredential(
            flow, UserKey, token);
    }
}
