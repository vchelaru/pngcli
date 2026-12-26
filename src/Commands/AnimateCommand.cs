using System.Globalization;

namespace PngCli.Commands;

static class AnimateCommand
{
    const int Gap = 16, LineGap = 6;
    /// <summary>For pictures that don't say how long they are shown.</summary>
    const decimal DefaultTime = 0.1m;
    const uint Came = 0x0060FFFF, Gone = 0xFF8000FF, Recolored = 0xC000C0FF, Wrong = 0xFF0000FF, Covered = 0x404040FF;

    /// <summary>One frame on a canvas that is the same for all.</summary>
    /// <param name="Corner">Where 0,0 of the frame is on it.</param>
    /// <param name="Sprite">The file it is all of, for its layers.</param>
    record Shot(Frame Frame, Image Canvas, (int X, int Y) Corner, Sprite? Sprite, decimal Seconds);

    record Step(int From, int To, List<(int X, int Y, uint Mark)> Changes);

    public static string Run(string[] argv)
    {
        var args = new Arguments("animate", argv, 2, "scale times background title", repeatable: "solid covered", output: 0, more: true);
        var (output, files) = (args.Positional[0], new ReadFiles());
        var given = Backdrop.Parse(args.Get("background"));
        Frame[] frames = [.. args.Positional.Skip(1).SelectMany(t => Frame.Find(t, files))];
        if (frames.Length < 2) throw new CliError("an animation needs at least two frames");
        string[] inputs = [.. frames.SelectMany(f => new[] { f.Source, f.Picture.File })];
        Image.CheckOutput(output, false, inputs, ".gif");
        var still = Path.ChangeExtension(output, null) + "-still.png";
        Image.CheckOutput(still, inputs);

        var shots = Place(frames, Times(args.Get("times"), frames));
        var (width, height) = (shots[0].Canvas.Width, shots[0].Canvas.Height);
        var background = Backdrop.For(given, shots.Select(s => s.Canvas));
        var steps = shots.Select((s, i) => Compare(shots, i == 0 ? shots.Length - 1 : i - 1, i)).ToArray();
        var parts = args.All("solid").Select(p => Part(p, false, shots[0])).Concat(args.All("covered").Select(p => Part(p, true, shots[0]))).ToArray();
        if (parts.GroupBy(p => p.Name).FirstOrDefault(g => g.Count() > 1) is { } twice) throw new CliError($"the part {twice.Key} was given twice");
        var places = parts.Select(p => shots.Select((s, i) => i == 0 ? Find(p, s) with { Doubt = Doubt.None } : Find(p, s)).ToArray()).ToArray();

        var title = args.Get("title") is { } text ? text : "";
        var scale = args.Get("scale") is { } scaleText ? int.TryParse(scaleText, NumberStyles.None, CultureInfo.InvariantCulture, out var whole) && whole > 0 ? whole : throw new CliError($"--scale must be a whole number above 0: {scaleText}")
            : Largest(PreviewCommand.DefaultZoom, GifSize) ?? 1;
        var size = GifSize(scale);
        if (!Fits(size)) throw new CliError($"the GIF would be {size.Width}x{size.Height}, over the limit of {PreviewCommand.MaxSide}x{PreviewCommand.MaxSide}; {(Largest(scale, GifSize) is { } fits ? $"what fits: --scale {fits}" : "show a smaller box")}");
        var stillPicture = Still(shots, steps, parts, places, background, scale);
        var isExact = Gif.Write(output, (int)size.Width, (int)size.Height, shots.Select(Moment), Gif.Delays([.. shots.Select(s => s.Seconds)]));
        stillPicture.Write(still);

        var first = shots[0].Corner;
        var lines = new List<string>
        {
            $$"""{"width":{{size.Width}},"height":{{size.Height}},"scale":{{scale}},"frames":{{shots.Length}},"seconds":{{Seconds(shots.Sum(s => s.Seconds))}}}""",
            $"still: {still}",
        };
        lines.AddRange(shots.Select((s, i) => $"{i} {s.Frame.Label}: {Seconds(s.Seconds)} s, {Lowest(s)}"));
        lines.AddRange(steps.Skip(1).Append(steps[0]).Select(Describe));
        var isWrong = false;
        for (var i = 0; i < parts.Length; i++) lines.AddRange(Report(parts[i], places[i]));
        var printed = string.Join("\n", lines) + background.Note + (isExact ? "" : "\nnote: the frames have more colors than a GIF can hold, so its colors are rounded; the still has the right ones");
        return isWrong ? throw new CliError(printed) : printed;

        (long Width, long Height) GifSize(int z) => (2 * Gap + Math.Max((long)width * z, Title(z).Max(PixelFont.Width) * PreviewCommand.TextScale),
            2 * Gap + (title == "" ? 0 : Title(z).Count * PreviewCommand.LineHeight + LineGap) + (long)height * z + FloorHeight(z));
        List<string> Title(int z) => title == "" ? [""] : PreviewCommand.Wrap(title, (int)Math.Max(PreviewCommand.TitleCharacters, Math.Min(title.Length, (long)width * z / PreviewCommand.TextScale / PixelFont.Advance)));

        Image Moment(Shot shot)
        {
            var sheet = new Sheet((int)size.Width, (int)size.Height);
            sheet.Fill(0, 0, (int)size.Width, (int)size.Height, background.Fill);
            var top = Gap;
            if (title != "")
            {
                foreach (var line in Title(scale)) { sheet.Write(line, Gap, top, PreviewCommand.TextScale, background.Ink); top += PreviewCommand.LineHeight; }
                top += LineGap;
            }
            Paint(sheet, shot.Canvas, ((int)size.Width - width * scale) / 2, top, scale);
            sheet.Fill(0, top + height * scale, (int)size.Width, FloorHeight(scale), background.Ink);
            return sheet.Image;
        }

        // Counted as in the first frame, so that a foot that stays has the same numbers in the next one.
        string Lowest(Shot shot)
        {
            if (shot.Canvas.Visible(shot.Canvas.Whole) is not { } seen) return "nothing visible";
            var columns = Enumerable.Range(0, width).Where(x => shot.Canvas.At(x, seen.Bottom - 1)[3] != 0).ToArray();
            return $"{(seen.Bottom == height ? "on the floor" : $"{height - seen.Bottom} above the floor")} x {string.Join(" ", Runs(columns, (a, b) => b == a + 1).Select(r => Range(r[0] - first.X, r[^1] - first.X)))}";
        }

        string Describe(Step step)
        {
            var name = $"step {step.From}>{step.To}{(step.To == 0 ? " (the loop)" : "")}";
            if (step.Changes.Count == 0) return $"{name}: nothing changed";
            var box = Box.Around(step.Changes.Select(c => new Box(c.X - first.X, c.Y - first.Y, 1, 1)));
            return $"{name}: {Pixels(step.Changes.Count)} changed in {box}: {Count(Came)} came, {Count(Gone)} gone, {Count(Recolored)} other color";
            int Count(uint mark) => step.Changes.Count(c => c.Mark == mark);
        }

        IEnumerable<string> Report(SolidPart part, PartPlace[] found)
        {
            yield return $"solid {part.Name}, moved by x,y: {string.Join(" | ", found.Select((p, i) => $"{i}: {(p.IsThere ? $"{p.X},{p.Y}" : "NOT FOUND")}{(p.Wrong.Length > 0 ? " CHANGED" : "")}{(p.Doubt is not (Doubt.None or Doubt.Far) ? " UNSURE" : "")}{(p.Covered.Length > 0 ? $" ({p.Covered.Length} covered)" : "")}"))}";
            const string layerShowsIt = "a layer with the same name in every frame shows it";
            for (var i = 0; i < found.Length; i++)
            {
                var (place, shot) = (found[i], shots[i]);
                var where = $"  frame {i}, {NameOf(shot.Frame)}:";
                if (place.IsThere ? place.Doubt == Doubt.Fewer : place.Copies < part.Copies && part.Copies > 1)
                {
                    isWrong = true;
                    if (part.Copies > 1) yield return $"{where} {part.Copies} places looked like {part.Name} in the first frame, and here {place.Copies}, so it or another one changed; {layerShowsIt}";
                }
                if (!place.IsThere)
                {
                    isWrong = true;
                    yield return $"{where} {part.Name} is not there as it was";
                    continue;
                }
                if (place.Wrong.Length > 0)
                {
                    isWrong = true;
                    var (more, less) = (place.Wrong.Count(p => p.Was == 0), place.Wrong.Count(p => p.Is == 0));
                    yield return $"{where} {Pixels(place.Wrong.Length)} of {part.Name} changed: {more} too many, {less} missing, {place.Wrong.Length - more - less} other color";
                    foreach (var row in place.Wrong.GroupBy(p => p.Y).OrderBy(r => r.Key))
                        yield return $"    row {row.Key - shot.Corner.Y}: " + string.Join("; ", Runs([.. row.OrderBy(p => p.X)], (a, b) => b.X == a.X + 1 && (a.Is, a.Was) == (b.Is, b.Was))
                            .Select(r => $"x {Range(r[0].X - shot.Corner.X, r[^1].X - shot.Corner.X)} is {Name(r[0].Is)}, was {Name(r[0].Was)}"));
                }
                if (place.Covered.Length > 0 && !part.MayBeCovered)
                {
                    isWrong = true;
                    yield return $"{where} {Pixels(place.Covered.Length)} of {part.Name} {(place.Covered.Length == 1 ? "is" : "are")} behind a layer in front of it, at x,y {Points(place.Covered, shot)}";
                }
                if (place.Uncovered.Length > 0)
                {
                    isWrong = true;
                    yield return $"{where} {Pixels(place.Uncovered.Length)} of {part.Name} {(place.Uncovered.Length == 1 ? "is" : "are")} behind a layer in the first frame and not here, at x,y {Points(place.Uncovered, shot)}";
                }
                if (place.Doubt == Doubt.Hidden) yield return $"{where} note: less than half of {part.Name} can be seen, so its place is a guess; {layerShowsIt}";
                if (place.Doubt == Doubt.Which) yield return $"{where} note: {place.Copies} place{(place.Copies == 1 ? " looks" : "s look")} like {part.Name}, {part.Copies} in the first frame, and it isn't clear which is it; {layerShowsIt}";
                if (place.Doubt == Doubt.Far)
                    yield return $"{where} note: {part.Name} is {SolidPart.Distance((place.X, place.Y), (found[i - 1].X, found[i - 1].Y))} pixels from where it was in the frame before, so it may be something else that looks like it; {layerShowsIt}";
            }
            if (!part.MayBeCovered && found.Zip(shots).Any(p => !p.First.IsThere || p.First.Covered.Length + p.First.Uncovered.Length > 0 || (LayerOf(part, p.Second) == null && p.First.Wrong.Any(w => w.Is != 0 && w.Was != 0)))) yield return "  if something else is meant to be in front of it, use --covered in place of --solid";
            if (shots.Any(s => LayerOf(part, s) == null) && part.SharedColors is { Length: > 0 } shared)
                yield return $"  note: in the first frame, {string.Join(", ", shared.Select(Grid.Hex))} {(shared.Length == 1 ? "is" : "are")} also next to {part.Name}, so growing in {(shared.Length == 1 ? "that color" : "those colors")} can't be seen; a layer in every frame shows it";
        }

        PartPlace Find(SolidPart part, Shot shot)
        {
            if (LayerOf(part, shot) is not { } layer) return part.Find(shot.Canvas, null, null);
            var sprite = shot.Sprite!;
            return part.Find(shot.Canvas, OnCanvas(layer.Hidden ? [] : [layer], shot), OnCanvas([.. sprite.Layers.Skip(sprite.Layers.IndexOf(layer) + 1).Where(l => !l.Hidden)], shot));
        }

        // A box has no layer, also when its name is that of one.
        SpriteLayer? LayerOf(SolidPart part, Shot shot) => part.IsLayer ? shot.Sprite?.Layers.Find(l => l.Name == part.Name) : null;

        static string Points((int X, int Y)[] pixels, Shot shot) => string.Join(" ", pixels.OrderBy(p => p.Y).ThenBy(p => p.X).Select(p => $"{p.X - shot.Corner.X},{p.Y - shot.Corner.Y}"));
        static string Name(uint color) => color == 0 ? "empty" : Grid.Hex(color);
        static string Range(int from, int to) => from == to ? $"{from}" : $"{from}..{to}";
        static string Pixels(int count) => count == 1 ? "1 pixel" : $"{count} pixels";
    }

