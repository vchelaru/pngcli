namespace PngCli;

/// <summary>Finds the separate sprites in a picture.</summary>
static class Islands
{
    /// <summary>The boxes around visible pixels that touch, or have no more than a gap of transparent pixels between their boxes, row by row. No two overlap.</summary>
    public static List<Box> Find(Image image, Box area, int gap) => InRows(Join([.. Region.Find(image, area, c => (c & 0xFF) != 0).Select(r => r.Box)], gap));

    /// <summary>Makes one box of those that overlap, or have no more than a gap between them, until no two do.</summary>
    public static List<Box> Join(List<Box> boxes, int gap)
    {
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
        return joined;
    }

    /// <summary>From left to right in rows, the highest row first.</summary>
    public static List<Box> InRows(IEnumerable<Box> found)
    {
        var boxes = found.ToList();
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
    }
}
