using PhotoAlbum.Model;

namespace PhotoAlbum.Test;

public class ImageTypesTest
{
    [Theory]
    [InlineData("FFD8FFE000104A46", ImageTypes.Jpeg)]
    [InlineData("89504E470D0A1A0A00", ImageTypes.Png)]
    [InlineData("524946461A00000057454250", ImageTypes.WebP)]
    [InlineData("474946383961", null)]
    [InlineData("52494646", null)]
    [InlineData("", null)]
    public void ReadsTheTypeFromTheFirstBytes(string hex, string? expected) =>
        Assert.Equal(expected, ImageTypes.Detect(Convert.FromHexString(hex)));
}
