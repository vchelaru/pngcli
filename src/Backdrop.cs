namespace PngCli;

/// <summary>The one color that sprites are shown on.</summary>
/// <param name="Hidden">How many pixels of the sprites have it, and can't be seen.</param>
record Backdrop(uint Color, int Hidden)
{
    /// <summary>The first that no sprite has is used.</summary>
    static readonly uint[] Colors = [0xA0A0A0FF, 0x8098B0FF, 0xB09880FF];

    /// <summary>For text and lines on it.</summary>
    public byte[] Ink => Bytes(Grid.Brightness(Color) > 50 ? 0x000000FF : 0xFFFFFFFF);

    public byte[] Fill => Bytes(Color);

    /// <summary>A line to print, or nothing.</summary>
    public string Note => Hidden == 0 ? "" : $"\nnote: {(Hidden == 1 ? "1 pixel has" : $"{Hidden} pixels have")} the color of the background, so {(Hidden == 1 ? "it" : "they")} can't be seen; use another --background";

    /// <param name="given">The value of --background, or null to choose one.</param>
    public static uint? Parse(string? given) => given == null ? null
        : Grid.ParseColor(given.StartsWith('#') ? given[1..] : given) is { } color && (color & 0xFF) == 0xFF ? color : throw new CliError($"--background must be a color as RRGGBB: {given}");

    public static Backdrop For(uint? given, IEnumerable<Image> sprites)
    {
        var counts = new Dictionary<uint, int>();
        foreach (var color in sprites.SelectMany(s => s.Colors())) counts[color] = counts.GetValueOrDefault(color) + 1;
        var chosen = given ?? Colors.MinBy(c => counts.GetValueOrDefault(c));
        return new(chosen, counts.GetValueOrDefault(chosen));
    }

    public static byte[] Bytes(uint color) => [(byte)(color >> 24), (byte)(color >> 16), (byte)(color >> 8), (byte)color];
}
