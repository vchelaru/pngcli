namespace PngCli;

/// <summary>A pixel of a frame that isn't as in the first frame. An empty color is 0.</summary>
record struct WrongPixel(int X, int Y, uint Is, uint Was);

/// <summary>Where a solid part is in a frame.</summary>
/// <param name="X">How far it is from its place in the first frame.</param>
/// <param name="Covered">What of it is behind something else. Without permission for that, only what isn't in the first frame, because a head may have an eye in front of it in every frame.</param>
/// <param name="Uncovered">What of it is behind something else in the first frame and not here.</param>
/// <param name="IsThere">Whether it was found at all. When not, X and Y are its place in the frame before.</param>
/// <param name="Copies">How many places in the picture look like it, itself included.</param>
/// <param name="Doubt">Whether what was found may be something else.</param>
record PartPlace(int X, int Y, WrongPixel[] Wrong, (int X, int Y)[] Covered, (int X, int Y)[] Uncovered, bool IsThere = true, int Copies = 1, Doubt Doubt = Doubt.None);

enum Doubt
{
    None,
    /// <summary>It is far from where it was, or something like it is still there.</summary>
    Far,
    /// <summary>Less than half of it can be seen.</summary>
    Hidden,
    /// <summary>Several places look like it, and it can be more than one of them.</summary>
    Which,
    /// <summary>Fewer places look like it than in the first frame, so that it or another one changed.</summary>
    Fewer,
}

/// <summary>A part of a drawing, such as a beak, that may move by whole pixels and has to look the same in every frame. All positions are on a canvas that every frame is on.</summary>
class SolidPart
{
    /// <summary>A part that isn't the same any more is only looked for this near to where it was; further away, something else could look more like it.</summary>
    const int Near = 16;
    /// <summary>Limits for a big part of one color, which fits nearly everywhere. The places nearest to where it was are looked at first.</summary>
    const int MostPlaces = 1000, MostCompared = 100_000_000, MostPaired = 64;

    public string Name { get; }
    public bool MayBeCovered { get; }
    /// <summary>Whether it is a layer of the first frame, and not a box in it.</summary>
    public bool IsLayer { get; }

    readonly WrongPixel[] pixels;
    /// <summary>The same pixels with the colors that the first frame shows there, with what is in front of the part.</summary>
    readonly WrongPixel[] shown;
    /// <summary>Which pixels of a layer have something in front of them in the first frame, counted as in that frame.</summary>
    HashSet<(int X, int Y)>? alwaysCovered;
    readonly Box bounds;
    /// <summary>The pixels around it in the first frame.</summary>
    readonly WrongPixel[] rim;
    /// <summary>Its colors that nothing next to it has in the first frame. Only of these is it clear that a new pixel next to it belongs to it.</summary>
    readonly HashSet<uint> own;

    (int X, int Y) last;
    /// <summary>Where else something looked the same in the first frame, such as a foot with the shape of the beak, and where each was last.</summary>
    readonly (int X, int Y)[] others;

    /// <summary>Whether those are all, and not only the nearest.</summary>
    readonly bool knowsCopies;

    /// <summary>How many places in the first frame look like it, itself included.</summary>
    public int Copies => others.Length + 1;

    /// <summary>Colors in which it can't be seen in a picture whether the part grew.</summary>
    public uint[] SharedColors => [.. shown.Select(p => p.Was).Distinct().Where(c => !own.Contains(c))];

    public int LargestSide => Math.Max(bounds.Width, bounds.Height);

    /// <param name="part">Only the part, where it is in the first frame.</param>
    /// <param name="first">All of the first frame.</param>
    public SolidPart(string name, bool mayBeCovered, bool isLayer, Image part, Image first)
    {
        (Name, MayBeCovered, IsLayer) = (name, mayBeCovered, isLayer);
        (var colors, var all) = (part.Colors(), first.Colors());
        pixels = [.. Enumerable.Range(0, colors.Length).Where(i => colors[i] != 0).Select(i => new WrongPixel(i % part.Width, i / part.Width, 0, colors[i]))];
        shown = [.. pixels.Select(p => p with { Was = At(all, first, p.X, p.Y) })];
        bounds = part.Visible(part.Whole)!.Value;
        var inside = pixels.Select(p => (p.X, p.Y)).ToHashSet();
        rim = [.. pixels.SelectMany(p => from y in new[] { -1, 0, 1 } from x in new[] { -1, 0, 1 } select (X: p.X + x, Y: p.Y + y)).Distinct().Where(p => !inside.Contains(p))
            .Select(p => new WrongPixel(p.X, p.Y, 0, At(all, first, p.X, p.Y)))];
        own = [.. shown.Select(p => p.Was).Except(rim.Select(p => p.Was))];
        (var same, knowsCopies) = Same(all, first);
        others = [.. same.Where(p => p != (0, 0))];
    }

