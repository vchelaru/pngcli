namespace PngCli;

/// <summary>
/// The pixels that got another color in one frame, such as its clothes, to find in other frames. Skin and hair can have the same colors,
/// so a pixel is told apart by the art around it.
/// </summary>
class ColorChange
{
    /// <summary>How far from its place in the first frame a pixel is looked for, once the frames are lined up.</summary>
    const int Reach = 4;
    /// <summary>How much of the art around a pixel is compared, to each side.</summary>
    const int Around = 3;
    /// <summary>The most that lined up frames differ in place.</summary>
    const int MaxMove = 12;
    /// <summary>A bit against far matches, for each pixel of distance.</summary>
    const double Distance = 0.02;
    /// <summary>
    /// The share of the art around a pixel that may differ, more when it keeps its color far from everything that changed, and how much
    /// better the match has to be than the best one that says otherwise.
    /// </summary>
    const double MostDifferent = 0.4, MostDifferentAlone = 0.55, LeastLead = 0.1;

    static readonly (int X, int Y, double Weight)[] Neighbors = [.. from y in Enumerable.Range(-Around, 2 * Around + 1) from x in Enumerable.Range(-Around, 2 * Around + 1)
        where (x, y) != (0, 0) select (x, y, 1.0 / (1 + Math.Max(Math.Abs(x), Math.Abs(y))))];
    static readonly double TotalWeight = Neighbors.Sum(n => n.Weight);

    readonly Colors before;
    /// <summary>The new color of each pixel that has one, and the pixels of each old color.</summary>
    readonly Dictionary<(int X, int Y), uint> changed = [];
    readonly Dictionary<uint, (int X, int Y)[]> places;

    /// <param name="after">The frame with its new colors.</param>
    public ColorChange(Picture frame, Picture after, string name)
    {
        before = new(frame);
        var now = new Colors(after);
        if ((before.Width, before.Height) != (now.Width, now.Height)) throw new CliError($"{name} is {now.Width}x{now.Height}, and the frame it was made from {before.Width}x{before.Height}; give the recolored copy of that frame, and say which one it is with --on");
        var added = 0;
        for (var y = 0; y < before.Height; y++)
            for (var x = 0; x < before.Width; x++)
            {
                var (old, color) = (before[x, y], now[x, y]);
                if (old == color) continue;
                if (old == 0 || color == 0) added++;
                else if ((old & color & 0xFF) != 0xFF) throw new CliError($"pixel {x},{y} is partly transparent, and only opaque colors can be found in other frames");
                else changed[(x, y)] = color;
            }
        if (added > 0) throw new CliError($"{name} has {added} pixels that its frame doesn't have, or the other way around, and only new colors can be found in other frames; put what was added on a layer of its own and give \"follow\" that layer");
        if (changed.Count == 0) throw new CliError($"{name} has the same colors as its frame; first recolor it");
        places = changed.Keys.Select(p => before[p.X, p.Y]).Distinct().ToDictionary(c => c, c => before.All.Where(p => before[p.X, p.Y] == c).ToArray());
    }

    /// <summary>The colors of another frame that the first one doesn't have, with their pixels, so that nothing says whether they change.</summary>
    public IEnumerable<IGrouping<uint, (int X, int Y)>> Unknown(Picture picture)
    {
        var frame = new Colors(picture);
        var known = before.All.Select(p => before[p.X, p.Y]).ToHashSet();
        return frame.All.GroupBy(p => frame[p.X, p.Y]).Where(g => !known.Contains(g.Key));
    }

    /// <summary>The pixels of another frame to recolor, and those that may be wrong, recolored or not.</summary>
    public (Dictionary<(int X, int Y), uint> Pixels, List<(int X, int Y)> Unsure) Find(Picture picture)
    {
        var frame = new Colors(picture);
        var (moveX, moveY) = Move(frame);
        var (pixels, unsure) = (new Dictionary<(int X, int Y), uint>(), new List<(int X, int Y)>());
        foreach (var (x, y) in frame.All)
        {
            if (!places.TryGetValue(frame[x, y], out var same)) continue;
            // A color that is all clothes needs no look around it.
            var colors = same.Select(p => changed.GetValueOrDefault(p)).Distinct().ToArray();
            if (colors is [var only])
            {
                pixels[(x, y)] = only;
                continue;
            }

            // The best match for each new color, with 0 for the old one.
            var best = new Dictionary<uint, double>();
            var near = same.Where(p => Math.Abs(p.X + moveX - x) <= Reach && Math.Abs(p.Y + moveY - y) <= Reach).ToArray();
            foreach (var p in near.Length > 0 ? near : same)
            {
                var color = changed.GetValueOrDefault(p);
                var limit = best.GetValueOrDefault(color, double.MaxValue);
                var different = Distance * (Math.Abs(p.X + moveX - x) + Math.Abs(p.Y + moveY - y));
                foreach (var (dx, dy, weight) in Neighbors)
                {
                    if (before[p.X + dx, p.Y + dy] != frame[x + dx, y + dy]) different += weight / TotalWeight;
                    if (different >= limit) break;
                }
                if (different < limit) best[color] = different;
            }
            var order = best.OrderBy(b => b.Value).ThenBy(b => b.Key).ToArray();
            if (order[0].Key != 0) pixels[(x, y)] = order[0].Key;
            if (order[0].Value > (order is [(0, _)] ? MostDifferentAlone : MostDifferent) || (order.Length > 1 && order[1].Value - order[0].Value < LeastLead)) unsure.Add((x, y));
        }
        return (pixels, unsure);
    }

    /// <summary>How far most of the art moved, the smallest move of equal ones.</summary>
    (int X, int Y) Move(Colors frame) =>
        (from y in Enumerable.Range(-MaxMove, 2 * MaxMove + 1) from x in Enumerable.Range(-MaxMove, 2 * MaxMove + 1) orderby Math.Abs(x) + Math.Abs(y) select (X: x, Y: y))
            .MaxBy(m => before.All.Count(p => before[p.X, p.Y] == frame[p.X + m.X, p.Y + m.Y]));

    /// <summary>The colors of a picture, 0 where it is transparent and outside.</summary>
    class Colors
    {
        readonly uint[] colors;
        public int Width { get; }
        public int Height { get; }
        /// <summary>Every visible pixel.</summary>
        public (int X, int Y)[] All { get; }

        public Colors(Picture picture)
        {
            (Width, Height) = (picture.Box.Width, picture.Box.Height);
            colors = new uint[Width * Height];
            for (var y = 0; y < Height; y++)
                for (var x = 0; x < Width; x++)
                    if (Grid.Color(picture.Image.At(picture.Box.Left + x, picture.Box.Top + y)) is var color && (color & 0xFF) != 0) colors[y * Width + x] = color;
            All = [.. Enumerable.Range(0, colors.Length).Where(i => colors[i] != 0).Select(i => (i % Width, i / Width))];
        }

        public uint this[int x, int y] => x < 0 || y < 0 || x >= Width || y >= Height ? 0 : colors[y * Width + x];
    }
}
