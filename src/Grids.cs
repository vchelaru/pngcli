namespace PngCli;

/// <summary>A part of a sheet that is split into cells of one size, from its top-left corner.</summary>
readonly record struct GridArea(int Width, int Height, Box Area)
{
    /// <summary>The cells. Those at the right and bottom edge can be smaller.</summary>
    public IEnumerable<Box> Cells()
    {
        for (var y = Area.Top; y < Area.Bottom; y += Height)
            for (var x = Area.Left; x < Area.Right; x += Width) yield return new(x, y, Math.Min(Width, Area.Right - x), Math.Min(Height, Area.Bottom - y));
    }

    public override string ToString() => $"{Width},{Height}:{Area}";
}

/// <summary>Finds drawings that are several cells side by side with nothing between them.</summary>
static class Grids
{
    const int LeastSize = 6;

    /// <param name="image">The sheet with its background colors.</param>
    /// <param name="sprites">Only these are looked at.</param>
    public static List<GridArea> Suggest(Image image, Box area, Empty? empty, List<Box> sprites)
    {
        var found = new List<GridArea>();
        // An area of cell background with steps in its outline is made of cells for sure, and shows their size better than the art alone.
        if (empty is { Around: { } around, Colors.Length: > 1 }) Add(Empty.Clear(image, [around]), stepped: true);
        Add(Empty.Clear(image, empty?.Colors ?? []), stepped: false);
        return [.. Islands.InRows(found.Select(f => f.Area)).Select(a => found.First(f => f.Area == a))];

        void Add(Image image, bool stepped)
        {
            foreach (var region in Region.Find(image, area, c => (c & 0xFF) != 0).OrderByDescending(r => r.Box.Width * r.Box.Height))
            {
                if (Math.Max(region.Box.Width, region.Box.Height) < 2 * LeastSize || !sprites.Any(s => s.Overlaps(region.Box))) continue;
                if (stepped && region.Pixels == region.Box.Width * region.Box.Height) continue;
                // A frame around something.
                if (region.Pixels * 3 < region.Box.Width * region.Box.Height) continue;
                var alone = region.Alone(image);
                if ((Tiles(alone, region.Box) ?? Row(alone, region.Box)) is not { } grid) continue;
                grid = grid with { Area = Inside(grid.Area, area) };
                if (!found.Any(f => f.Area.Overlaps(grid.Area))) found.Add(grid);
            }
        }
    }

    static Box Inside(Box box, Box area)
    {
        var (left, top) = (Math.Max(box.Left, area.Left), Math.Max(box.Top, area.Top));
        return new(left, top, Math.Min(box.Right, area.Right) - left, Math.Min(box.Bottom, area.Bottom) - top);
    }

    /// <summary>
    /// Tiles go on into each other in places, but far more often the picture changes at the edge of a tile than elsewhere. How much
    /// more, for all the edges together, tells a tile size from a chance pattern.
    /// </summary>
    static GridArea? Tiles(Image image, Box box)
    {
        var (across, down) = (Scores(Continuity(image, columns: true), box.Left), Scores(Continuity(image, columns: false), box.Top));
        if (across.Count == 0 || down.Count == 0) return null;
        var (first, second) = (across.MaxBy(s => s.Score), down.MaxBy(s => s.Score));
        // Most tiles are square, so the size that is sure in one direction needs less in the other.
        var (sure, others) = first.Score >= second.Score ? (first, down) : (second, across);
        if (sure.Score < 4.5) return null;
        var same = others.Where(s => s.Size == sure.Size && s.Score >= 2.5).OrderByDescending(s => s.Score).FirstOrDefault();
        if (same.Size > 0) (first, second) = first.Score >= second.Score ? (first, same) : (same, second);
        else if (Math.Min(first.Score, second.Score) < 4.5) return null;
        // In a small drawing a few lines are easily alike by chance.
        if (box.Width / first.Size + box.Height / second.Size < 9) return null;

        var (left, top) = (box.Left - Rest(box.Left - first.Start, first.Size), box.Top - Rest(box.Top - second.Start, second.Size));
        var (width, height) = (box.Right - left, box.Bottom - top);
        return new(first.Size, second.Size, new(left, top, width + Rest(-width, first.Size), height + Rest(-height, second.Size)));
    }