    /// <summary>Its pixels as they were in the first frame, at a place.</summary>
    public IEnumerable<(int X, int Y, uint Color)> At(PartPlace place) => pixels.Select(p => (p.X + place.X, p.Y + place.Y, p.Was));

    static uint At(uint[] colors, Image image, int x, int y) => image.Whole.Holds(x, y) ? colors[y * image.Width + x] : 0;

    /// <summary>Finds the part in the next frame.</summary>
    /// <param name="layer">Only the part as the frame has it, when that is known.</param>
    /// <param name="front">What the frame has in front of that layer.</param>
    public PartPlace Find(Image frame, Image? layer, Image? front)
    {
        var place = layer != null ? InLayer(layer, front!) : InPicture(frame);
        if (place.IsThere) last = (place.X, place.Y);
        return place;
    }

    PartPlace InLayer(Image layer, Image front)
    {
        if (layer.Visible(layer.Whole) is not { } seen) return Missing;
        var (colors, visible) = (layer.Colors(), 0);
        foreach (var color in colors) if (color != 0) visible++;
        var place = (X: seen.Left - bounds.Left, Y: seen.Top - bounds.Top);
        var isSame = visible == pixels.Length && pixels.All(p => At(colors, layer, p.X + place.X, p.Y + place.Y) == p.Was);
        if (!isSame) place = Nearest(colors, layer, pixels, (x, y) => visible - pixels.Count(p => At(colors, layer, p.X + x, p.Y + y) != 0), []);
        var inside = pixels.Select(p => (p.X + place.X, p.Y + place.Y)).ToHashSet();
        var wrong = Changed(colors, layer, pixels, place).Concat(Enumerable.Range(0, colors.Length).Select(i => new WrongPixel(i % layer.Width, i / layer.Width, colors[i], 0)).Where(p => p.Is != 0 && !inside.Contains((p.X, p.Y)))).ToArray();
        var over = front.Colors();
        var covered = inside.Where(p => At(over, front, p.Item1, p.Item2) != 0).ToArray();
        alwaysCovered ??= [.. covered];
        if (MayBeCovered) return new(place.X, place.Y, wrong, covered, []);
        var always = alwaysCovered.Select(p => (p.X + place.X, p.Y + place.Y)).ToArray();
        return new(place.X, place.Y, wrong, [.. covered.Except(always)], [.. always.Except(covered)]);
    }

    PartPlace InPicture(Image frame)
    {
        var colors = frame.Colors();
        var (same, isAll) = Same(colors, frame);
        if (Pair(same, isAll) is var (place, doubt)) return new(place.X, place.Y, [], [], [], Copies: same.Length, Doubt: doubt == Doubt.None && IsFar(colors, frame, place, same) ? Doubt.Far : doubt);

        place = Nearest(colors, frame, shown, (x, y) => rim.Count(p => IsNew(colors, frame, p, x, y)), [.. same]);
        var changed = Changed(colors, frame, shown, place).ToArray();
        // Where less than half of it is, it can be anything.
        if (changed.Length * 2 > shown.Length)
        {
            if (changed.Any(p => p.Is == 0))
            {
                place = last;
                changed = [.. Changed(colors, frame, shown, place)];
            }
            return MayBeCovered && changed.All(p => p.Is != 0) ? new(place.X, place.Y, [], [.. changed.Select(p => (p.X, p.Y))], [], Copies: same.Length, Doubt: Doubt.Hidden) : Missing with { Copies = same.Length };
        }
        var grown = rim.Where(p => IsNew(colors, frame, p, place.X, place.Y)).Select(p => new WrongPixel(p.X + place.X, p.Y + place.Y, At(colors, frame, p.X + place.X, p.Y + place.Y), p.Was));
        var covered = changed.Where(p => MayBeCovered && p.Is != 0).ToArray();
        return new(place.X, place.Y, [.. changed.Except(covered), .. grown], [.. covered.Select(p => (p.X, p.Y))], [], Copies: same.Length, Doubt: same.Length >= Copies || Copies == 1 ? Doubt.None : MayBeCovered ? Doubt.Which : Doubt.Fewer);
    }

    /// <summary>Which of the places that look like the part is the part, or null when all of them are something else.</summary>
    /// <param name="isAll">Whether these are all there are.</param>
    ((int X, int Y) Place, Doubt Doubt)? Pair((int X, int Y)[] same, bool isAll)
    {
        if (same.Length == 0) return null;
        // The first is the nearest.
        isAll &= knowsCopies;
        if (!isAll || Math.Max(same.Length, Copies) > MostPaired) return (same[0], isAll && same.Length < Copies && !MayBeCovered ? Doubt.Fewer : Doubt.Which);
        (int X, int Y)[] before = [last, .. others];
        var (after, sum) = Pairing.Find(before, same);
        for (var i = 1; i < before.Length; i++) if (after[i] >= 0) others[i - 1] = same[after[i]];
        if (after[0] < 0) return null;
        var place = same[after[0]];
        if (same.Length < Copies) return (place, MayBeCovered ? Doubt.Which : Doubt.Fewer);
        var isUnclear = same.Length > 1 && Pairing.Find(before, same, (0, after[0])).Sum is var other
            && (other == sum || (same.Length > Copies && other - sum <= 3 * Square(place, last)));
        return (place, isUnclear ? Doubt.Which : Doubt.None);
    }

