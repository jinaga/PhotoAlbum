using Assisticant.Collections;
using Assisticant.Fields;
using Jinaga;
using PhotoAlbum.Model;
using PhotoAlbum.Replicator;

namespace PhotoAlbum.ViewModels;

/// <summary>
/// The albums the user is a member of, kept up to date as they are added to more.
/// </summary>
[NotifyPropertyChanged]
public sealed partial class AlbumsViewModel : IDisposable
{
    private readonly UserSession session;
    private readonly OpenedAlbums opened;
    private readonly INavigator navigator;
    private readonly IUiThread ui;

    public AlbumsViewModel(UserSession session, OpenedAlbums opened, INavigator navigator, IUiThread ui)
    {
        this.session = session;
        this.opened = opened;
        this.navigator = navigator;
        this.ui = ui;
        Albums = new(ui);
        Albums.Start(add => session.Client.Subscribe(
            AlbumSpecifications.AlbumsOfMember, session.User, (AlbumRow projection) => add(ToRow(projection))));
    }

    public string Title => $"{session.UserName}'s albums";
    public LiveList<AlbumRowViewModel> Albums { get; }
    public Task Loaded => Albums.Loaded;

    [Observable] public partial string? NewAlbumName { get; set; }
    [Observable] public partial string? Error { get; set; }

    /// <summary>What this user did not create or join, once their own albums are known.</summary>
    [Computed] private IEnumerable<OpenedAlbum> ComputeOtherAlbums() => Albums.HasAnswer
        ? opened.All.ExceptBy(Albums.Rows.Select(row => row.Hash), album => session.Client.Hash(album.Album))
        : [];

    private bool CanCreateAlbum => !string.IsNullOrWhiteSpace(NewAlbumName);

    [Command]
    private async Task CreateAlbum()
    {
        Error = null;
        try
        {
            var name = NewAlbumName!.Trim();
            var album = await session.Client.Fact(new Album(session.User, Guid.NewGuid().ToString()));
            await session.Client.Fact(new AlbumName(album, name, []));
            // The creator is not a member until a fact says so.
            await session.Client.Fact(new AlbumMember(album, session.User));
            NewAlbumName = "";
            // The replicator shares an album only once it knows who its members are.
            await session.Client.Push();
        }
        catch (Exception ex)
        {
            Error = FailureText.Describe(ex);
        }
    }

    [Command]
    private Task OpenAlbum(AlbumRowViewModel row) =>
        navigator.ShowAlbum(session, opened.Open(row.Hash, row.Album, row.Name));

    [Command]
    private Task OpenOtherAlbum(OpenedAlbum album) => navigator.ShowAlbum(session, album);

    public void Dispose() => Albums.Dispose();

    private AlbumRowViewModel ToRow(AlbumRow projection)
    {
        var row = new AlbumRowViewModel(projection.album, session.Client.Hash(projection.album));
        projection.names.OnAdded(name =>
        {
            ui.Post(() => row.Names.Add(name));
            return () => ui.Post(() => row.Names.Remove(name));
        });
        return row;
    }
}

[NotifyPropertyChanged]
public sealed partial class AlbumRowViewModel(Album album, string hash)
{
    public Album Album { get; } = album;
    public string Hash { get; } = hash;
    public ObservableList<AlbumName> Names { get; } = [];

    /// <summary>
    /// Blank until a name arrives, which is a moment after the album does. Two names at once mean
    /// that two people renamed the album at the same time.
    /// </summary>
    [Computed] private string ComputeName() => string.Join(" / ", Names.Select(name => name.value).Order());
}
