using Foundation;
using ImageIO;
using UIKit;

namespace PhotoAlbum.App.Pages;

public partial class BytesToImage
{
    private static partial Stream Thumbnail(byte[] bytes, int pixels)
    {
        using var data = NSData.FromArray(bytes);
        using var source = CGImageSource.FromData(data);
        if (source?.GetProperties(0) is not { PixelWidth: int width, PixelHeight: int height })
            return new MemoryStream(bytes);

        using var thumbnail = source.CreateThumbnail(0, new CGImageThumbnailOptions
        {
            CreateThumbnailFromImageAlways = true,
            CreateThumbnailWithTransform = true, // Turns the photo the way up that its camera recorded.
            // The limit is on the longer side, and the shorter one has to fill the square.
            MaxPixelSize = (int)Math.Ceiling((double)pixels * Math.Max(width, height) / Math.Min(width, height))
        });
        if (thumbnail == null) return new MemoryStream(bytes);

        using var image = new UIImage(thumbnail);
        return image.AsPNG()!.AsStream();
    }
}
