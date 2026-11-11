using System.Text.RegularExpressions;
using Innovayse.Hostpanel.Plugins.Paystack.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests;

/// <summary>
/// What the marketplace shows for the plugin: the tags in <c>plugin.json</c> and the images in the <c>screenshots</c>
/// folder that ships in the package, the cover included. The marketplace refuses a package whose tags or images break
/// its rules, so these tests fail first, in this repository, instead of at publish time.
/// </summary>
public sealed partial class PluginListingTests
{
    /// <summary>
    /// The most tags a manifest may list.
    /// </summary>
    private const int MaxTags = 10;

    /// <summary>
    /// The largest screenshot the marketplace accepts, in bytes (2 MiB).
    /// </summary>
    private const int MaxImageBytes = 2 * 1024 * 1024;

    /// <summary>
    /// The largest side of a screenshot the marketplace accepts, in pixels.
    /// </summary>
    private const int MaxSidePixels = 8000;

    /// <summary>
    /// The width every listing image has, in pixels.
    /// </summary>
    private const int ImageWidth = 1600;

    /// <summary>
    /// The height every listing image has, in pixels.
    /// </summary>
    private const int ImageHeight = 1000;

    /// <summary>
    /// The most screenshots a listing may carry.
    /// </summary>
    private const int MaxScreenshots = 10;

    /// <summary>
    /// The fewest images the listing needs: the cover and one screenshot.
    /// </summary>
    private const int MinScreenshots = 2;

    /// <summary>
    /// The cover file name.
    /// </summary>
    private const string CoverFile = "paystack-cover.webp";

    /// <summary>
    /// A tag: 2 to 30 lowercase letters, digits or hyphens.
    /// </summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex("^[a-z0-9-]{2,30}$", RegexOptions.CultureInvariant)]
    private static partial Regex TagPattern();

    /// <summary>
    /// Builds the 30 byte header of an extended WebP image that is 1000 pixels high and about 1600 pixels wide.
    /// </summary>
    /// <param name="widthLow">The low byte of the width minus one; 0x3F makes the width 1600.</param>
    /// <returns>The header bytes.</returns>
    private static byte[] ExtendedHeader(byte widthLow)
    {
        return
        [
            0x52, 0x49, 0x46, 0x46, 0x16, 0x00, 0x00, 0x00, 0x57, 0x45, 0x42, 0x50,
            0x56, 0x50, 0x38, 0x58, 0x0A, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00,
            widthLow, 0x06, 0x00, 0xE7, 0x03, 0x00,
        ];
    }

    /// <summary>
    /// Asserts that an image is a real WebP inside the marketplace limits and has exactly the size every listing image
    /// has.
    /// </summary>
    /// <param name="file">The image file.</param>
    private static void AssertListingImage(string file)
    {
        var bytes = File.ReadAllBytes(file);
        var size = PluginFiles.ReadWebpSize(bytes);

        Assert.InRange(bytes.Length, 1, MaxImageBytes);
        Assert.NotNull(size);
        Assert.InRange(size.Value.Width, 1, MaxSidePixels);
        Assert.InRange(size.Value.Height, 1, MaxSidePixels);
        Assert.Equal((ImageWidth, ImageHeight), size.Value);
    }

    /// <summary>
    /// The manifest lists one to ten tags, each well formed, none twice.
    /// </summary>
    [Fact]
    public void Manifest_Tags_AreWellFormed()
    {
        using var manifest = PluginFiles.ReadManifest();
        var tags = manifest.RootElement.GetProperty("tags").EnumerateArray()
            .Select(tag => tag.GetString() ?? string.Empty)
            .ToList();

        Assert.NotEmpty(tags);
        Assert.True(tags.Count <= MaxTags, "A manifest lists at most 10 tags.");
        Assert.Equal(tags.Count, tags.Distinct().Count());
        Assert.All(tags, tag => Assert.Matches(TagPattern(), tag));
    }

    /// <summary>
    /// The cover is among the images that ship in the package.
    /// </summary>
    [Fact]
    public void Screenshots_Folder_ContainsTheCover()
    {
        Assert.True(File.Exists(Path.Combine(PluginFiles.RepositoryRoot(), "screenshots", CoverFile)));
    }

    /// <summary>
    /// Every image in the screenshots folder, the cover included, is a real WebP inside the marketplace limits at the
    /// listing size of 1600 by 1000, there are at most ten, and each has its editable SVG source in the design folder.
    /// </summary>
    [Fact]
    public void Screenshots_Folder_HoldsListingImagesWithSources()
    {
        var root = PluginFiles.RepositoryRoot();
        var files = Directory.GetFiles(Path.Combine(root, "screenshots"), "*.webp");

        Assert.InRange(files.Length, MinScreenshots, MaxScreenshots);
        foreach (var file in files)
        {
            AssertListingImage(file);
            var source = Path.Combine(root, "design", Path.GetFileNameWithoutExtension(file) + ".svg");
            Assert.True(File.Exists(source), file + " needs its SVG source");
        }
    }

    /// <summary>
    /// The size reader tells a real image from a file that only has the extension, so the check above can fail.
    /// </summary>
    [Fact]
    public void ReadWebpSize_NotAnImage_ReturnsNull()
    {
        Assert.Null(PluginFiles.ReadWebpSize(new byte[64]));
        Assert.Null(PluginFiles.ReadWebpSize([]));
    }

    /// <summary>
    /// The size reader reads the size of an extended image header, and a header of another size reads as that size, so
    /// an image that is not 1600 by 1000 fails the check above.
    /// </summary>
    [Fact]
    public void ReadWebpSize_ExtendedHeader_ReadsTheStatedSize()
    {
        Assert.Equal((ImageWidth, ImageHeight), PluginFiles.ReadWebpSize(ExtendedHeader(0x3F)));
        Assert.Equal((ImageWidth - 1, ImageHeight), PluginFiles.ReadWebpSize(ExtendedHeader(0x3E)));
    }

    /// <summary>
    /// The editable source of the cover stays in the repository, so the picture can be changed without redrawing it.
    /// </summary>
    [Fact]
    public void Cover_Source_StaysInTheDesignFolder()
    {
        var path = Path.Combine(PluginFiles.RepositoryRoot(), "design", "paystack-cover.svg");

        Assert.True(File.Exists(path));
        Assert.Contains("<svg", File.ReadAllText(path), StringComparison.Ordinal);
    }
}
