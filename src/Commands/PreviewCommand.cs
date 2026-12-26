using System.Globalization;

namespace PngCli.Commands;

static class PreviewCommand
{
    /// <summary>Longest side of a picture. A bigger one gets shrunk when it is looked at, and pixels blur or vanish.</summary>
    const int MaxSide = 2000;
    const int DefaultZoom = 10, TextScale = 2, TitleHeight = (PixelFont.Height + 3) * TextScale, Gap = 16;

    /// <param name="Box">The part of the image to show.</param>
    /// <param name="X">Where the left edge of that part goes.</param>
    record Layer(string File, Image Image, Box Box, int X, int Y);

    record View(string Title, Layer[] Layers);

    public static string Run(string[] argv)
    {
        var args = new Arguments("preview", argv, 1, "zoom", repeatable: "view");
        var views = args.All("view").Select(ParseView).ToArray();
        if (views.Length == 0) throw new CliError("nothing to show; give at least one --view \"<title>=<image>\"");
        var layers = views.SelectMany(v => v.Layers).ToArray();
        var output = args.Positional[0];
        Image.CheckOutput(output, [.. layers.Select(l => l.File)]);

        // Every view shows the same area, so the same pixel is at the same place in each.
        var (left, top) = (layers.Min(l => l.X), layers.Min(l => l.Y));
        var (width, height) = (layers.Max(l => (long)l.X + l.Box.Width) - left, layers.Max(l => (long)l.Y + l.Box.Height) - top);
        var zoom = args.Get("zoom") is { } text
            ? int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var given) && given > 0 ? given : throw new CliError($"--zoom must be a whole number above 0: {text}")
            : Enumerable.Range(1, DefaultZoom).LastOrDefault(z => Layout(z) is var l && Math.Max(l.Width, l.Height) <= MaxSide, 1);
        var (columns, sheetWidth, sheetHeight) = Layout(zoom);
        if (Math.Max(sheetWidth, sheetHeight) > MaxSide)
            throw new CliError($"the picture would be {sheetWidth}x{sheetHeight} at zoom {zoom}, over the limit of {MaxSide}x{MaxSide}; " +
                $"each view is {width}x{height} pixels, so show a smaller box, fewer views{(zoom > 1 ? " or a smaller --zoom" : "")}");

        var sheet = new Sheet((int)sheetWidth, (int)sheetHeight);
        for (var i = 0; i < views.Length; i++)
        {
            var viewLeft = Gap + i % columns * ((int)CellWidth(zoom) + Gap);
            var viewTop = Gap + i / columns * (TitleHeight + (int)height * zoom + Gap);
            sheet.Write(views[i].Title, viewLeft, viewTop, TextScale);
            viewTop += TitleHeight;
            sheet.Checkerboard(viewLeft, viewTop, (int)width * zoom, (int)height * zoom);
            foreach (var layer in views[i].Layers)
                for (var y = 0; y < layer.Box.Height; y++)
                    for (var x = 0; x < layer.Box.Width; x++)
                        sheet.Blend(viewLeft + (layer.X - left + x) * zoom, viewTop + (layer.Y - top + y) * zoom, zoom, layer.Image.At(layer.Box.Left + x, layer.Box.Top + y));
        }
        sheet.Image.Write(output);
        return $$"""{"width":{{sheetWidth}},"height":{{sheetHeight}},"zoom":{{zoom}},"area":"{{left}},{{top}},{{width}},{{height}}"}""";

        long CellWidth(int z) => Math.Max(width * z, views.Max(v => PixelFont.Width(v.Title)) * TextScale);
        (int Columns, long Width, long Height) Layout(int z) => Sheet.Arrange(views.Length, CellWidth(z), TitleHeight + height * z, Gap);
    }

    static View ParseView(string text)
    {
        var equals = text.IndexOf('=');
        var title = equals < 0 ? "" : text[..equals].Trim();
        if (title == "") throw new CliError($"expected --view \"<title>=<image>\": {text}");
        return new(title, [.. text[(equals + 1)..].Split(" + ").Select(l => ParseLayer(l.Trim()))]);
    }

    /// <summary>A file, then the box of it to show as ":x,y,w,h" and where it goes as "@x,y", both optional.</summary>
    static Layer ParseLayer(string text)
    {
        var end = new[] { ".png", Sprite.Extension, SpriteSheet.Extension }.Max(e => text.LastIndexOf(e, StringComparison.OrdinalIgnoreCase) is >= 0 and var i ? i + e.Length : -1);
        if (end < 0) throw new CliError($"expected a .png, {Sprite.Extension} or {SpriteSheet.Extension} file: \"{text}\"");
        var (file, rest) = (text[..end], text[end..]);

        var (x, y) = (0, 0);
        if (rest.IndexOf('@') is >= 0 and var at) ((x, y), rest) = (Box.ParsePoint(rest[(at + 1)..]), rest[..at]);
        Box? part = rest == "" ? null : rest[0] == ':' ? Box.Parse(rest[1..]) : throw new CliError($"expected {file}:x,y,w,h@x,y, with the box and the position optional, and \" + \" before another image: {text}");
        var image = Image.Read(file);
        var box = part ?? image.Whole;
        box.CheckInside(image, file);
        return new(file, image, box, x, y);
    }
}
