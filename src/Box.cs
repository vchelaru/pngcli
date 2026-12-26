using System.Globalization;

namespace PngCli;

/// <summary>An area of an image in pixels from its top-left corner. Right and Bottom are exclusive.</summary>
readonly record struct Box(int Left, int Top, int Width, int Height)
{
    public int Right => Left + Width;
    public int Bottom => Top + Height;

    public static Box Parse(string text) => TryParse(text) ?? throw new CliError($"expected x,y,w,h in whole pixels, with w and h above 0: {text}");

    public static Box? TryParse(string text) => Numbers(text) is [var x, var y, > 0 and var w, > 0 and var h] ? new(x, y, w, h) : null;

    /// <summary>A whole number of pixels given to an option.</summary>
    public static int ParsePixels(string option, string text, int least, int most) =>
        int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var pixels) && pixels >= least && pixels <= most ? pixels
            : throw new CliError($"--{option} must be a whole number from {least} to {most}: {text}");

    public static (int X, int Y) ParsePoint(string text) => TryParsePoint(text) ?? throw new CliError($"expected x,y in whole pixels: {text}");

    public static (int X, int Y)? TryParsePoint(string text) => Numbers(text) is [var x, var y] ? (x, y) : null;

    static int[]? Numbers(string text)
    {
        var parts = text.Split(',');
        var numbers = new int[parts.Length];
        for (var i = 0; i < parts.Length; i++)
            if (!int.TryParse(parts[i], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out numbers[i])) return null;
        return numbers;
    }

    /// <summary>The smallest box that holds all of these.</summary>
    public static Box Around(IEnumerable<Box> boxes) => boxes.Aggregate((a, b) => new Box(Math.Min(a.Left, b.Left), Math.Min(a.Top, b.Top), 0, 0) is var corner
        ? corner with { Width = Math.Max(a.Right, b.Right) - corner.Left, Height = Math.Max(a.Bottom, b.Bottom) - corner.Top } : a);

    public bool FitsIn(Image image) => Left >= 0 && Top >= 0 && Width <= image.Width - Left && Height <= image.Height - Top;

    public bool Holds(int x, int y) => x >= Left && x < Right && y >= Top && y < Bottom;

    public bool Holds(Box part) => part.Left >= Left && part.Top >= Top && part.Right <= Right && part.Bottom <= Bottom;

    public bool Overlaps(Box other) => Left < other.Right && other.Left < Right && Top < other.Bottom && other.Top < Bottom;

    /// <param name="file">The image's name in the message.</param>
    public void CheckInside(Image image, string file)
    {
        if (!FitsIn(image)) throw new CliError($"box {this} is outside the {image.Width}x{image.Height} image {file}");
    }

    public override string ToString() => $"{Left},{Top},{Width},{Height}";
}
