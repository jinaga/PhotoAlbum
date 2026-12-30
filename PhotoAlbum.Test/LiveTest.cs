using PhotoAlbum.Model;
using PhotoAlbum.Replicator;
using PhotoAlbum.ViewModels;

namespace PhotoAlbum.Test;

/// <summary>
/// Runs the view models against a real replicator, named by PHOTO_ALBUM_TEST_REPLICATOR.
/// The README says how to start one. Without it, these tests are skipped.
/// </summary>
public class LiveTest
{
    private static readonly string? Url = Environment.GetEnvironmentVariable("PHOTO_ALBUM_TEST_REPLICATOR");

    private sealed class LiveFactAttribute : FactAttribute
    {
        public LiveFactAttribute()
        {
            if (string.IsNullOrEmpty(Url)) Skip = "Set PHOTO_ALBUM_TEST_REPLICATOR to run this test.";
            Timeout = 40000;
        }
    }

    private sealed class NoNavigation : INavigator
    {
        public OpenedAlbum? Shown { get; private set; }
        public Task ShowAlbums(UserSession session) => Task.CompletedTask;
        public Task ShowAlbum(UserSession session, OpenedAlbum album) { Shown = album; return Task.CompletedTask; }
    }

    private readonly Ui ui = Ui.Thread;
    private readonly OpenedAlbums opened = new();
    private readonly NoNavigation navigator = new();

    private static Task<UserSession> Login(string name) => new DemoReplicator(new Uri(Url!)).Login(name);
    private static FileStream Image() => File.OpenRead(Path.Combine(AppContext.BaseDirectory, "photo.png"));

    private static async Task Until(Func<bool> condition, string what)
    {
        for (var i = 0; i < 150; i++)
        {
            try { if (condition()) return; } catch (InvalidOperationException) { /* changed while reading */ }
            await Task.Delay(100);
        }
        Assert.Fail($"Timed out waiting until {what}.");
    }

    private async Task<OpenedAlbum> CreateAlbum(AlbumsViewModel albums, string name)
    {
        albums.NewAlbumName = name;
        await albums.CreateAlbumCommand.ExecuteAsync();
        Assert.Null(albums.Error);
        await Until(() => albums.Albums.Rows.Any(row => row.Name == name), "the new album is listed");
        await albums.OpenAlbumCommand.ExecuteAsync(albums.Albums.Rows.Single(row => row.Name == name));
        return navigator.Shown!;
    }

    [LiveFact]
    public Task MembersShareAPhotoAndAnOutsiderIsRefused() => Ui.Run(async () =>
    {
        var name = $"Hiking {Guid.NewGuid()}";
        await using var alice = await Login("Alice");
        await using var ben = await Login("Ben");
        await using var carol = await Login("Carol");
        using var alicesAlbums = new AlbumsViewModel(alice, opened, navigator, ui);
        using var bensAlbums = new AlbumsViewModel(ben, opened, navigator, ui);
        await Task.WhenAll(alicesAlbums.Loaded, bensAlbums.Loaded);

        var album = await CreateAlbum(alicesAlbums, name);
        using var alicesView = new AlbumViewModel(alice, album, ui);
        await alicesView.Loaded.WaitAsync(TimeSpan.FromSeconds(10));
        await Until(() => alicesView.IsMember, "Alice is a member");
        Assert.Equal(["Ben", "Carol"], alicesView.PeopleToAdd.Order());
        Assert.True(alicesView.Photos.IsEmpty);

        // An album known to be empty says so at once when it is opened again.
        using (var emptyAgain = new AlbumViewModel(alice, album, ui))
        {
            var asked = false;
            emptyAgain.PropertyChanged += (_, _) => asked |= emptyAgain.IsLoading;
            await emptyAgain.Loaded.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.True(emptyAgain.Photos.IsEmpty);
            Assert.False(asked);
        }

        await alicesView.AddPhoto(Image());
        Assert.Null(alicesView.Error);
        await Until(() => alicesView.Photos.Rows.SingleOrDefault()?.State == PhotoState.Ready, "Alice's upload completes");

        // Ben's list is already open, and gains the album when Alice adds him.
        await alicesView.AddMemberCommand.ExecuteAsync("Ben");
        await Until(() => bensAlbums.Albums.Rows.Any(row => row.Name == name), "Ben's open list shows the album");
        using var bensView = new AlbumViewModel(ben, new OpenedAlbum(album.Album, name), ui);
        await bensView.Loaded.WaitAsync(TimeSpan.FromSeconds(10));
        await Until(() => bensView.Photos.Rows.SingleOrDefault()?.State == PhotoState.Ready, "Ben sees the image");
        Assert.Equal(File.ReadAllBytes(Image().Name), bensView.Photos.Rows[0].Image);
        Assert.False(bensView.IsCreator);

        // Opening the album again shows what is already here, and never an indicator.
        using var again = new AlbumViewModel(ben, new OpenedAlbum(album.Album, name), ui);
        var indicator = false;
        again.PropertyChanged += (_, _) => indicator |= again.IsLoading;
        await again.Loaded.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(PhotoState.Ready, Assert.Single(again.Photos.Rows).State);
        Assert.False(indicator);

        // Carol opens the album that Alice opened on this computer.
        using var carolsView = new AlbumViewModel(carol, album, ui);
        await carolsView.Loaded.WaitAsync(TimeSpan.FromSeconds(10));
        await Until(() => carolsView.PhotosToTry.SingleOrDefault()?.State == PhotoState.Refused, "Carol is refused");
        Assert.True(carolsView.IsOutsider);
        Assert.Null(carolsView.PhotosToTry[0].Image);
        Assert.Contains("forbidden", carolsView.PhotosToTry[0].Message);
        var j = carol.Client;
        Assert.DoesNotContain(await j.Query(AlbumSpecifications.AlbumsOfMember, alice.User), row => row.album == album.Album);
        Assert.Empty(await j.Query(AlbumSpecifications.Names, album.Album));
        Assert.Empty(await j.Query(AlbumSpecifications.Members, album.Album));
        Assert.Empty(await j.Query(AlbumSpecifications.Photos, album.Album));
        await carolsView.AddPhoto(Image());
        await Until(() => carolsView.Error?.Contains("Only members") == true, "the reason is shown");

        // Alice adds Carol, whose screen is still open.
        await alicesView.AddMemberCommand.ExecuteAsync("Carol");
        await Until(() => carolsView.Photos.Rows.SingleOrDefault()?.State == PhotoState.Ready, "the album opens for Carol");
        Assert.True(carolsView.IsMember);
        Assert.False(carolsView.IsOutsider);
        Assert.Empty(carolsView.PhotosToTry);
    });

