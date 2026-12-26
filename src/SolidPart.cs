namespace PngCli;

/// <summary>A pixel of a frame that isn't as in the first frame. An empty color is 0.</summary>
record struct WrongPixel(int X, int Y, uint Is, uint Was);

/// <summary>Where a solid part is in a frame.</summary>
/// <param name="X">How far it is from its place in the first frame.</param>
/// <param name="Covered">What of it is behind something else. Without permission for that, only what isn't in the first frame, because a head may have an eye in front of it in every frame.</param>
/// <param name="Uncovered">What of it is behind something else in the first frame and not here.</param>
/// <param name="IsThere">Whether anything of it is visible. When not, X and Y are its place in the frame before.</param>
record PartPlace(int X, int Y, WrongPixel[] Wrong, (int X, int Y)[] Covered, (int X, int Y)[] Uncovered, bool IsThere = true);

/// <summary>A layer, such as a beak, that may move by whole pixels and has to look the same in every frame. All positions are on a canvas that every frame is on.</summary>
class SolidPart
{
    /// <summary>How far from where it was a layer that changed is compared, to find the place with the fewest differences.</summary>
    const int Near = 16;

    public string Name { get; }
    public bool MayBeCovered { get; }

    readonly WrongPixel[] pixels;
    /// <summary>Which pixels have something in front of them in the first frame, counted as in that frame.</summary>
    HashSet<(int X, int Y)>? alwaysCovered;
    readonly Box bounds;
    (int X, int Y) last;

    /// <param name="layer">Only the layer, where it is in the first frame.</param>
    public SolidPart(string name, bool mayBeCovered, Image layer)
    {
        (Name, MayBeCovered) = (name, mayBeCovered);
        var colors = layer.Colors();
        pixels = [.. Enumerable.Range(0, colors.Length).Where(i => colors[i] != 0).Select(i => new WrongPixel(i % layer.Width, i / layer.Width, 0, colors[i]))];
        bounds = layer.Visible(layer.Whole)!.Value;
    }

    /// <summary>Its pixels as they were in the first frame, at a place.</summary>
    public IEnumerable<(int X, int Y, uint Color)> At(PartPlace place) => pixels.Select(p => (p.X + place.X, p.Y + place.Y, p.Was));

    static uint At(uint[] colors, Image image, int x, int y) => image.Whole.Holds(x, y) ? colors[y * image.Width + x] : 0;

    /// <summary>Compares the layer in the next frame.</summary>
    /// <param name="layer">Only the layer, as the frame has it.</param>
    /// <param name="front">What the frame has in front of it.</param>
    public PartPlace Find(Image layer, Image front)
    {
        if (layer.Visible(layer.Whole) is not { } seen) return new(last.X, last.Y, [], [], [], IsThere: false);
        var colors = layer.Colors();
        var visible = colors.Count(c => c != 0);
        var place = (X: seen.Left - bounds.Left, Y: seen.Top - bounds.Top);
        if (visible != pixels.Length || pixels.Any(p => At(colors, layer, p.X + place.X, p.Y + place.Y) != p.Was)) place = Nearest(colors, layer, visible);
        last = place;

        var inside = pixels.Select(p => (p.X + place.X, p.Y + place.Y)).ToHashSet();
        WrongPixel[] wrong =
        [
            .. pixels.Select(p => new WrongPixel(p.X + place.X, p.Y + place.Y, At(colors, layer, p.X + place.X, p.Y + place.Y), p.Was)).Where(p => p.Is != p.Was),
            .. Enumerable.Range(0, colors.Length).Select(i => new WrongPixel(i % layer.Width, i / layer.Width, colors[i], 0)).Where(p => p.Is != 0 && !inside.Contains((p.X, p.Y))),
        ];
        var over = front.Colors();
        var covered = inside.Where(p => At(over, front, p.Item1, p.Item2) != 0).ToArray();
        alwaysCovered ??= [.. covered];
        if (MayBeCovered) return new(place.X, place.Y, wrong, covered, []);
        var always = alwaysCovered.Select(p => (p.X + place.X, p.Y + place.Y)).ToArray();
        return new(place.X, place.Y, wrong, [.. covered.Except(always)], [.. always.Except(covered)]);
    }

    /// <summary>The place with the fewest differences, and of those the one nearest to where it was.</summary>
    /// <param name="visible">How many pixels the layer has.</param>
    (int X, int Y) Nearest(uint[] colors, Image layer, int visible)
    {
        var (best, least) = (last, int.MaxValue);
        var range = Enumerable.Range(-Near, 2 * Near + 1).ToArray();
        foreach (var (x, y) in range.SelectMany(y => range.Select(x => (X: last.X + x, Y: last.Y + y))).OrderBy(p => Math.Abs(p.X - last.X) + Math.Abs(p.Y - last.Y)))
        {
            var different = 0;
            foreach (var p in pixels)
                if (At(colors, layer, p.X + x, p.Y + y) != p.Was && ++different >= least) break;
            if (different < least && different + visible - pixels.Count(p => At(colors, layer, p.X + x, p.Y + y) != 0) is var all && all < least) (best, least) = ((x, y), all);
        }
        return best;
    }
}
