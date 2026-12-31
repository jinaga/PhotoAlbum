namespace PhotoAlbum.App;

/// <summary>
/// Lets the user choose an image, and opens it.
/// </summary>
public static class ImagePicker
{
    private static readonly FilePickerFileType Images = new(new Dictionary<DevicePlatform, IEnumerable<string>>
    {
        [DevicePlatform.WinUI] = (string[])[".jpg", ".jpeg", ".png", ".webp"],
    });

    /// <returns>The image, or null if the user cancelled.</returns>
    public static async Task<Stream?> Pick()
    {
        var chosen = await FilePicker.Default.PickAsync(new PickOptions
        {
            PickerTitle = "Add a photo",
            FileTypes = Images,
        });
        return chosen == null ? null : await chosen.OpenReadAsync();
    }
}
