using System.Buffers.Binary;

namespace PngCli;

/// <summary>What was found on a sheet: the sprites, what is there but is no sprite, and what to check.</summary>
record Layout(List<Box> Sprites, List<(string Kind, Box Box)> LeftOut, List<string> Notes)
{
    /// <param name="image">The sheet as it is, with its background colors.</param>
    /// <param name="empty">Null when it has none.</param>
    /// <param name="grid">The size to split cells by, or the whole area when there are no cells.</param>
    /// <param name="areas">Parts to split into cells whatever is in them.</param>
    public static Layout Find(Image image, Box area, Empty? empty, int gap, (int Width, int Height)? grid, GridArea[] areas)
    {
        if (areas.Length > 0)
        {
            var whole = Empty.Clear(image, [0, .. empty?.Colors ?? []]);
            var rest = new Image(image.Width, image.Height, [.. image.Pixels]);
            // A separate sprite that reaches into the part from outside is no cell of it.
            var beside = Region.Find(whole, area, c => (c & 0xFF) != 0).Where(r => areas.Any(a => a.Area.Overlaps(r.Box) && !a.Area.Holds(r.Box) && r.Box.Width <= 2 * a.Width && r.Box.Height <= 2 * a.Height)).ToArray();
            foreach (var part in areas)
                for (var y = part.Area.Top; y < part.Area.Bottom; y++)
                    for (var x = part.Area.Left; x < part.Area.Right; x++) BinaryPrimitives.WriteUInt32BigEndian(rest.At(x, y), empty?.Around ?? 0);
            foreach (var (x, y) in beside.SelectMany(r => r.Points))
            {
                image.At(x, y).CopyTo(rest.At(x, y));
                whole.At(x, y).Clear();
            }
            var others = Find(rest, area, empty, gap, grid, []);
            var all = Islands.InRows([.. others.Sprites, .. areas.SelectMany(a => a.Cells()).Where(c => whole.Visible(c) != null)]);
            return others with { Sprites = all };
        }

        var colors = empty?.Colors ?? [];
        var clear = Empty.Clear(image, colors);
        var cellColors = colors.Where(c => c != empty!.Around).ToHashSet();
        var layout = new Layout([], [], []);
        if (colors.Length == 0)
        {
            layout.Sprites.AddRange(grid is { } size ? new GridArea(size.Width, size.Height, area).Cells().Where(HasArt) : Islands.Find(clear, area, gap));
            return layout;
        }

        var (cells, loose) = (new List<Box>(), new List<Region>());
        foreach (var region in Region.Find(image, area, c => (c & 0xFF) != 0 && c != empty!.Around))
        {
            var edge = region.EdgeColors(image);
            // Palettes can hold a cell's color too, so they are looked for first.
            if (IsPalette(image, region)) layout.LeftOut.Add(("palette", region.Box));
            else if (SpansSheet(region.Box)) layout.LeftOut.Add(("frame", region.Box));
            else if (cellColors.Sum(c => edge.GetValueOrDefault(c)) * 10 < edge.Values.Sum()) loose.Add(region);
            else if (HasArt(region.Box)) cells.Add(region.Box);
            else layout.LeftOut.Add(("empty-cell", region.Box));
        }

        foreach (var group in Swatches(image, loose))
        {
            loose.RemoveAll(r => group.Contains(r.Box));
            var (left, top) = (group.Min(b => b.Left), group.Min(b => b.Top));
            layout.LeftOut.Add(("palette", new(left, top, group.Max(b => b.Right) - left, group.Max(b => b.Bottom) - top)));
        }

        // Letters are many small parts in the same one or two colors; art has more colors, or doesn't come in such numbers.
        var ink = loose.Where(r => r.Colors.Count <= 2).GroupBy(Ink).Where(g => g.Count() >= 5).Select(g => g.Key).ToHashSet();
        var letters = loose.Where(r => ink.Contains(Ink(r))).Select(r => r.Box).ToList();
        // The letters of a line are closer together than they are high.
        var height = letters.Count == 0 ? 0 : letters.Select(b => b.Height).Order().ElementAt(letters.Count / 2);
        layout.LeftOut.AddRange(Islands.Join(letters, height / 2 + 1).Select(b => ("text", b)));

        if (grid is { } given)
        {
            cells = [.. cells.SelectMany(c => c.Width % given.Width == 0 && c.Height % given.Height == 0 ? new GridArea(given.Width, given.Height, c).Cells().Where(HasArt) : [c])];
            if (cells.Count == 0) loose = [];
            if (cells.Count == 0) cells = [.. new GridArea(given.Width, given.Height, area).Cells().Where(HasArt)];
        }
        var sprites = loose.Where(r => !ink.Contains(Ink(r))).Select(r => r.Box);
        layout.Sprites.AddRange(Islands.InRows(Islands.Join([.. cells, .. sprites], gap)));
        var ordered = Islands.InRows(layout.LeftOut.Select(l => l.Box)).Distinct().SelectMany(b => layout.LeftOut.Where(l => l.Box == b)).Distinct().ToArray();
        layout.LeftOut.Clear();
        layout.LeftOut.AddRange(ordered);

        if (grid == null && cells.GroupBy(c => (c.Width, c.Height)).Where(g => g.Count() >= 3).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).FirstOrDefault() is { Key: var (w, h) })
        {
            var several = layout.Sprites.Select((b, i) => (Box: b, Name: $"sprite{i + 1}")).Where(s => cells.Contains(s.Box) && ((s.Box.Width > w && s.Box.Width % w == 0 && s.Box.Height == h) || (s.Box.Height > h && s.Box.Height % h == 0 && s.Box.Width == w))).ToArray();
            if (several.Length > 0)
                layout.Notes.Add($"{several.Length} cells are as big as several {w}x{h} ones in a row: {string.Join(", ", several.Take(8).Select(s => s.Name))}{(several.Length > 8 ? ", ..." : "")}. If they hold several sprites, add --grid {w},{h}");
        }
        return layout;

