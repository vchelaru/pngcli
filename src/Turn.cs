namespace PngCli;

/// <summary>How the game turns a frame of an animation: rows and columns are swapped first, then left and right, then top and bottom.</summary>
readonly record struct Turn(bool Horizontal, bool Vertical, bool Diagonal)
{
    public bool IsNone => this == default;

    /// <summary>What titles say about it.</summary>
    public string Title => Diagonal ? "turned" : string.Join(", ", new[] { Horizontal ? "mirrored" : "", Vertical ? "upside down" : "" }.Where(t => t != ""));

    /// <param name="box">A place on the sheet's picture of something this wide and high.</param>
    /// <returns>Where that place is as the game shows it.</returns>
    public Box ToGame(Box box, int width, int height)
    {
        if (Diagonal) (box, width, height) = (Swapped(box), height, width);
        if (Horizontal) box = box with { Left = width - box.Right };
        return Vertical ? box with { Top = height - box.Bottom } : box;
    }

    /// <param name="box">A place as the game shows it, where the whole is this wide and high.</param>
    public Box ToSheet(Box box, int width, int height)
    {
        if (Vertical) box = box with { Top = height - box.Bottom };
        if (Horizontal) box = box with { Left = width - box.Right };
        return Diagonal ? Swapped(box) : box;
    }

    public Image ToGame(Image image)
    {
        var turn = this;
        var (width, height) = Diagonal ? (image.Height, image.Width) : (image.Width, image.Height);
        return IsNone ? image : image.Mapped(width, height, (x, y) => turn.ToSheet(new(x, y, 1, 1), width, height) is var from ? (from.Left, from.Top) : default);
    }

    public Image ToSheet(Image image)
    {
        var turn = this;
        var (width, height) = Diagonal ? (image.Height, image.Width) : (image.Width, image.Height);
        return IsNone ? image : image.Mapped(width, height, (x, y) => turn.ToGame(new(x, y, 1, 1), width, height) is var from ? (from.Left, from.Top) : default);
    }

    static Box Swapped(Box box) => new(box.Top, box.Left, box.Height, box.Width);
}