    static List<T[]> Runs<T>(T[] items, Func<T, T, bool> goesOn)
    {
        var runs = new List<T[]>();
        for (var (start, i) = (0, 1); i <= items.Length; i++)
            if (i == items.Length || !goesOn(items[i - 1], items[i])) { runs.Add(items[start..i]); start = i; }
        return runs;
    }

    static string NameOf(Frame frame) => frame.Name.Contains('/') || frame.Picture.Box != frame.Picture.Image.Whole ? frame.Text : frame.Source;

    static string Seconds(decimal seconds) => seconds.ToString("0.###", CultureInfo.InvariantCulture);

    static decimal[] Times(string? given, Frame[] frames)
    {
        decimal[] times = given == null ? [.. frames.Select(f => Animation.IsAnimation(f.Source) ? f.Seconds : DefaultTime)]
            : [.. given.Split(',').Select(t => decimal.TryParse(t, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var seconds) ? seconds : throw new CliError($"--times must be seconds, such as 0.1 or 0.1,0.2,0.1: {given}"))];
        if (times.Length == 1) times = [.. frames.Select(_ => times[0])];
        if (times.Length != frames.Length) throw new CliError($"--times has {times.Length} times for {frames.Length} frames; give one for all, or one for each");
        for (var i = 0; i < times.Length; i++)
            if (times[i] is < Gif.ShortestTime or > 600) throw new CliError($"{NameOf(frames[i])} is shown for {Seconds(times[i])} s, and a GIF frame can have from {Seconds(Gif.ShortestTime)} to 600; give other --times");
        return times;
    }