    static long Square((int X, int Y) a, (int X, int Y) b) => (long)(a.X - b.X) * (a.X - b.X) + (long)(a.Y - b.Y) * (a.Y - b.Y);

    /// <summary>Whether it moved so far that it may be something else, or left something at its old place that looks like half of it or more.</summary>
    bool IsFar(uint[] colors, Image frame, (int X, int Y) place, (int X, int Y)[] same)
    {
        var far = Distance(place, last);
        if (far > Math.Max(4, LargestSide)) return true;
        var reach = Math.Min(far - 1, Near);
        for (var y = last.Y - reach; y <= last.Y + reach; y++)
            for (var x = last.X - reach; x <= last.X + reach; x++)
            {
                if (Distance((x, y), last) > reach || same.Any(s => Math.Abs(s.X - x) < bounds.Width && Math.Abs(s.Y - y) < bounds.Height)) continue;
                var different = 0;
                foreach (var p in shown) if (At(colors, frame, p.X + x, p.Y + y) != p.Was && ++different * 2 > shown.Length) break;
                if (different * 2 <= shown.Length) return true;
            }
        return false;
    }

    bool IsNew(uint[] colors, Image frame, WrongPixel p, int x, int y) => At(colors, frame, p.X + x, p.Y + y) is var color && color != p.Was && own.Contains(color);

    /// <summary>The places where a picture looks like the part, the nearest to where it was first, and whether those are all.</summary>
    ((int X, int Y)[] Places, bool IsAll) Same(uint[] colors, Image frame)
    {
        var (same, compared) = (new List<(int X, int Y)>(), 0);
        foreach (var (x, y) in Outward(-bounds.Left, -bounds.Top, frame.Width - bounds.Right, frame.Height - bounds.Bottom))
        {
            if (IsSame(x, y)) same.Add((x, y));
            if (same.Count == MostPlaces || compared > MostCompared) return ([.. same], false);
        }
        return ([.. same], true);

        bool IsSame(int x, int y)
        {
            // The first pixel rules out most places.
            if (At(colors, frame, shown[0].X + x, shown[0].Y + y) != shown[0].Was) return false;
            foreach (var p in rim) if (IsNew(colors, frame, p, x, y)) return false;
            foreach (var p in shown)
            {
                compared++;
                if (At(colors, frame, p.X + x, p.Y + y) != p.Was) return false;
            }
            return true;
        }
    }

    /// <summary>Every place in these limits, the nearest to where it was first.</summary>
    IEnumerable<(int X, int Y)> Outward(int left, int top, int right, int bottom)
    {
        var most = Math.Max(Math.Abs(left - last.X), Math.Abs(right - last.X)) + Math.Max(Math.Abs(top - last.Y), Math.Abs(bottom - last.Y));
        for (var distance = 0; distance <= most; distance++)
            for (var y = Math.Max(top, last.Y - distance); y <= Math.Min(bottom, last.Y + distance); y++)
            {
                var x = distance - Math.Abs(y - last.Y);
                if (last.X - x >= left && last.X - x <= right) yield return (last.X - x, y);
                if (x != 0 && last.X + x >= left && last.X + x <= right) yield return (last.X + x, y);
            }
    }

    PartPlace Missing => new(last.X, last.Y, [], [], [], IsThere: false);

    static IEnumerable<WrongPixel> Changed(uint[] colors, Image image, WrongPixel[] part, (int X, int Y) place) =>
        part.Select(p => new WrongPixel(p.X + place.X, p.Y + place.Y, At(colors, image, p.X + place.X, p.Y + place.Y), p.Was)).Where(p => p.Is != p.Was);

    /// <summary>The place with the fewest differences, and of those the one nearest to where it was.</summary>
    /// <param name="grown">How many pixels it has too many at a place.</param>
    /// <param name="taken">Places of something else.</param>
    (int X, int Y) Nearest(uint[] colors, Image image, WrongPixel[] part, Func<int, int, int> grown, HashSet<(int X, int Y)> taken)
    {
        var (best, least) = (last, int.MaxValue);
        var range = Enumerable.Range(-Near, 2 * Near + 1).ToArray();
        foreach (var (x, y) in range.SelectMany(y => range.Select(x => (X: last.X + x, Y: last.Y + y))).Where(p => !taken.Contains(p)).OrderBy(p => Distance(p, last)))
        {
            var different = 0;
            foreach (var p in part)
                if (At(colors, image, p.X + x, p.Y + y) != p.Was && ++different >= least) break;
            if (different < least && different + grown(x, y) is var all && all < least) (best, least) = ((x, y), all);
        }
        return best;
    }

    public static int Distance((int X, int Y) a, (int X, int Y) b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y);
}
