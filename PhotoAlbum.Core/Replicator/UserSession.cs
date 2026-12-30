using System.Collections.Concurrent;
using Jinaga;

namespace PhotoAlbum.Replicator;

/// <summary>
/// One logged in user, and the demo users they can add to an album.
/// </summary>
public sealed class UserSession(
    string userName, JinagaClient client, IReadOnlyDictionary<string, User> directory) : IAsyncDisposable
{
    public string UserName { get; } = userName;
    public JinagaClient Client { get; } = client;
    public IReadOnlyDictionary<string, User> Directory { get; } = directory;
    public User User => Directory[UserName];

    /// <summary>
    /// The images this user has been allowed to see, by content hash. An image named by its hash
    /// never changes, so it is read once. Kept for one user, so nobody sees another's images here.
    /// </summary>
    public ConcurrentDictionary<string, byte[]> Images { get; } = [];

    /// <summary>
    /// The images the replicator does not have yet, by the hash of the fact that names each.
    /// Nothing else can supply them again.
    /// </summary>
    public ConcurrentDictionary<string, byte[]> Unsent { get; } = [];

    public string NameOf(User user) =>
        Directory.FirstOrDefault(entry => entry.Value.publicKey == user.publicKey).Key ?? "Unknown user";

    public ValueTask DisposeAsync() => Client.DisposeAsync();
}