    /// <summary>Puts all frames on one canvas, as big as what is visible in them. Frames of animations go where the game shows them, and pictures stand on the same bottom edge.</summary>
    static Shot[] Place(Frame[] frames, decimal[] times)
    {
        var isAnimation = Animation.IsAnimation(frames[0].Source);
        if (frames.Any(f => Animation.IsAnimation(f.Source) != isAnimation)) throw new CliError("give frames of animations or pictures, not both; only frames have an offset that says where they go");
        var highest = frames.Max(f => f.Picture.Size.Height);
        var places = frames.Select(f => isAnimation ? (X: (int)Math.Floor(f.Corner.X - frames[0].Corner.X), Y: (int)Math.Floor(f.Corner.Y - frames[0].Corner.Y)) : (X: 0, Y: highest - f.Picture.Size.Height)).ToArray();
        var pictures = frames.Select(f => f.AsShown).ToArray();
        var seen = pictures.Zip(places, (p, at) => p.Image.Visible(p.Box) is { } box ? box with { Left = box.Left - p.Anchor.X + at.X, Top = box.Top - p.Anchor.Y + at.Y } : (Box?)null).OfType<Box>().ToArray();
        if (seen.Length == 0) throw new CliError("nothing is visible in any frame");
        var area = Box.Around(seen);
        if (Math.Max(area.Width, area.Height) > PreviewCommand.MaxSide) throw new CliError($"the frames take up {area.Width}x{area.Height} pixels, over the limit of {PreviewCommand.MaxSide}x{PreviewCommand.MaxSide}; show a smaller box");
        return [.. frames.Select((f, i) =>
        {
            var corner = (places[i].X - area.Left, places[i].Y - area.Top);
            return new Shot(f, OnCanvas(pictures[i].Image, pictures[i], corner, area.Width, area.Height), corner, Sprite.IsSprite(f.Source) ? Sprite.Load(f.Source) : null, times[i]);
        })];
    }

