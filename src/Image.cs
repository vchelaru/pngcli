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

    /// <summary>Reads a PNG, or draws a sprite or a sheet.</summary>
    public static Image Read(string path)
    {
        if (Sprite.IsSprite(path)) return Sprite.Load(path).Draw();
        if (SpriteSheet.IsSheet(path)) return SpriteSheet.Load(path).Draw();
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

    /// <summary>The longest side a file can ask for.</summary>
    public const int MaxSide = 16384;

    public static (int Width, int Height) ParseSize(string text, string file, int line)
    {
        var (width, height) = Box.TryParsePoint(text) ?? (0, 0);
        return width is > 0 and <= MaxSide && height is > 0 and <= MaxSide ? (width, height)
            : throw Grid.Error(file, line, $"expected a width and height from 1 to {MaxSide}, such as \"size 32,48\": {text}");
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

    /// <summary>The smallest box around everything visible in an area, or null when nothing is.</summary>
    public Box? Visible(Box area)
    {
        var (left, top, right, bottom) = (area.Right, area.Bottom, area.Left, area.Top);
        for (var y = area.Top; y < area.Bottom; y++)
            for (var x = area.Left; x < area.Right; x++)
                if (At(x, y)[3] != 0) (left, top, right, bottom) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x + 1), y + 1);
        return left < right ? new(left, top, right - left, bottom - top) : null;
    }

    /// <summary>Replaces an area of another image, which has to hold all of this one.</summary>
    public void CopyTo(Image target, int left, int top)
    {
        for (var y = 0; y < Height; y++)
            Pixels.AsSpan(y * Width * 4, Width * 4).CopyTo(target.Pixels.AsSpan(((top + y) * target.Width + left) * 4));
    }

    public Image Part(Box box)
    {
        var part = new Image(box.Width, box.Height);
        for (var y = 0; y < box.Height; y++)
            Pixels.AsSpan(((box.Top + y) * Width + box.Left) * 4, box.Width * 4).CopyTo(part.Pixels.AsSpan(y * box.Width * 4));
        return part;
    }

    /// <summary>Whether two images are the same but for colors hidden in transparent pixels.</summary>
    public bool LooksLike(Image other)
    {
        if (Width != other.Width || Height != other.Height) return false;
        for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
                if (!At(x, y).SequenceEqual(other.At(x, y)) && (At(x, y)[3] != 0 || other.At(x, y)[3] != 0)) return false;
        return true;
    }

    public void Write(string path)
    {
        using var file = File.Create(path);
        new ImageWriter().WritePng(Pixels, Width, Height, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, file);
    }
}
