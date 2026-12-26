using StbImageSharp;
using StbImageWriteSharp;

namespace PngCli;

/// <summary>A picture in memory. Pixels are RGBA, 4 bytes each, not premultiplied.</summary>
class Image(int width, int height, byte[] pixels)
{
    public int Width { get; } = width;
    public int Height { get; } = height;
    public byte[] Pixels { get; } = pixels;
    public Box Whole => new(0, 0, Width, Height);

    public Image(int width, int height) : this(width, height, new byte[width * height * 4]) { }

    public Span<byte> At(int x, int y) => Pixels.AsSpan((y * Width + x) * 4, 4);

    static ReadOnlySpan<byte> Signature => [0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10];

    public static bool IsPng(ReadOnlySpan<byte> file) => file.StartsWith(Signature);

    public static Image Read(string path)
    {
        if (!File.Exists(path)) throw new CliError($"file not found: {path}");
        var bytes = File.ReadAllBytes(path);
        // The decoder also takes other formats, and cuts 16-bit colors down to 8 without saying so.
        if (!IsPng(bytes)) throw new CliError($"not a PNG: {path}");
        const int bitDepth = 24;
        if (bytes.Length > bitDepth && bytes[bitDepth] == 16) throw new CliError($"{path} has 16 bits per channel; only up to 8 are supported");
        try
        {
            var image = ImageResult.FromMemory(bytes, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
            return new(image.Width, image.Height, image.Data);
        }
        catch (Exception e) when (e is not OutOfMemoryException) { throw new CliError($"can't read {path}; the PNG is damaged: {e.Message}"); }
    }

    /// <summary>Refuses an output that would replace an input, or can't be written.</summary>
    public static void CheckOutput(string path, params string[] inputs)
    {
        if (!path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) throw new CliError($"the output must be a .png: {path}");
        if (inputs.Any(i => Path.GetFullPath(i).Equals(Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase)))
            throw new CliError($"{path} is one of the inputs; the output must be a new path, to copy over the original after checking it");
        var folder = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!Directory.Exists(folder)) throw new CliError($"folder not found: {folder}");
    }

    public void Write(string path)
    {
        using var file = File.Create(path);
        new ImageWriter().WritePng(Pixels, Width, Height, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, file);
    }
}