    /// <param name="image">The picture, or a part of it that is as big.</param>
    static Image OnCanvas(Image image, Picture picture, (int X, int Y) corner, int width, int height)
    {
        var canvas = new Image(width, height);
        for (var y = picture.Box.Top; y < picture.Box.Bottom; y++)
            for (var x = picture.Box.Left; x < picture.Box.Right; x++)
                if (image.At(x, y) is var pixel && pixel[3] != 0 && (X: x - picture.Anchor.X + corner.X, Y: y - picture.Anchor.Y + corner.Y) is var at && canvas.Whole.Holds(at.X, at.Y)) pixel.CopyTo(canvas.At(at.X, at.Y));
        return canvas;
    }

    static Image OnCanvas(SpriteLayer[] layers, Shot shot) => OnCanvas(shot.Sprite!.Draw(layers), shot.Frame.Picture, shot.Corner, shot.Canvas.Width, shot.Canvas.Height);

    static Step Compare(Shot[] shots, int from, int to)
    {
        var (before, after, width) = (shots[from].Canvas.Colors(), shots[to].Canvas.Colors(), shots[0].Canvas.Width);
        return new(from, to, [.. Enumerable.Range(0, after.Length).Where(i => before[i] != after[i]).Select(i => (i % width, i / width, before[i] == 0 ? Came : after[i] == 0 ? Gone : Recolored))]);
    }

