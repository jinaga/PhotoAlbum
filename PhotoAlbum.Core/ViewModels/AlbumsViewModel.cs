using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Jinaga;
using PhotoAlbum.Model;
using PhotoAlbum.Replicator;

namespace PhotoAlbum.ViewModels;

/// <summary>
/// The albums the user is a member of, kept up to date as they are added to more.
/// </summary>
public sealed partial class AlbumsViewModel : ObservableObject, IDisposable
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
        Albums.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(Albums.HasAnswer)) RefreshOtherAlbums(); };
        Albums.Rows.CollectionChanged += (_, _) => RefreshOtherAlbums();
        Albums.Start(add => session.Client.Subscribe(
            AlbumSpecifications.AlbumsOfMember, session.User, (AlbumRow projection) => add(ToRow(projection))));
    }

    public string Title => $"{session.UserName}'s albums";
    public LiveList<AlbumRowViewModel> Albums { get; }
    public ObservableCollection<OpenedAlbum> OtherAlbums { get; } = [];
    public Task Loaded => Albums.Loaded;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CreateAlbumCommand))]
    public partial string NewAlbumName { get; set; } = "";

    [ObservableProperty]
    public partial string? Error { get; set; }

    private bool CanCreateAlbum => !string.IsNullOrWhiteSpace(NewAlbumName);

    [RelayCommand(CanExecute = nameof(CanCreateAlbum))]
    private async Task CreateAlbum()
    {
        Error = null;
        try
        {
            var name = NewAlbumName.Trim();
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

    [RelayCommand]
    private Task OpenAlbum(AlbumRowViewModel row) =>
        navigator.ShowAlbum(session, opened.Open(row.Hash, row.Album, row.Name));

    [RelayCommand]
    private Task OpenOtherAlbum(OpenedAlbum album) => navigator.ShowAlbum(session, album);

    /// <summary>Lists what this user did not create or join, once their own albums are known.</summary>
    public void RefreshOtherAlbums()
    {
        if (!Albums.HasAnswer) return;
        var mine = Albums.Rows.Select(row => row.Hash).ToHashSet();
        OtherAlbums.Clear();
        foreach (var album in opened.All.Where(album => !mine.Contains(session.Client.Hash(album.Album))))
        {
            OtherAlbums.Add(album);
        }
    }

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

public sealed partial class AlbumRowViewModel : ObservableObject
{
    public AlbumRowViewModel(Album album, string hash)
    {
        Album = album;
        Hash = hash;
        Names.CollectionChanged += (_, _) => OnPropertyChanged(nameof(Name));
    }

    public Album Album { get; }
    public string Hash { get; }
    public ObservableCollection<AlbumName> Names { get; } = [];

    /// <summary>
    /// Blank until a name arrives, which is a moment after the album does. Two names at once mean
    /// that two people renamed the album at the same time.
    /// </summary>
    public string Name => string.Join(" / ", Names.Select(name => name.value).Order());
}
