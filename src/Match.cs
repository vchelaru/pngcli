namespace PngCli;

/// <summary>Finds where the art under and around a part went from one frame to another.</summary>
/// <param name="X">How far the art moved.</param>
/// <param name="Same">The share of that art that looks the same after the move, from 0 to 1.</param>
readonly record struct Match(int X, int Y, double Same)
{
    /// <summary>How far to look for the art.</summary>
    const int Reach = 12;
    /// <summary>The art this close to the part decides the move, because the rest can move on its own.</summary>
    const int Near = 3;
    /// <summary>The sum of the differences of two colors' channels up to which they look the same.</summary>
    const int Tolerance = 24;

    /// <param name="part">Where the part is in the first frame. It can stick out.</param>
    public static Match Find(Picture first, Box part, Picture second)
    {
        var margin = Near;
        // A halo floats further above the head.
        while (Compare(first, first, Grow(part, margin), 0, 0) == 0 && margin < first.Box.Width + first.Box.Height) margin *= 2;
        var near = Grow(part, margin);
        var (wider, higher) = (second.Box.Width - first.Box.Width, second.Box.Height - first.Box.Height);
        // Of equal matches the smallest move wins.
        var best = (from y in Range(higher) from x in Range(wider) orderby Math.Abs(x) + Math.Abs(y) select new Match(x, y, Compare(first, second, near, x, y)))
            .MaxBy(m => m.Same);
        // Another direction often has nearly the same art next to a hat, and shows a step further away, such as in the face.
        var wide = Compare(first, second, Grow(part, Math.Max(margin, Math.Max(part.Width, part.Height) / 2)), best.X, best.Y);
        return best with { Same = Math.Min(best.Same, wide) };

        static IEnumerable<int> Range(int bigger) => Enumerable.Range(Math.Min(0, bigger) - Reach, Math.Abs(bigger) + 2 * Reach + 1);
        static Box Grow(Box box, int by) => new(box.Left - by, box.Top - by, box.Width + 2 * by, box.Height + 2 * by);
    }

    /// <summary>Of the pixels in an area that are visible in either frame, the share that looks the same in both.</summary>
    static double Compare(Picture first, Picture second, Box area, int moveX, int moveY)
    {
        var (visible, same) = (0, 0);
        for (var y = area.Top; y < area.Bottom; y++)
            for (var x = area.Left; x < area.Right; x++)
            {
                var a = At(first, x, y);
                var b = At(second, x + moveX, y + moveY);
                if (a[3] == 0 && b[3] == 0) continue;
                visible++;
                if (Math.Abs(a[0] - b[0]) + Math.Abs(a[1] - b[1]) + Math.Abs(a[2] - b[2]) + Math.Abs(a[3] - b[3]) <= Tolerance) same++;
            }
        return visible == 0 ? 0 : (double)same / visible;
    }

    static ReadOnlySpan<byte> Nothing => [0, 0, 0, 0];

    static ReadOnlySpan<byte> At(Picture picture, int x, int y) =>
        x < 0 || y < 0 || x >= picture.Box.Width || y >= picture.Box.Height ? Nothing : picture.Image.At(picture.Box.Left + x, picture.Box.Top + y);
}