    /// <param name="text">A layer of the first frame, or a box in it, maybe with a name before it.</param>
    static SolidPart Part(string text, bool mayBeCovered, Shot first)
    {
        var option = mayBeCovered ? "--covered" : "--solid";
        var equals = text.IndexOf('=');
        if (Box.TryParse(text[(equals + 1)..]) is { } box)
        {
            var name = equals > 0 ? text[..equals].Trim() : text;
            var part = new Image(first.Canvas.Width, first.Canvas.Height);
            for (var y = 0; y < part.Height; y++)
                for (var x = 0; x < part.Width; x++) if (box.Holds(x - first.Corner.X, y - first.Corner.Y)) first.Canvas.At(x, y).CopyTo(part.At(x, y));
            return new(name, mayBeCovered, false, part.Visible(part.Whole) != null ? part : throw new CliError($"nothing is visible in {option} {text} of the first frame, {NameOf(first.Frame)}"), first.Canvas);
        }
        if (equals >= 0) throw new CliError($"expected {option} <layer>, x,y,w,h or <name>=x,y,w,h: {text}");
        if (first.Sprite == null) throw new CliError($"{option} {text}: the first frame, {NameOf(first.Frame)}, is not a whole {Sprite.Extension} file and has no layers; give a box in it, such as {option} {text}=x,y,w,h");
        var layer = first.Sprite.Layer(text);
        return new(text, mayBeCovered, true, !layer.Hidden && OnCanvas([layer], first) is var image && image.Visible(image.Whole) != null ? image : throw new CliError($"nothing is visible of layer \"{text}\" in the first frame, {NameOf(first.Frame)}"), first.Canvas);
    }

    static int FloorHeight(int scale) => Math.Max(1, scale / 4);

    static bool Fits((long Width, long Height) size) => Math.Max(size.Width, size.Height) <= PreviewCommand.MaxSide;

    static int? Largest(int most, Func<int, (long Width, long Height)> size) => Enumerable.Range(1, Math.Min(most, PreviewCommand.MaxSide)).Reverse().Where(z => Fits(size(z))).Select(z => (int?)z).FirstOrDefault();

    static void Paint(Sheet sheet, Image image, int left, int top, int scale)
    {
        for (var y = 0; y < image.Height; y++)
            for (var x = 0; x < image.Width; x++) if (image.At(x, y)[3] != 0) sheet.Blend(left + x * scale, top + y * scale, scale, image.At(x, y));
    }

