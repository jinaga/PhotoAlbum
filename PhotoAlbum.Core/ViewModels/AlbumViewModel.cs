using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Jinaga;
using Jinaga.Content;
using PhotoAlbum.Model;
using PhotoAlbum.Replicator;

namespace PhotoAlbum.ViewModels;

/// <summary>
/// One album: its photos, its members and its name.
/// </summary>
public sealed partial class AlbumViewModel : ObservableObject, IDisposable
{
    private readonly UserSession session;
    private readonly OpenedAlbum opened;
    private readonly IUiThread ui;
    private readonly CancellationTokenSource closed = new();
    private readonly LiveList<AlbumName> names;

    public AlbumViewModel(UserSession session, OpenedAlbum opened, IUiThread ui)
    {
        this.session = session;
        this.opened = opened;
        this.ui = ui;
        Name = opened.Name;
        names = new(ui);
        Members = new(ui, string.Compare);
        Photos = new(ui, (a, b) => b.Photo.createdAt.CompareTo(a.Photo.createdAt));
        names.Rows.CollectionChanged += (_, _) => RefreshName();
        Members.Rows.CollectionChanged += (_, _) => { RefreshPeopleToAdd(); RefreshMembership(); };
        names.PropertyChanged += (_, _) => RefreshState();
        Photos.PropertyChanged += (_, _) => RefreshState();
        Members.PropertyChanged += (_, _) => { RefreshPeopleToAdd(); RefreshMembership(); RefreshState(); };
        Loaded = Load();
    }

    private Album Album => opened.Album;

    public LiveList<PhotoViewModel> Photos { get; }
    public LiveList<string> Members { get; }
    /// <summary>What an outsider asks the replicator for, to see it refuse.</summary>
    public ObservableCollection<PhotoViewModel> PhotosToTry { get; } = [];
    public ObservableCollection<string> PeopleToAdd { get; } = [];
    public Task Loaded { get; }

    [ObservableProperty]
    public partial string Name { get; private set; }

    [ObservableProperty]
    public partial string? Error { get; set; }

    [ObservableProperty]
    public partial bool IsLoading { get; private set; }

    [ObservableProperty]
    public partial string? Failure { get; private set; }

    [ObservableProperty]
    public partial bool IsRetrying { get; private set; }

    [ObservableProperty]
    public partial bool IsMember { get; private set; }

    /// <summary>False until the replicator has answered, and when it could not be asked.</summary>
    [ObservableProperty]
    public partial bool IsOutsider { get; private set; }

    public bool IsCreator => Album.creator.publicKey == session.User.publicKey;

    [RelayCommand]
    private Task AddMember(string userName) => Do(async () =>
        await session.Client.Fact(new AlbumMember(Album, session.Directory[userName])));

    [RelayCommand]
    private Task Rename(string? newName) => Do(async () =>
    {
        if (string.IsNullOrWhiteSpace(newName) || newName.Trim() == Name) return;
        // Every current name is prior, so a rename also settles two made at the same time.
        await session.Client.Fact(new AlbumName(Album, newName.Trim(), [.. names.Rows]));
    });

    /// <summary>Saves the fact that names an image, then uploads the image.</summary>
    public Task AddPhoto(Stream image) => Do(async () =>
    {
        // A fact the replicator refuses would hold up the facts saved after it
        // (jinaga/jinaga.net#349), so do not save one that is sure to be refused.
        if (!IsMember) throw new InvalidOperationException("Only members can add photos to this album.");

        var bytes = await ReadImage(image);
        var mediaType = ImageTypes.Detect(bytes)
            ?? throw new InvalidOperationException("Choose a JPEG, PNG or WebP image.");
        var hash = await ContentHash.ComputeAsync(new MemoryStream(bytes));
        var photo = new Photo(Album, hash, mediaType, DateTime.UtcNow);

        // Photos adds this one to the screen, and finds its bytes here.
        session.Images[hash] = bytes;
        session.Unsent[session.Client.Hash(photo)] = bytes;
        await session.Client.Fact(photo);
    });

