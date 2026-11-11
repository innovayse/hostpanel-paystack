using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Hostpanel.Sdk.Plugins.Manifest;

namespace Innovayse.Hostpanel.Plugins.Paystack.Tests.Support;

/// <summary>
/// Finds and reads the files of the repository that the release and listing tests check, in one place: the repository
/// root, the manifest (as text, as a document and as the SDK's manifest type), the icon and the header of a WebP
/// image.
/// </summary>
internal static class PluginFiles
{
    /// <summary>
    /// The shortest valid WebP file: the 12 byte RIFF header, a chunk header and the size fields read below.
    /// </summary>
    private const int MinWebpLength = 30;

    /// <summary>
    /// Where the format tag <c>WEBP</c> starts in the RIFF header.
    /// </summary>
    private const int WebpFormatOffset = 8;

    /// <summary>
    /// Where the tag of the first chunk starts.
    /// </summary>
    private const int WebpChunkOffset = 12;

    /// <summary>
    /// Where the width of a lossy (<c>VP8 </c>) image starts, a 16 bit value with 14 significant bits.
    /// </summary>
    private const int LossyWidthOffset = 26;

    /// <summary>
    /// Where the height of a lossy (<c>VP8 </c>) image starts, a 16 bit value with 14 significant bits.
    /// </summary>
    private const int LossyHeightOffset = 28;

    /// <summary>
    /// Where the packed size of a lossless (<c>VP8L</c>) image starts: 14 bits of width minus one, then 14 bits of
    /// height minus one.
    /// </summary>
    private const int LosslessSizeOffset = 21;

    /// <summary>
    /// Where the 24 bit width minus one of an extended (<c>VP8X</c>) image starts.
    /// </summary>
    private const int ExtendedWidthOffset = 24;

    /// <summary>
    /// Where the 24 bit height minus one of an extended (<c>VP8X</c>) image starts.
    /// </summary>
    private const int ExtendedHeightOffset = 27;

    /// <summary>
    /// The mask of the 14 significant bits of a lossy or lossless size field.
    /// </summary>
    private const int SizeMask = 0x3FFF;

    /// <summary>
    /// The folder of the icon beside the manifest in the test output, the way the package lays it out.
    /// </summary>
    private const string IconFolder = "assets";

    /// <summary>
    /// The file name of the icon.
    /// </summary>
    private const string IconFile = "icon.png";

    /// <summary>
    /// Reads the manifest the way the SDK types describe it: camelCase names, enum names in any case.
    /// </summary>
    private static readonly JsonSerializerOptions ManifestOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>
    /// Finds the repository root: the nearest folder above the test output that holds a solution file.
    /// </summary>
    /// <returns>The repository root folder.</returns>
    /// <exception cref="InvalidOperationException">No solution file was found above the test output.</exception>
    public static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && folder.GetFiles("*.sln").Length == 0)
        {
            folder = folder.Parent;
        }

        return folder?.FullName
            ?? throw new InvalidOperationException("The repository root was not found above the test output.");
    }

    /// <summary>
    /// Reads the text of the manifest as written in the repository.
    /// </summary>
    /// <returns>The content of <c>plugin.json</c>.</returns>
    public static string ReadManifestText()
    {
        return File.ReadAllText(
            Path.Combine(RepositoryRoot(), "src", "Innovayse.Hostpanel.Plugins.Paystack", "plugin.json"));
    }

    /// <summary>
    /// Reads the manifest as the SDK's manifest type, the way the host reads it.
    /// </summary>
    /// <returns>The manifest.</returns>
    public static PluginManifest LoadManifest()
    {
        return JsonSerializer.Deserialize<PluginManifest>(ReadManifestText(), ManifestOptions)!;
    }

    /// <summary>
    /// Gets the path of the icon the plugin ships, which sits beside the manifest in the test output.
    /// </summary>
    /// <returns>The path of the icon file; the file may not exist.</returns>
    public static string IconPath()
    {
        return Path.Combine(AppContext.BaseDirectory, IconFolder, IconFile);
    }

    /// <summary>
    /// Reads the bytes of the icon the plugin ships.
    /// </summary>
    /// <returns>The content of the icon file.</returns>
    public static byte[] ReadIcon()
    {
        return File.ReadAllBytes(IconPath());
    }

    /// <summary>
    /// Reads the manifest as written in the repository.
    /// </summary>
    /// <returns>The parsed manifest; the caller disposes it.</returns>
    public static JsonDocument ReadManifest()
    {
        return JsonDocument.Parse(ReadManifestText());
    }

    /// <summary>
    /// Reads the pixel size of a WebP image from its header.
    /// </summary>
    /// <param name="bytes">The file content.</param>
    /// <returns>
    /// The width and height, or <see langword="null"/> when the content is not a lossy, lossless or extended WebP
    /// image.
    /// </returns>
    public static (int Width, int Height)? ReadWebpSize(byte[] bytes)
    {
        if (bytes.Length < MinWebpLength
            || Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF"
            || Encoding.ASCII.GetString(bytes, WebpFormatOffset, 4) != "WEBP")
        {
            return null;
        }

        switch (Encoding.ASCII.GetString(bytes, WebpChunkOffset, 4))
        {
            case "VP8 ":
                return (
                    BitConverter.ToUInt16(bytes, LossyWidthOffset) & SizeMask,
                    BitConverter.ToUInt16(bytes, LossyHeightOffset) & SizeMask);
            case "VP8L":
                var bits = BitConverter.ToUInt32(bytes, LosslessSizeOffset);
                return ((int)(bits & SizeMask) + 1, (int)((bits >> 14) & SizeMask) + 1);
            case "VP8X":
                return (ReadUInt24(bytes, ExtendedWidthOffset) + 1, ReadUInt24(bytes, ExtendedHeightOffset) + 1);
            default:
                return null;
        }
    }

    /// <summary>
    /// Reads a 24 bit little endian value.
    /// </summary>
    /// <param name="bytes">The file content.</param>
    /// <param name="offset">Where the three bytes start.</param>
    /// <returns>The value.</returns>
    private static int ReadUInt24(byte[] bytes, int offset)
    {
        return bytes[offset] | (bytes[offset + 1] << 8) | (bytes[offset + 2] << 16);
    }
}
