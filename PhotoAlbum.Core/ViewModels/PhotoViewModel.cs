using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Jinaga.Http;
using PhotoAlbum.Model;
using PhotoAlbum.Replicator;

namespace PhotoAlbum.ViewModels;

public enum PhotoState
{
    Uploading,
    Loading,
    Ready,
    /// <summary>The fact arrived before its image did.</summary>
    WaitingForImage,
    Refused,
    Failed
}

/// <summary>
/// One photo: the fact that names an image, and the state of the image itself.
/// </summary>
public sealed partial class PhotoViewModel : ObservableObject
{
    private static readonly TimeSpan[] ArrivalDelays =
        [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(8)];

    private readonly UserSession session;
    private readonly IUiThread ui;
    private readonly CancellationToken closed;
    private readonly string factHash;

    public PhotoViewModel(
        UserSession session, IUiThread ui, Photo photo, string factHash, CancellationToken closed)
    {
        this.session = session;
        this.ui = ui;
        this.closed = closed;
        Photo = photo;
        this.factHash = factHash;
        Image = session.Images.GetValueOrDefault(photo.contentHash);
        State = session.Unsent.ContainsKey(factHash) ? PhotoState.Uploading
            : Image == null ? PhotoState.Loading
            : PhotoState.Ready;
    }

    public Photo Photo { get; }

    [ObservableProperty]
    public partial byte[]? Image { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRetry), nameof(IsBusy), nameof(IsRefused), nameof(Message))]
    public partial PhotoState State { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Message))]
    public partial string? Detail { get; private set; }

    public bool IsBusy => State is PhotoState.Uploading or PhotoState.Loading;
    public bool IsRefused => State is PhotoState.Refused;
    public bool CanRetry => State is PhotoState.WaitingForImage or PhotoState.Refused or PhotoState.Failed;

    public string? Message => State switch
    {
        PhotoState.Uploading => "Uploading",
        PhotoState.Loading => "Loading",
        PhotoState.WaitingForImage => "The image has not been uploaded yet.",
        PhotoState.Ready => null,
        _ => Detail
    };

    [RelayCommand]
    private Task Retry() => Transfer();

    /// <summary>Sends the image if this computer still owes it, and otherwise reads it.</summary>
    public async Task Transfer()
    {
        try
        {
            if (session.Unsent.TryGetValue(factHash, out var bytes))
            {
                await Upload(bytes);
            }
            else if (Image == null)
            {
                await Download();
            }
        }
        catch (OperationCanceledException) when (closed.IsCancellationRequested)
        {
        }
        catch (ContentRefusedException refusal)
        {
            Become(PhotoState.Refused, detail: FailureText.Describe(refusal));
        }
        catch (Exception ex)
        {
            Become(PhotoState.Failed, detail: FailureText.Describe(ex));
        }
    }

    private async Task Upload(byte[] bytes)
    {
        Become(PhotoState.Uploading);
        await session.Client.UploadContent(Photo, new MemoryStream(bytes), closed);
        session.Unsent.TryRemove(factHash, out _);
        Become(PhotoState.Ready, bytes);
    }

    private async Task Download()
    {
        Become(PhotoState.Loading);
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                var result = await session.Client.ReadContent(
                    AlbumSpecifications.Photos, Photo.album, Photo, closed);
                using var content = result.Content;
                using var copy = new MemoryStream();
                // Reading to the end checks the bytes against the hash that the photo names.
                await content.CopyToAsync(copy, closed);
                Become(PhotoState.Ready, session.Images[Photo.contentHash] = copy.ToArray());
                return;
            }
            catch (ContentRefusedException refusal) when (refusal.Code == "not_uploaded")
            {
                Become(PhotoState.WaitingForImage);
                if (attempt == ArrivalDelays.Length) return;
                await Task.Delay(ArrivalDelays[attempt], closed);
            }
        }
    }

    private void Become(PhotoState state, byte[]? image = null, string? detail = null) => ui.Post(() =>
    {
        if (image != null) Image = image;
        Detail = detail;
        State = state;
    });
}
