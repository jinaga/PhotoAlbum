using System.Collections.ObjectModel;
using PhotoAlbum.Model;
using PhotoAlbum.Replicator;

namespace PhotoAlbum.ViewModels;

/// <summary>Runs an action on the thread that owns the view.</summary>
public interface IUiThread
{
    void Post(Action action);
}

public interface INavigator
{
    Task ShowAlbums(UserSession session);
    Task ShowAlbum(UserSession session, OpenedAlbum album);
}

/// <summary>
/// An album that somebody opened on this computer, with the photos they saw in it.
/// </summary>
public class OpenedAlbum(Album album, string name)
{
    public Album Album { get; } = album;
    public string Name { get; set; } = name;
    public Dictionary<string, Photo> Photos { get; } = [];
}

/// <summary>
/// The albums opened since the application started, by any user.
/// </summary>
/// <remarks>
/// This is how the demo lets a user who is not a member try to open an album. The replicator
/// tells them nothing about it, so they need something to ask for. Holding the facts gives them
/// no access, because the replicator decides that for each request.
/// </remarks>
public class OpenedAlbums
{
    private readonly Dictionary<string, OpenedAlbum> albums = [];

    public IEnumerable<OpenedAlbum> All => albums.Values;

    public OpenedAlbum Open(string hash, Album album, string name)
    {
        if (!albums.TryGetValue(hash, out var opened))
        {
            opened = albums[hash] = new OpenedAlbum(album, name);
        }
        opened.Name = name;
        return opened;
    }
}

internal static class CollectionExtensions
{
    public static void InsertSorted<T>(this ObservableCollection<T> collection, T item, Comparison<T> compare)
    {
        var index = 0;
        while (index < collection.Count && compare(collection[index], item) <= 0) index++;
        collection.Insert(index, item);
    }
}
