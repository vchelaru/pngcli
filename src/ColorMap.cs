namespace PngCli;

/// <summary>Old colors and the new one for each, given as text.</summary>
class ColorMap
{
    readonly Dictionary<uint, uint> map = [];

    public IEnumerable<uint> Old => map.Keys;

    /// <param name="text">old=new pairs of RRGGBB colors, separated by commas or spaces. "recolors" prints them as old>new, so that works too.</param>
    public ColorMap(string text)
    {
        foreach (var pair in text.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries))
        {
            if (pair.Split('=', '>') is not [var from, var to] || Visible(from) is not { } old || Visible(to) is not { } now)
                throw new CliError($"expected --map \"old=new,old=new\" with colors as RRGGBB or RRGGBBAA that aren't fully transparent, such as \"B82800=1860B8,F88800=40B8D8\": {pair}");
            if (!map.TryAdd(old, now)) throw new CliError($"--map has {Grid.Hex(old)} twice");
        }
        if (map.Count == 0) throw new CliError("--map has no colors in it");

        static uint? Visible(string text) => Grid.ParseColor(text) is { } color && (color & 0xFF) != 0 ? color : null;
    }

    public uint? New(uint old) => map.TryGetValue(old, out var color) ? color : null;

    /// <summary>What a map does to the shading of what it recolors: whether darker colors stay darker.</summary>
    public string Shading()
    {
        var colors = map.OrderByDescending(c => Grid.Brightness(c.Key)).ToArray();
        // Two shades that become equally bright are lost too.
        var isKept = !colors.Any(a => colors.Any(b => Grid.Brightness(a.Key) > Grid.Brightness(b.Key) && Grid.Brightness(a.Value) <= Grid.Brightness(b.Value)));
        return isKept ? "light to dark order kept"
            : $"LIGHT TO DARK ORDER CHANGED: with their brightness, {string.Join(", ", colors.Select(c => $"{Shade(c.Key)} became {Shade(c.Value)}"))}";

        static string Shade(uint color) => $"{Grid.Hex(color)} ({Grid.Brightness(color)})";
    }
}
