namespace PngCli;

/// <summary>Turns the pixels of a part into a simpler shape around all of them.</summary>
static class Outline
{
    public const string LeftRight = "left-right", TopBottom = "top-bottom";

    /// <summary>The pixels and their mirror image, about the axis where most of them already have a counterpart.</summary>
    public static HashSet<(int X, int Y)> Symmetrical(HashSet<(int X, int Y)> pixels, string sides)
    {
        if (sides == TopBottom) return [.. Symmetrical([.. pixels.Select(p => (p.Y, p.X))], LeftRight).Select(p => (p.Y, p.X))];
        // Twice the position of the axis, because it can be between two pixels.
        var (least, most) = (pixels.Min(p => p.X), pixels.Max(p => p.X));
        var reach = (most - least) / 2;
        var axis = Enumerable.Range(least + most - reach, 2 * reach + 1).OrderBy(a => Math.Abs(a - least - most)).MaxBy(a => pixels.Count(p => pixels.Contains((a - p.X, p.Y))));
        return [.. pixels, .. pixels.Select(p => (axis - p.X, p.Y))];
    }

    /// <summary>The pixels and all between them, in an outline that bulges evenly from one outermost pixel to the next.</summary>
    /// <param name="percent">100 is the smallest circle around them. The lower, the bigger the circles that the outline is made of, up to nearly straight lines.</param>
    public static HashSet<(int X, int Y)> Round(HashSet<(int X, int Y)> pixels, int percent)
    {
        var rows = pixels.GroupBy(p => p.Y).Select(r => (Y: r.Key, Left: r.Min(p => p.X), Right: r.Max(p => p.X))).ToArray();
        (double X, double Y)[] ends = [.. rows.SelectMany(r => new[] { ((double)r.Left, (double)r.Y), (r.Right, r.Y) }).Distinct()];
        var (center, least) = Circle(ends);
        var radius = least * 100 / percent + 1e-3;

        // The shape is what all circles of that radius around the pixels have in common. Their centers furthest from the middle decide it.
        const int directions = 1440;
        var centers = Enumerable.Range(0, directions).Select(i => Math.SinCos(i * 2 * Math.PI / directions)).Select(d =>
        {
            var distance = ends.Min(p =>
            {
                var (x, y) = (center.X - p.X, center.Y - p.Y);
                var along = x * d.Cos + y * d.Sin;
                return -along + Math.Sqrt(Math.Max(0, along * along - x * x - y * y + radius * radius));
            });
            return (X: center.X + d.Cos * distance, Y: center.Y + d.Sin * distance);
        }).ToArray();

        // A pixel belongs to a circle that covers a good part of it; without this the ends of a circle are single pixels.
        radius += 0.3;
        var round = new HashSet<(int X, int Y)>();
        for (var y = (int)Math.Floor(center.Y - radius); y <= center.Y + radius; y++)
        {
            var (left, right) = (double.MinValue, double.MaxValue);
            foreach (var c in centers)
            {
                var half = Math.Sqrt(radius * radius - (y - c.Y) * (y - c.Y));
                // Not a number when the row is outside this circle.
                (left, right) = double.IsNaN(half) ? (0, -1) : (Math.Max(left, c.X - half), Math.Min(right, c.X + half));
                if (left > right) break;
            }
            for (var x = (int)Math.Ceiling(left - 1e-6); x <= right + 1e-6; x++) round.Add((x, y));
        }
        return round;
    }

    /// <summary>The smallest circle around some points.</summary>
    static ((double X, double Y) Center, double Radius) Circle((double X, double Y)[] points)
    {
        // Welzl's algorithm: a point outside the circle so far is on the edge of the next one. A fixed order keeps the result the same each time.
        new Random(0).Shuffle(points);
        var circle = (Center: points[0], Radius: 0.0);
        for (var i = 1; i < points.Length; i++)
        {
            if (Holds(points[i])) continue;
            circle = (points[i], 0);
            for (var j = 0; j < i; j++)
            {
                if (Holds(points[j])) continue;
                circle = Between(points[i], points[j]);
                for (var k = 0; k < j; k++)
                    if (!Holds(points[k])) circle = Through(points[i], points[j], points[k]);
            }
        }
        return circle;

        bool Holds((double X, double Y) p) => Distance(p, circle.Center) <= circle.Radius + 1e-9;
        static double Distance((double X, double Y) a, (double X, double Y) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));
        static ((double, double), double) Between((double X, double Y) a, (double X, double Y) b) => (((a.X + b.X) / 2, (a.Y + b.Y) / 2), Distance(a, b) / 2);
        static ((double, double), double) Through((double X, double Y) a, (double X, double Y) b, (double X, double Y) c)
        {
            var (bx, by, cx, cy) = (b.X - a.X, b.Y - a.Y, c.X - a.X, c.Y - a.Y);
            var (d, bb, cc) = (2 * (bx * cy - by * cx), bx * bx + by * by, cx * cx + cy * cy);
            var center = (X: a.X + (cy * bb - by * cc) / d, Y: a.Y + (bx * cc - cx * bb) / d);
            return (center, Distance(center, a));
        }
    }
}
