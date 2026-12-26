namespace PngCli;

/// <summary>Finds the separate sprites in a picture.</summary>
static class Islands
{
    /// <summary>The boxes around visible pixels that touch, or have no more than a gap of transparent pixels between their boxes, row by row. No two overlap.</summary>
    public static List<Box> Find(Image image, Box area, int gap)
    {
        var seen = new bool[area.Width * area.Height];
        var boxes = new List<Box>();
        var open = new Stack<(int X, int Y)>();
        for (var y = area.Top; y < area.Bottom; y++)
            for (var x = area.Left; x < area.Right; x++)
            {
                if (!Take(x, y)) continue;
                var (left, top, right, bottom) = (x, y, x + 1, y + 1);
                while (open.TryPop(out var at))
                {
                    (left, top, right, bottom) = (Math.Min(left, at.X), Math.Min(top, at.Y), Math.Max(right, at.X + 1), Math.Max(bottom, at.Y + 1));
                    for (var ny = Math.Max(area.Top, at.Y - 1); ny < Math.Min(area.Bottom, at.Y + 2); ny++)
                        for (var nx = Math.Max(area.Left, at.X - 1); nx < Math.Min(area.Right, at.X + 2); nx++) Take(nx, ny);
                }
                boxes.Add(new(left, top, right - left, bottom - top));
            }

        // Boxes side by side can be packed sprites, so without a gap only an overlap joins them.
        var reach = gap == 0 ? 0 : gap + 1;
        // A joined box can reach another one, so it is compared with all of them again.
        var joined = new List<Box>();
        foreach (var found in boxes)
        {
            var box = found;
            while (joined.FindIndex(new Box(box.Left - reach, box.Top - reach, box.Width + 2 * reach, box.Height + 2 * reach).Overlaps) is >= 0 and var i)
            {
                var other = joined[i];
                joined.RemoveAt(i);
                var (left, top) = (Math.Min(box.Left, other.Left), Math.Min(box.Top, other.Top));
                box = new(left, top, Math.Max(box.Right, other.Right) - left, Math.Max(box.Bottom, other.Bottom) - top);
            }
            joined.Add(box);
        }
        boxes = joined;

        var ordered = new List<Box>();
        while (boxes.Count > 0)
        {
            // A row is everything beside its highest sprite.
            var first = boxes.MinBy(b => b.Top);
            var row = boxes.Where(b => b.Top < first.Bottom && b.Bottom > first.Top).OrderBy(b => b.Left).ToArray();
            ordered.AddRange(row);
            boxes = [.. boxes.Except(row)];
        }
        return ordered;

        bool Take(int x, int y)
        {
            ref var known = ref seen[(y - area.Top) * area.Width + x - area.Left];
            if (known || image.At(x, y)[3] == 0) return false;
            known = true;
            open.Push((x, y));
            return true;
        }
    }
}