    /// <summary>What someone who can't see motion looks at: every frame, below it what changed since the one before, and below that the solid parts.</summary>
    static Image Still(Shot[] shots, Step[] steps, SolidPart[] parts, PartPlace[][] places, Backdrop background, int most)
    {
        var (width, height) = (shots[0].Canvas.Width, shots[0].Canvas.Height);
        (uint Color, string Text)[] legend = [(Came, "came"), (Gone, "gone"), (Recolored, "other color"), .. parts.Length == 0 ? [] : new[] { (Wrong, "solid part is wrong"), (Covered, "solid part is covered") }];
        // Text above each picture of a frame.
        string[][][] texts = [.. shots.Select((s, i) => new string[][]
        {
            [$"{i} {s.Frame.Label}", $"{Seconds(s.Seconds)} s"],
            [$"{steps[i].From}>{i}: {steps[i].Changes.Count} px"],
            [.. parts.Select((p, n) => places[n][i] is var place && !place.IsThere ? $"{p.Name} NOT FOUND" : $"{p.Name} {place.X},{place.Y}{(IsBad(p, place) ? " WRONG" : place.Doubt == Doubt.None ? "" : " UNSURE")}")],
        })];
        var rows = parts.Length == 0 ? 2 : 3;
        // Everything is made bigger until the sheet is full, but never more than the GIF.
        var scale = Largest(most, z => Layout(z) is var l ? (l.Width, l.Height) : default)
            ?? throw new CliError($"the still with {shots.Length} frames of {width}x{height} would be over the limit of {PreviewCommand.MaxSide}x{PreviewCommand.MaxSide}; give fewer frames, or smaller boxes");
        var (columns, sheetWidth, sheetHeight) = Layout(scale);
        var sheet = new Sheet((int)sheetWidth, (int)sheetHeight);
        sheet.Fill(0, 0, (int)sheetWidth, (int)sheetHeight, background.Fill);
        for (var i = 0; i < shots.Length; i++)
        {
            var (left, top) = (Gap + i % columns * ((int)CellWidth(scale) + Gap), Gap + i / columns * ((int)CellHeight(scale) + Gap));
            for (var row = 0; row < rows; row++)
            {
                var lines = Lines(i, row, scale);
                for (var line = 0; line < lines.Length; line++) sheet.Write(lines[line], left, top + line * PreviewCommand.LineHeight, PreviewCommand.TextScale, background.Ink);
                top += TextHeight(row, scale);
                if (row == 0) Paint(sheet, shots[i].Canvas, left, top, scale);
                else Paint(sheet, Faint(shots[i].Canvas), left, top, scale);
                if (row == 1) foreach (var (x, y, mark) in steps[i].Changes) Mark(x, y, mark);
                if (row == 2)
                    for (var n = 0; n < parts.Length; n++)
                    {
                        var place = places[n][i];
                        if (place.IsThere) foreach (var (x, y, color) in parts[n].At(place)) if (shots[i].Canvas.At(x, y)[3] != 0) sheet.Blend(left + x * scale, top + y * scale, scale, Backdrop.Bytes(color));
                        foreach (var (x, y) in place.Covered) Mark(x, y, Covered);
                        foreach (var (x, y) in place.Uncovered) Mark(x, y, Wrong);
                        foreach (var pixel in place.Wrong) Mark(pixel.X, pixel.Y, Wrong);
                        if (!place.IsThere) foreach (var (x, y, _) in parts[n].At(place)) Mark(x, y, Wrong);
                    }
                sheet.Fill(left, top + height * scale, width * scale, FloorHeight(scale), background.Ink);
                top += height * scale + FloorHeight(scale) + LineGap;

                void Mark(int x, int y, uint color)
                {
                    if (shots[i].Canvas.Whole.Holds(x, y)) sheet.Fill(left + x * scale, top + y * scale, scale, scale, Backdrop.Bytes(color));
                }
            }
        }
        for (var i = 0; i < legend.Length; i++)
        {
            var top = (int)sheetHeight - Gap - (legend.Length - i) * PreviewCommand.LineHeight;
            sheet.Fill(Gap, top, 14, 14, Backdrop.Bytes(legend[i].Color));
            sheet.Write(legend[i].Text, Gap + 22, top, PreviewCommand.TextScale, background.Ink);
        }
        return sheet.Image;

        static bool IsBad(SolidPart part, PartPlace place) => place.Wrong.Length + place.Uncovered.Length > 0 || (place.Covered.Length > 0 && !part.MayBeCovered);
        string[] Lines(int i, int row, int z) => [.. texts[i][row].SelectMany(t => PreviewCommand.Wrap(t, (int)((CellWidth(z) / PreviewCommand.TextScale + 1) / PixelFont.Advance)))];
        int TextHeight(int row, int z) => shots.Select((_, i) => Lines(i, row, z).Length).Max() * PreviewCommand.LineHeight;
        long CellWidth(int z) => Math.Max((long)width * z, (PreviewCommand.TitleCharacters * PixelFont.Advance - 1) * PreviewCommand.TextScale);
        long CellHeight(int z) => Enumerable.Range(0, rows).Sum(r => TextHeight(r, z) + (long)height * z + FloorHeight(z) + LineGap) - LineGap;
        (int Columns, long Width, long Height) Layout(int z) => Sheet.Arrange(shots.Length, CellWidth(z), CellHeight(z), Gap) is var l
            ? (l.Columns, Math.Max(l.Width, 2 * Gap + 22 + legend.Max(t => PixelFont.Width(t.Text)) * PreviewCommand.TextScale), l.Height + legend.Length * PreviewCommand.LineHeight + Gap) : default;

        // Without colors, so that marks are the only ones.
        static Image Faint(Image image)
        {
            var faint = new Image(image.Width, image.Height);
            for (var y = 0; y < image.Height; y++)
                for (var x = 0; x < image.Width; x++)
                    if (image.At(x, y) is var pixel && pixel[3] != 0 && (byte)(Grid.Brightness(Grid.Color(pixel)) * 2.55) is var gray) ((ReadOnlySpan<byte>)[gray, gray, gray, (byte)(pixel[3] * 0.35)]).CopyTo(faint.At(x, y));
            return faint;
        }
    }
}