    [LiveFact]
    public Task ARenameAndANewPhotoReachAnOpenAlbum() => Ui.Run(async () =>
    {
        var name = $"Garden {Guid.NewGuid()}";
        await using var alice = await Login("Alice");
        await using var ben = await Login("Ben");
        using var albums = new AlbumsViewModel(alice, opened, navigator, ui);
        await albums.Loaded.WaitAsync(TimeSpan.FromSeconds(10));
        var album = await CreateAlbum(albums, name);
        using var alicesView = new AlbumViewModel(alice, album, ui);
        await alicesView.Loaded.WaitAsync(TimeSpan.FromSeconds(10));
        await alicesView.AddMemberCommand.ExecuteAsync("Ben");
        await alice.Client.Push();

        using var bensView = new AlbumViewModel(ben, new OpenedAlbum(album.Album, name), ui);
        await bensView.Loaded.WaitAsync(TimeSpan.FromSeconds(10));
        await Until(() => bensView.IsMember, "Ben is a member");

        await alicesView.RenameCommand.ExecuteAsync(name + " 2");
        await Until(() => bensView.Name == name + " 2", "Ben sees the new name");
        await Until(() => albums.Albums.Rows.Any(row => row.Name == name + " 2"), "Alice's list shows the new name");

        await alicesView.AddPhoto(Image());
        await Until(() => bensView.Photos.Rows.SingleOrDefault()?.State == PhotoState.Ready, "the photo appears for Ben");
    });

    [LiveFact]
    public Task AFileThatIsNotAnImageIsRefusedBeforeItIsSaved() => Ui.Run(async () =>
    {
        await using var alice = await Login("Alice");
        using var albums = new AlbumsViewModel(alice, opened, navigator, ui);
        await albums.Loaded.WaitAsync(TimeSpan.FromSeconds(10));
        var album = await CreateAlbum(albums, $"Files {Guid.NewGuid()}");
        using var view = new AlbumViewModel(alice, album, ui);
        await view.Loaded.WaitAsync(TimeSpan.FromSeconds(10));
        await Until(() => view.IsMember, "Alice is a member");

        await view.AddPhoto(new MemoryStream("not an image"u8.ToArray()));
        await Until(() => view.Error?.Contains("JPEG, PNG or WebP") == true, "the reason is shown");
        await view.AddPhoto(new MemoryStream(new byte[JinagaConfig.MaxImageBytes + 1]));
        await Until(() => view.Error?.Contains("10 MB") == true, "the reason is shown");
        Assert.Empty(view.Photos.Rows);
    });
}
