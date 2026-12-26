namespace PngCli;

/// <summary>The solid colors that stand for transparent on a sheet laid out for people.</summary>
static class Empty
{
    public const string Word = "empty";

    /// <param name="text">RRGGBB colors, separated by commas or spaces, or "none".</param>
    public static uint[] Parse(string text)
    {
        if (text == "none") return [];
        var colors = text.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries).Select(c => Grid.ParseColor(c) ?? throw new CliError($"expected the background colors as RRGGBB, such as \"FF00FF,008000\", or \"none\": {text}")).Distinct().ToArray();
        return colors.Length > 0 ? colors : throw new CliError("no background color given; write \"none\" to treat none as empty");
    }

    /// <summary>A copy with these colors made transparent.</summary>
    public static Image Clear(Image image, uint[] colors)
    {
        if (colors.Length == 0) return image;
        var clear = new Image(image.Width, image.Height, [.. image.Pixels]);
        for (var y = 0; y < image.Height; y++)
            for (var x = 0; x < image.Width; x++)
                if (colors.Contains(Grid.Color(image.At(x, y)))) clear.At(x, y).Clear();
        return clear;
    }

    /// <summary>The areas of a box with these colors that the sprite in it closes off from the edge of the box: holes in it, or pixels that belong to it.</summary>
    public static List<Region> Enclosed(Image image, Box box, uint[] colors) => colors.Length == 0 ? [] :
        [.. Region.Find(image, box, color => (color & 0xFF) == 0 || colors.Contains(color), diagonal: false)
            .Where(r => r.Box.Left > box.Left && r.Box.Top > box.Top && r.Box.Right < box.Right && r.Box.Bottom < box.Bottom)
            .Where(r => r.Colors.Keys.Any(colors.Contains))];
}
