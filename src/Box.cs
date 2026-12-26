using System.Globalization;

namespace PngCli;

/// <summary>An area of an image in pixels from its top-left corner. Right and Bottom are exclusive.</summary>
readonly record struct Box(int Left, int Top, int Width, int Height)
{
    public int Right => Left + Width;
    public int Bottom => Top + Height;

    public static Box Parse(string text) => Numbers(text) is [var x, var y, > 0 and var w, > 0 and var h]
        ? new(x, y, w, h)
        : throw new CliError($"expected x,y,w,h in whole pixels, with w and h above 0: {text}");

    public static (int X, int Y) ParsePoint(string text) => Numbers(text) is [var x, var y]
        ? (x, y)
        : throw new CliError($"expected x,y in whole pixels: {text}");

    static int[]? Numbers(string text)
    {
        var parts = text.Split(',');
        var numbers = new int[parts.Length];
        for (var i = 0; i < parts.Length; i++)
            if (!int.TryParse(parts[i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out numbers[i])) return null;
        return numbers;
    }

    public bool FitsIn(Image image) => Left >= 0 && Top >= 0 && Width <= image.Width - Left && Height <= image.Height - Top;

    public override string ToString() => $"{Left},{Top},{Width},{Height}";
}
