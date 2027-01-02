using System.Globalization;

namespace PhotoAlbum.App.Pages;

/// <summary>Shows an image in a square whose side, in points, is the converter's parameter.</summary>
public partial class BytesToImage : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not byte[] bytes) return null;
        var side = double.Parse((string)parameter!, CultureInfo.InvariantCulture);
        var pixels = (int)Math.Ceiling(side * DeviceDisplay.MainDisplayInfo.Density);
        return ImageSource.FromStream(_ => Task.Run(() => Thumbnail(bytes, pixels)));
    }

    /// <summary>A copy just large enough to fill a square of this many pixels.</summary>
    private static partial Stream Thumbnail(byte[] bytes, int pixels);

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>True for text that is not empty and for a count that is not zero.</summary>
public class HasContent : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value switch { string text => text.Length > 0, int count => count > 0, _ => value != null };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
