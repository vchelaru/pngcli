namespace PngCli;

/// <summary>A line with a thickness through points, straight between two of them and smooth through more.</summary>
static class Curve
{
    const int SamplesPerPixel = 4;

    /// <summary>The pixels it covers.</summary>
    public static HashSet<(int X, int Y)> Pixels((int X, int Y)[] points, int thickness)
    {
        var samples = Sample(points);
        var steps = samples.Zip(samples.Skip(1), (a, b) => (X: b.X - a.X, Y: b.Y - a.Y)).ToArray();
        // The same number of pixels in every column, or row, looks even as long as the line never gets steep in the other direction.
        const double rounding = 1e-6;
        if (steps.All(s => Math.Abs(s.Y) <= Math.Abs(s.X) + rounding)) return [.. Slices(samples, thickness)];
        if (steps.All(s => Math.Abs(s.X) <= Math.Abs(s.Y) + rounding)) return [.. Slices([.. samples.Select(s => (s.Y, s.X))], thickness).Select(p => (p.Y, p.X))];
        return thickness == 1 ? Thin(samples) : Thick(samples, thickness);
    }

    /// <summary>Points close together on a centripetal Catmull-Rom spline, which has no loops or bulges between points at uneven distances.</summary>
    static (double X, double Y)[] Sample((int X, int Y)[] points)
    {
        var samples = new List<(double X, double Y)>();
        // The line goes on past its ends as a reflection of the first and last piece.
        (double X, double Y)[] p = [(2.0 * points[0].X - points[1].X, 2.0 * points[0].Y - points[1].Y), .. points.Select(q => ((double)q.X, (double)q.Y)), (2.0 * points[^1].X - points[^2].X, 2.0 * points[^1].Y - points[^2].Y)];
        for (var i = 1; i < p.Length - 2; i++)
        {
            var (a, b, c, d) = (p[i - 1], p[i], p[i + 1], p[i + 2]);
            var (ta, tb) = (0.0, Gap(a, b));
            var tc = tb + Gap(b, c);
            var td = tc + Gap(c, d);
            var count = (int)Math.Ceiling(Distance(b, c) * SamplesPerPixel);
            for (var step = 0; step < count; step++)
            {
                var t = tb + (tc - tb) * step / count;
                var (ab, bc, cd) = (Mix(a, b, ta, tb, t), Mix(b, c, tb, tc, t), Mix(c, d, tc, td, t));
                samples.Add(Mix(Mix(ab, bc, ta, tc, t), Mix(bc, cd, tb, td, t), tb, tc, t));
            }
        }
        samples.Add(p[^2]);
        return [.. samples];

        static double Gap((double X, double Y) a, (double X, double Y) b) => Math.Sqrt(Distance(a, b));
        static (double, double) Mix((double X, double Y) a, (double X, double Y) b, double from, double to, double t) =>
            ((a.X * (to - t) + b.X * (t - from)) / (to - from), (a.Y * (to - t) + b.Y * (t - from)) / (to - from));
    }

    static double Distance((double X, double Y) a, (double X, double Y) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    // Halves always round the same way, whatever error the curve's own arithmetic adds.
    static int Round(double value) => (int)Math.Floor(Math.Round(value, 6) + 0.5);

    /// <summary>The first of a number of pixels centered on one; an even number has one more after it.</summary>
    static int Start(int center, int thickness) => center - (thickness - 1) / 2;

    /// <summary>In each column, as many pixels as the line is thick.</summary>
    static IEnumerable<(int X, int Y)> Slices((double X, double Y)[] samples, int thickness)
    {
        if (samples[0].X > samples[^1].X) samples = [.. samples.Reverse()];
        var next = 0;
        for (var x = Round(samples[0].X); x <= Round(samples[^1].X); x++)
        {
            while (next < samples.Length - 1 && samples[next].X < x) next++;
            var (after, before) = (samples[next], samples[Math.Max(next - 1, 0)]);
            var y = after.X <= x || after.X == before.X ? after.Y : before.Y + (after.Y - before.Y) * (x - before.X) / (after.X - before.X);
            for (var i = 0; i < thickness; i++) yield return (x, Start(Round(y), thickness) + i);
        }
    }

    /// <summary>One pixel wide, without the extra pixel in the corner of a step.</summary>
    static HashSet<(int X, int Y)> Thin((double X, double Y)[] samples)
    {
        var path = new List<(int X, int Y)>();
        foreach (var sample in samples)
        {
            var pixel = (X: Round(sample.X), Y: Round(sample.Y));
            if (path.Count > 0 && path[^1] == pixel) continue;
            if (path.Count > 1 && Math.Abs(path[^2].X - pixel.X) == 1 && Math.Abs(path[^2].Y - pixel.Y) == 1) path.RemoveAt(path.Count - 1);
            path.Add(pixel);
        }
        return [.. path];
    }

    /// <summary>Every pixel within half the thickness of the line, with ends cut straight across.</summary>
    static HashSet<(int X, int Y)> Thick((double X, double Y)[] samples, int thickness)
    {
        var (radius, shift) = (thickness / 2.0, thickness % 2 == 0 ? 0.5 : 0);
        var nearest = new Dictionary<(int X, int Y), (double Distance, int Sample)>();
        for (var i = 0; i < samples.Length; i++)
        {
            var center = (X: samples[i].X + shift, Y: samples[i].Y + shift);
            for (var y = (int)Math.Ceiling(center.Y - radius); y <= center.Y + radius; y++)
                for (var x = (int)Math.Ceiling(center.X - radius); x <= center.X + radius; x++)
                    if (Distance((x, y), center) is var distance && distance <= radius && (!nearest.TryGetValue((x, y), out var best) || distance < best.Distance)) nearest[(x, y)] = (distance, i);
        }
        return [.. nearest.Where(p => !(p.Value.Sample == 0 && IsPast(p.Key, samples[0], samples[1])) && !(p.Value.Sample == samples.Length - 1 && IsPast(p.Key, samples[^1], samples[^2]))).Select(p => p.Key)];

        bool IsPast((int X, int Y) pixel, (double X, double Y) end, (double X, double Y) inner) =>
            ((pixel.X - shift - end.X) * (end.X - inner.X) + (pixel.Y - shift - end.Y) * (end.Y - inner.Y)) / Distance(end, inner) > 0.5;
    }
}