        bool HasArt(Box box) => clear.Visible(box) != null;
        bool SpansSheet(Box box) => (box.Left == 0 && box.Right == image.Width) || (box.Top == 0 && box.Bottom == image.Height);
        static string Ink(Region region) => string.Join(' ', region.Colors.Keys.Order());
    }

    /// <summary>Rows and columns of at least 3 boxes of the same size, each of another plain color: a palette with room between its colors.</summary>
    static List<Box[]> Swatches(Image image, List<Region> regions)
    {
        var plain = regions.Where(r => IsPlain(image, r)).ToList();
        var groups = new List<Box[]>();
        while (plain.Count > 0)
        {
            var group = new List<Region> { plain[0] };
            plain.RemoveAt(0);
            for (var i = 0; i < group.Count; i++)
            {
                var beside = plain.Where(r => AreBeside(group[i].Box, r.Box)).ToArray();
                group.AddRange(beside);
                plain.RemoveAll(beside.Contains);
            }
            if (group.Select(r => Grid.Color(image.At(r.Box.Left, r.Box.Top))).Distinct().Count() >= 3) groups.Add([.. group.Select(r => r.Box)]);
        }
        return groups;

        static bool AreBeside(Box a, Box b) => (a.Width, a.Height) == (b.Width, b.Height)
            && ((a.Top == b.Top && Math.Abs(a.Left - b.Left) <= 2 * a.Width) || (a.Left == b.Left && Math.Abs(a.Top - b.Top) <= 2 * a.Height));
    }

    static bool IsPlain(Image image, Region region)
    {
        var box = region.Box;
        if (region.Pixels != box.Width * box.Height || box.Width < 3 || box.Height < 3) return false;
        for (var y = box.Top; y < box.Bottom; y++)
            for (var x = box.Left; x < box.Right; x++)
                if ((x > box.Left && !IsNear(image.At(x, y), image.At(x - 1, y))) || (y > box.Top && !IsNear(image.At(x, y), image.At(x, y - 1)))) return false;
        return true;
    }

    /// <summary>Whether it is the same block of color. One can have a hardly visible shade at its edge.</summary>
    static bool IsNear(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b) => Math.Abs(a[0] - b[0]) <= 4 && Math.Abs(a[1] - b[1]) <= 4 && Math.Abs(a[2] - b[2]) <= 4 && Math.Abs(a[3] - b[3]) <= 4;

    /// <summary>A row, or up to 3, of plain blocks of the same size.</summary>
    static bool IsPalette(Image image, Region region)
    {
        var box = region.Box;
        if (region.Pixels != box.Width * box.Height || region.Colors.Count < 3) return false;
        var (width, height) = (box.Width, box.Height);
        for (var y = box.Top; y < box.Bottom; y++)
            for (var x = box.Left; x < box.Right; x++)
            {
                if (x > box.Left && !IsNear(image.At(x, y), image.At(x - 1, y))) width = Divisor(width, x - box.Left);
                if (y > box.Top && !IsNear(image.At(x, y), image.At(x, y - 1))) height = Divisor(height, y - box.Top);
                if (width < 3 || height < 3) return false;
            }
        return Math.Min(box.Width / width, box.Height / height) <= 3;

        static int Divisor(int a, int b) => b == 0 ? a : Divisor(b, a % b);
    }
}
