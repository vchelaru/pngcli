namespace PngCli;

/// <summary>The characters of one layer at their positions in the sprite, with room around the sprite to draw past its edges.</summary>
/// <param name="sprite">The sprite with its layers, which can start left of it or above.</param>
class LayerPixels(Box sprite, int margin)
{
    readonly char[] characters = NewCharacters(sprite.Width, sprite.Height, margin);

    /// <summary>Everything in it, room around the sprite included.</summary>
    public Box Area { get; } = new(sprite.Left - margin, sprite.Top - margin, sprite.Width + 2 * margin, sprite.Height + 2 * margin);

    static char[] NewCharacters(int width, int height, int margin)
    {
        var characters = new char[checked((width + 2 * margin) * (height + 2 * margin))];
        Array.Fill(characters, Grid.Transparent);
        return characters;
    }

    /// <summary>Everything outside is transparent.</summary>
    public char this[int x, int y]
    {
        get => Area.Holds(x, y) ? characters[(y - Area.Top) * Area.Width + x - Area.Left] : Grid.Transparent;
        set => characters[(y - Area.Top) * Area.Width + x - Area.Left] = value;
    }

    public bool IsVisible(int x, int y) => this[x, y] != Grid.Transparent;

    /// <summary>Whether a pixel is visible and so are the four next to it. Any other visible pixel is on the outline.</summary>
    public bool IsInside(int x, int y) => IsVisible(x, y) && IsVisible(x - 1, y) && IsVisible(x + 1, y) && IsVisible(x, y - 1) && IsVisible(x, y + 1);

    /// <summary>The smallest box around the pixels of an area that meet a condition, or null when none does.</summary>
    public static Box? Bounds(Box area, Func<int, int, bool> condition)
    {
        var (left, top, right, bottom) = (int.MaxValue, 0, int.MinValue, 0);
        for (var y = area.Top; y < area.Bottom; y++)
            for (var x = area.Left; x < area.Right; x++)
            {
                if (!condition(x, y)) continue;
                if (left == int.MaxValue) top = y;
                (left, right, bottom) = (Math.Min(left, x), Math.Max(right, x + 1), y + 1);
            }
        return left < right ? new(left, top, right - left, bottom - top) : null;
    }

    public Box? Visible(Box area) => Bounds(area, IsVisible);
}
