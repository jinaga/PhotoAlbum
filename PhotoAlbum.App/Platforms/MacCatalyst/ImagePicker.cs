using Foundation;
using UIKit;
using UniformTypeIdentifiers;

namespace PhotoAlbum.App;

/// <summary>
/// Lets the user choose an image, and opens a copy of it.
/// </summary>
/// <remarks>
/// MAUI's FilePicker asks macOS for the original file, to read and write. The sandbox refuses that
/// to an app that may only read, and the picker then answers as if the user had cancelled.
/// </remarks>
public static class ImagePicker
{
    /// <returns>The image, or null if the user cancelled.</returns>
    public static async Task<Stream?> Pick()
    {
        using var picker = new UIDocumentPickerViewController(
            [UTTypes.Jpeg, UTTypes.Png, UTTypes.WebP], asCopy: true);
        var chosen = new TaskCompletionSource<NSUrl?>();
        picker.DidPickDocumentAtUrls += (_, e) => chosen.TrySetResult(e.Urls.FirstOrDefault());
        picker.WasCancelled += (_, _) => chosen.TrySetResult(null);
        Platform.GetCurrentUIViewController()!.PresentViewController(picker, true, null);

        if ((await chosen.Task)?.Path is not { } path) return null;
        // The copy is this app's to delete.
        return new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, FileOptions.DeleteOnClose);
    }
}
