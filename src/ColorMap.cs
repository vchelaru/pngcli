namespace PngCli;

/// <summary>Old colors and the new one for each, given as text.</summary>
class ColorMap
{
    readonly Dictionary<uint, uint> map = [];
    /// <summary>The colors of each --map that this is made of.</summary>
    readonly List<uint[]> groups = [];

    public IEnumerable<uint> Old => map.Keys;

    /// <summary>Where it is for, counted in each frame, or null for everywhere.</summary>
    public Box? Box { get; }

    /// <param name="text">old=new pairs of RRGGBB colors, separated by commas or spaces, then maybe ":x,y,w,h". "recolors" prints pairs as old>new, so that works too.</param>
    public ColorMap(string text)
    {
        if (text.IndexOf(':') is >= 0 and var colon && PngCli.Box.TryParse(text[(colon + 1)..]) is { } box) (text, Box) = (text[..colon], box);
        foreach (var pair in text.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries))
        {
            if (pair.Split('=', '>') is not [var from, var to] || Visible(from) is not { } old || Visible(to) is not { } now)
                throw new CliError($"expected --map \"old=new,old=new\" with colors as RRGGBB or RRGGBBAA that aren't fully transparent, such as \"B82800=1860B8,F88800=40B8D8\", and for frames maybe \":x,y,w,h\" after them: {pair}");
            Add(old, now);
        }
        if (map.Count == 0) throw new CliError("--map has no colors in it");
        groups.Add([.. map.Keys]);

        static uint? Visible(string text) => Grid.ParseColor(text) is { } color && (color & 0xFF) != 0 ? color : null;
    }

    /// <summary>Several maps for the same pixels as one.</summary>
    public ColorMap(IEnumerable<ColorMap> maps)
    {
        foreach (var one in maps)
        {
            foreach (var (old, now) in one.map) Add(old, now);
            groups.AddRange(one.groups);
        }
    }

    void Add(uint old, uint now)
    {
        if (!map.TryAdd(old, now)) throw new CliError($"--map has {Grid.Hex(old)} twice");
    }

    public uint? New(uint old) => map.TryGetValue(old, out var color) ? color : null;

    public const string Kept = "light to dark order kept";

    /// <summary>
    /// What the map does to the shading: whether darker colors stay darker. Only colors that belong together are compared, those of one --map in one place.
    /// Empty when all of it is kept.
    /// </summary>
    /// <param name="places">Where the map was used, such as a layer, and the old colors there.</param>
    public string[] Shading(IEnumerable<(string Name, IReadOnlySet<uint> Colors)> places)
    {
        // Two shades that become equally bright are lost too.
        var changed = places.SelectMany(p => groups.Select(g => (p.Name, Colors: g.Where(p.Colors.Contains).ToArray())))
            .Select(p => (p.Name, Colors: p.Colors.Where(a => p.Colors.Any(b => IsLost(a, b) || IsLost(b, a))).OrderByDescending(Grid.Brightness).ToArray()))
            .Where(p => p.Colors.Length > 0)
            .GroupBy(p => string.Join(", ", p.Colors.Select(c => $"{Shade(c)} became {Shade(map[c])}")))
            .Select(g => $"LIGHT TO DARK ORDER CHANGED in {g.First().Name}{(g.Count() > 1 ? $" and {g.Count() - 1} more" : "")}: with their brightness, {g.Key}").ToArray();
        return changed;

        bool IsLost(uint light, uint dark) => Grid.Brightness(light) > Grid.Brightness(dark) && Grid.Brightness(map[light]) <= Grid.Brightness(map[dark]);
        static string Shade(uint color) => $"{Grid.Hex(color)} ({Grid.Brightness(color)})";
    }
}