    /// <summary>How likely each size is, with the lines counted from the edge of the sheet or from that of the drawing. At least 3 lines are needed.</summary>
    static List<(int Size, int Start, double Score)> Scores(double[] continuity, int offset)
    {
        var scores = new List<(int, int, double)>();
        for (var size = LeastSize; size * 3 < continuity.Length + 1 + size; size++)
            foreach (var start in new[] { 0, offset % size }.Distinct())
            {
                var (lines, rest) = (new List<double>(), new List<double>());
                for (var i = 1; i < continuity.Length; i++) (Rest(offset + i - start, size) == 0 ? lines : rest).Add(continuity[i]);
                if (lines.Count < 3) continue;
                var mean = rest.Average();
                var deviation = Math.Max(0.05, Math.Sqrt(rest.Average(c => (c - mean) * (c - mean))));
                scores.Add((size, start, (mean - lines.Average()) / deviation * Math.Sqrt(lines.Count)));
            }
        return scores;
    }

    /// <summary>For the line before each column, or row, how much of the drawing there goes on in the same color on its other side. From 0 to 1.</summary>
    static double[] Continuity(Image image, bool columns)
    {
        var (count, length) = columns ? (image.Width, image.Height) : (image.Height, image.Width);
        var continuity = new double[count];
        for (var i = 1; i < count; i++)
        {
            var (same, any) = (0, 0);
            for (var j = 0; j < length; j++)
            {
                var (a, b) = columns ? (Grid.Color(image.At(i - 1, j)), Grid.Color(image.At(i, j))) : (Grid.Color(image.At(j, i - 1)), Grid.Color(image.At(j, i)));
                if (a == 0 && b == 0) continue;
                any++;
                if (a == b) same++;
            }
            continuity[i] = any == 0 ? 0 : (double)same / any;
        }
        return continuity;
    }

    /// <summary>Sprites in a row that touch: the outline repeats, and hardly anything goes on from one into the next.</summary>
    static GridArea? Row(Image image, Box box)
    {
        var found = new List<(int Size, int Start, double Score)>();
        for (var size = LeastSize; size <= (box.Width + 2) / 2; size++)
            foreach (var start in new[] { box.Left - box.Left % size, box.Left }.Distinct())
            {
                if (Math.Abs(box.Right - start - size * Math.Round((double)(box.Right - start) / size)) > size / 8.0 || box.Left - start > size / 8) continue;
                var touching = 0.0;
                for (var x = start + size; x < box.Right - 1; x += size) touching = Math.Max(touching, Touching(x - box.Left));
                if (touching > 0.35) continue;
                var alike = Alike(size);
                if (alike - touching >= 0.5) found.Add((size, start, alike - touching));
            }
        if (found.Count == 0) return null;
        // Two sprites together repeat too, and often better than one alone.
        var least = found.Where(f => f.Score >= 0.75 * found.Max(o => o.Score)).Min(f => f.Size);
        // A pixel more or less hardly matters to the score, and the cells of most sheets are counted from its corner.
        var best = found.Where(f => f.Size >= least && f.Size <= least + Math.Max(1, least / 8)).OrderByDescending(f => f.Start % f.Size == 0).ThenByDescending(f => f.Score).First();
        var width = (int)Math.Round((double)(box.Right - best.Start) / best.Size) * best.Size;
        return new(best.Size, box.Height, new(best.Start, box.Top, Math.Max(width, box.Right - best.Start), box.Height));

        // From the first to the last place where they touch, because a hole in one drawing has some above and below it.
        double Touching(int x)
        {
            var rows = Enumerable.Range(0, image.Height).Where(y => image.At(x - 1, y)[3] != 0 && image.At(x, y)[3] != 0).ToArray();
            return rows.Length == 0 ? 0 : (double)(rows[^1] - rows[0] + 1) / image.Height;
        }

        // How much of the outline is still there when it is moved by one sprite.
        double Alike(int size)
        {
            var (both, any) = (0, 0);
            for (var y = 0; y < image.Height; y++)
                for (var x = size; x < image.Width; x++)
                {
                    var (a, b) = (image.At(x - size, y)[3] != 0, image.At(x, y)[3] != 0);
                    if (a || b) any++;
                    if (a && b) both++;
                }
            return any == 0 ? 0 : (double)both / any;
        }
    }

    static int Rest(int value, int size) => (value % size + size) % size;
}
