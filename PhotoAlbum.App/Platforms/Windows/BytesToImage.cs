namespace PhotoAlbum.App.Pages;

public partial class BytesToImage
{
    /// <summary>Windows still decodes the whole image.</summary>
    private static partial Stream Thumbnail(byte[] bytes, int pixels) => new MemoryStream(bytes);
}
