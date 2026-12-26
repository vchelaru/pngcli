namespace PngCli;

/// <summary>A picture that several titled pictures are placed on.</summary>
class Sheet
{
    static ReadOnlySpan<byte> White => [255, 255, 255, 255];
    static ReadOnlySpan<byte> Background => [40, 40, 48, 255];
    static ReadOnlySpan<byte> LightSquare => [204, 204, 204, 255];
    static ReadOnlySpan<byte> DarkSquare => [153, 153, 153, 255];

    public Image Image { get; }

    public Sheet(int width, int height)
    {
        Image = new(width, height);
        Fill(0, 0, width, height, Background);
    }

    /// <summary>Places equal pictures in rows, with the number of columns that makes the sheet's longest side shortest.</summary>
    /// <param name="group">How many pictures in a row belong together; the number of columns is a multiple of it, and the count has to be too.</param>
    /// <param name="columns">The number of columns to use instead.</param>
    public static (int Columns, long Width, long Height) Arrange(int count, long width, long height, int gap, int group = 1, int? columns = null) => (columns is { } fixedCount ? [Math.Min(fixedCount, count)] : Enumerable.Range(1, count / group).Select(c => c * group))
        .Select(c => (Columns: c, Width: gap + c * (width + gap), Height: gap + (count + c - 1) / c * (height + gap)))
        .MinBy(l => Math.Max(l.Width, l.Height));

    public void Fill(int left, int top, int width, int height, ReadOnlySpan<byte> color)
    {
        for (var y = top; y < top + height; y++)
            for (var x = left; x < left + width; x++) color.CopyTo(Image.At(x, y));
    }

    /// <summary>The squares that show where a picture is transparent.</summary>
    public void Checkerboard(int left, int top, int width, int height)
    {
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++) ((x / 8 + y / 8) % 2 == 0 ? LightSquare : DarkSquare).CopyTo(Image.At(left + x, top + y));
    }

    /// <param name="color">White when left out.</param>
    public void Write(string text, int left, int top, int scale, ReadOnlySpan<byte> color = default)
    {
        for (var y = 0; y < PixelFont.Height; y++)
            for (var x = 0; x < PixelFont.Width(text); x++)
                if (PixelFont.IsInk(text, x, y)) Fill(left + x * scale, top + y * scale, scale, scale, color.IsEmpty ? White : color);
    }

    /// <summary>A line around a rectangle, just outside it, as far as it is on the sheet.</summary>
    public void Frame(int left, int top, int width, int height, int thickness, ReadOnlySpan<byte> color)
    {
        for (var y = Math.Max(0, top - thickness); y < Math.Min(Image.Height, top + height + thickness); y++)
            for (var x = Math.Max(0, left - thickness); x < Math.Min(Image.Width, left + width + thickness); x++)
                if (x < left || y < top || x >= left + width || y >= top + height) color.CopyTo(Image.At(x, y));
    }

    /// <summary>Draws a pixel as a square over what is there.</summary>
    public void Blend(int left, int top, int size, ReadOnlySpan<byte> pixel)
    {
        for (var y = top; y < top + size; y++)
            for (var x = left; x < left + size; x++)
            {
                var target = Image.At(x, y);
                for (var c = 0; c < 3; c++) target[c] = (byte)((pixel[c] * pixel[3] + target[c] * (255 - pixel[3])) / 255);
            }
    }
}