    public void Dispose()
    {
        closed.Cancel();
        names.Dispose();
        Members.Dispose();
        Photos.Dispose();
    }

    private static async Task<byte[]> ReadImage(Stream image)
    {
        using var copy = new MemoryStream();
        var buffer = new byte[81920];
        int count;
        while ((count = await image.ReadAsync(buffer)) > 0)
        {
            copy.Write(buffer, 0, count);
            if (copy.Length > JinagaConfig.MaxImageBytes)
            {
                throw new InvalidOperationException(
                    $"Choose an image of at most {JinagaConfig.MaxImageBytes / 1048576} MB.");
            }
        }
        return copy.ToArray();
    }

    private async Task Do(Func<Task> action)
    {
        Error = null;
        try
        {
            await action();
        }
        catch (Exception ex)
        {
            ui.Post(() => Error = FailureText.Describe(ex));
        }
    }

    /// <summary>
    /// Follows the members, and the rest of the album once this user is one of them.
    /// </summary>
    /// <remarks>
    /// Anybody may follow the members. The replicator sends an outsider nothing until somebody
    /// adds them, and then it sends the members, so the album opens in front of them. The photos
    /// wait for that, because until then an empty list would not mean that there are none.
    /// </remarks>
    private async Task Load()
    {
        Members.Start(add => session.Client.Subscribe(
            AlbumSpecifications.Members, Album, (User user) => add(session.NameOf(user))));
        await Members.Loaded;
        if (IsMember) await Task.WhenAll(names.Loaded, Photos.Loaded);
    }

    private void RefreshMembership()
    {
        if (closed.IsCancellationRequested) return;
        if (Members.Rows.Contains(session.UserName))
        {
            if (IsMember) return;
            IsMember = true;
            IsOutsider = false;
            PhotosToTry.Clear();
            names.Start(add => session.Client.Subscribe(AlbumSpecifications.Names, Album, add));
            Photos.Start(add => session.Client.Subscribe(
                AlbumSpecifications.Photos, Album, (Photo photo) => add(ToRow(photo))));
        }
        else if (Members.HasLoaded && !IsMember && !IsOutsider)
        {
            ShowAsOutsider();
        }
    }

    private void RefreshState()
    {
        IsLoading = Members.IsLoading || Photos.IsLoading;
        Failure = Members.Failure ?? Photos.Failure ?? names.Failure;
        IsRetrying = Members.IsRetrying || Photos.IsRetrying || names.IsRetrying;
    }

    [RelayCommand]
    private void Retry()
    {
        // Each does nothing unless it failed.
        Members.RetryCommand.Execute(null);
        names.RetryCommand.Execute(null);
        Photos.RetryCommand.Execute(null);
    }

    /// <summary>
    /// Asks for the images that a member saw on this computer, to show what the replicator answers.
    /// </summary>
    private void ShowAsOutsider()
    {
        IsOutsider = true;
        foreach (var photo in opened.Photos.Values) PhotosToTry.Add(ToRow(photo));
    }

    private void RefreshName()
    {
        // While a rename is under way, the old name goes before the new one arrives.
        if (names.Rows.Count == 0) return;
        Name = opened.Name = string.Join(" / ", names.Rows.Select(name => name.value).Order());
    }

    private void RefreshPeopleToAdd()
    {
        // Until every member is known, a member could look like somebody to add.
        string[] people = IsCreator && Members.HasLoaded
            ? [.. session.Directory.Keys.Except([.. Members.Rows, session.UserName])]
            : [];
        if (people.SequenceEqual(PeopleToAdd)) return;
        PeopleToAdd.Clear();
        foreach (var name in people) PeopleToAdd.Add(name);
    }

    private PhotoViewModel ToRow(Photo photo)
    {
        var hash = session.Client.Hash(photo);
        ui.Post(() => opened.Photos[hash] = photo);
        var row = new PhotoViewModel(session, ui, photo, hash, closed.Token);
        // Not awaited: saving a fact waits for the handlers it reaches, and an upload waits for
        // the fact, so waiting here for the upload would never end.
        _ = Task.Run(row.Transfer);
        return row;
    }
}
