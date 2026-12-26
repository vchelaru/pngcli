using System.Globalization;

namespace PngCli.Commands;

static class PreviewCommand
{
    /// <summary>Longest side of a picture. A bigger one gets shrunk when it is looked at, and pixels blur or vanish.</summary>
    const int MaxSide = 2000;
    const int DefaultZoom = 10, TextScale = 2, TitleHeight = (PixelFont.Height + 1) * TextScale, Gap = 16;

    /// <param name="X">Where the left edge of the picture's box goes.</param>
    public record Layer(Picture Picture, int X, int Y)
    {
        public Box Box => Picture.Box;
    }

    public record View(string Title, Layer[] Layers);

    public static string Run(string[] argv)
    {
        var args = new Arguments("preview", argv, 1, "zoom", repeatable: "view frames", output: 0);
        var files = new ReadFiles();
        var views = args.All("view").Select(v => ParseView(v, files)).ToArray();
        var frames = args.All("frames").SelectMany(f => FrameViews(f, files)).ToArray();
        if (views.Length > 0 && frames.Length > 0) throw new CliError("give --view or --frames, not both");
        if (frames.Length > 0) views = frames;
        if (views.Length == 0) throw new CliError("nothing to show; give at least one --view \"<title>=<image>\", or --frames");
        var output = args.Positional[0];
        Image.CheckOutput(output, [.. views.SelectMany(v => v.Layers).Select(l => l.Picture.File)]);
        return Write(output, views, args.Get("zoom"), pairs: args.All("frames").Any(FrameList.IsFrameList));
    }

    /// <param name="zoomText">The value of --zoom, or null for the most that fits.</param>
    /// <param name="pairs">Whether every two views belong together and have to stay side by side.</param>
    public static string Write(string output, View[] views, string? zoomText, bool pairs = false)
    {
        var layers = views.SelectMany(v => v.Layers).ToArray();

        // Every view shows the same area, so the same pixel is at the same place in each.
        var (left, top) = (layers.Min(l => l.X), layers.Min(l => l.Y));
        var (width, height) = (layers.Max(l => (long)l.X + l.Box.Width) - left, layers.Max(l => (long)l.Y + l.Box.Height) - top);
        var zoom = zoomText is { } text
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
                        sheet.Blend(viewLeft + (layer.X - left + x) * zoom, viewTop + (layer.Y - top + y) * zoom, zoom, layer.Picture.Image.At(layer.Box.Left + x, layer.Box.Top + y));
        }
        sheet.Image.Write(output);
        return $$"""{"width":{{sheetWidth}},"height":{{sheetHeight}},"zoom":{{zoom}},"area":"{{left}},{{top}},{{width}},{{height}}"}""";

        long CellWidth(int z) => Math.Max(width * z, views.Max(v => PixelFont.Width(v.Title)) * TextScale);
        (int Columns, long Width, long Height) Layout(int z) => Sheet.Arrange(views.Length, CellWidth(z), TitleHeight + height * z, Gap, pairs ? 2 : 1);
    }

    /// <summary>One view for each frame, or for a .frames file two: the frame, and the frame with its drawing.</summary>
    static IEnumerable<View> FrameViews(string text, ReadFiles files) => !FrameList.IsFrameList(text)
        ? Frame.Find(text, files).Select(f => new View(f.Name, [new(f.Picture, 0, 0)]))
        : FrameList.Load(text, files).Entries.SelectMany(e => new View[]
        {
            new($"{e.Frame.Name} before", [new(e.Frame.Picture, 0, 0)]),
            new($"after, at {e.X},{e.Y}", [new(e.Frame.Picture, 0, 0), new(e.Drawing with { Box = Shown(e) }, e.Visible.Left, e.Visible.Top)]),
        });

    /// <summary>Only what is visible of the drawing, so that its empty parts don't make every view bigger.</summary>
    static Box Shown(FrameList.Entry entry) => entry.Visible with { Left = entry.Visible.Left - entry.X + entry.Drawing.Box.Left, Top = entry.Visible.Top - entry.Y + entry.Drawing.Box.Top };

    static View ParseView(string text, ReadFiles files)
    {
        var equals = text.IndexOf('=');
        var title = equals < 0 ? "" : text[..equals].Trim();
        if (title == "") throw new CliError($"expected --view \"<title>=<image>\": {text}");
        return new(title, [.. text[(equals + 1)..].Split(" + ").Select(l => ParseLayer(l.Trim(), files))]);
    }

    /// <summary>A file, then a layer of it as "#name", the box to show as ":x,y,w,h" and where that goes as "@x,y", all optional.</summary>
    static Layer ParseLayer(string text, ReadFiles files)
    {
        var end = Picture.FileEnd(text);
        if (end < 0) throw new CliError($"expected a .png, {Sprite.Extension}, {SpriteSheet.Extension}, .achj or .achx file: \"{text}\"");
        var at = text.IndexOf('@', end);
        var (x, y) = at < 0 ? (0, 0) : Box.ParsePoint(text[(at + 1)..]);
        var picture = Picture.Read(at < 0 ? text : text[..at], files: files);
        return new(picture, x, y);
    }
}
