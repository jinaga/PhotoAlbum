using Jinaga;
using Jinaga.Http;
using PhotoAlbum.Model;

namespace PhotoAlbum.Replicator;

/// <summary>
/// Logs demo users in to the local replicator.
/// </summary>
public class DemoReplicator(Uri endpoint)
{
    /// <summary>The port that replicator/docker-compose.yml publishes.</summary>
    public static readonly Uri DefaultEndpoint = new("http://localhost:8097/jinaga");

    public static readonly IReadOnlyList<string> UserNames = ["Alice", "Ben", "Carol"];

    /// <summary>
    /// Logs a user in, and learns who the other demo users are.
    /// </summary>
    /// <remarks>
    /// The replicator gives each user a public key at first login, and an album's creator needs
    /// a member's key to add them. The demo can log in as anybody, so it asks as each user. A
    /// real application would have users introduce themselves, by an invitation for example.
    /// </remarks>
    public async Task<UserSession> Login(string userName, CancellationToken cancellationToken = default)
    {
        var client = CreateClient(userName);
        try
        {
            var directory = new Dictionary<string, User>();
            foreach (var name in UserNames)
            {
                if (name == userName)
                {
                    (directory[name], _) = await client.Login(cancellationToken);
                }
                else
                {
                    await using var other = CreateClient(name);
                    (directory[name], _) = await other.Login(cancellationToken);
                }
            }
            return new UserSession(userName, client, directory);
        }
        catch
        {
            await client.DisposeAsync();
            throw;
        }
    }

    private JinagaClient CreateClient(string userName) => JinagaClient.Create(options =>
    {
        options.HttpEndpoint = endpoint;
        options.HttpAuthenticationProvider = new DemoAuthentication(userName);
        options.Content = JinagaConfig.Content;
        // Report a replicator that is not running, rather than waiting for it.
        options.RetryConfiguration = new RetryConfiguration { Enabled = false };
    });
}
