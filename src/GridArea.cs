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
