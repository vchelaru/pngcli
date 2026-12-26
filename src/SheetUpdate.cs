using System.Globalization;
using System.Text;
using System.Text.Json;

namespace PngCli;

/// <summary>
/// Puts the frames of a .frames file, with their drawing, into the sheet they are on, and writes the operations that make the animation
/// file show them. Frames with enough room stay in their box. The others move to free spots, a chain at a time, in boxes of one size.
/// </summary>
class SheetUpdate
{
    /// <summary>One frame of the animation that is in the .frames file.</summary>
    /// <param name="Cell">The box to show, counted in the frame as it was.</param>
    record Change(FrameList.DrawnFrame Entry, AnimationFrame Old, Box Cell)
    {
        /// <summary>Where the cell is on the sheet.</summary>
        public Box Target { get; set; }
        public bool Moves { get; init; }

        /// <summary>Whether another frame can show the same pixels.</summary>
        public bool LooksLike(Change other) => Old.Box == other.Old.Box && Cell == other.Cell && Moves == other.Moves && Entry.Look == other.Entry.Look;
    }

    readonly string framesFile, animationFile;
    readonly AnimationFrame[] all;
    readonly List<Change> changes = [];
    readonly int gap;
    readonly bool oneTexture;
    /// <summary>Frames that aren't in the .frames file and are on the sheet that this makes a copy of.</summary>
    readonly AnimationFrame[] rest;

    public Image Image { get; private set; }

    /// <param name="newBoxes">Whether frames with enough room move too, so that nothing on the sheet changes.</param>
    /// <param name="gap">Free pixels between a new box and other art.</param>
    /// <param name="oneTexture">Whether the operations also make the rest of the animation show the new PNG.</param>
    public SheetUpdate(string framesFile, List<FrameList.DrawnFrame> entries, ReadFiles files, bool newBoxes, int gap, bool oneTexture)
    {
        (this.framesFile, animationFile, this.gap, this.oneTexture) = (framesFile, entries[0].Frame.Source, gap, oneTexture);
        foreach (var entry in entries)
        {
            if (!Animation.IsAnimation(entry.Frame.Source)) throw new CliError($"line {entry.Line}: --ops is for frames of an animation file, and {entry.Frame.Name} is a box of a picture; leave out --ops");
            if (!SamePath(entry.Frame.Source, animationFile)) throw new CliError($"line {entry.Line}: {entry.Frame.Name} is in {entry.Frame.Source}, and {entries[0].Frame.Name} in {animationFile}; use a {FrameList.Extension} file for each animation, because an operations file is for one");
            if (!SamePath(entry.Frame.Picture.File, entries[0].Frame.Picture.File)) throw new CliError($"line {entry.Line}: {entry.Frame.Name} is on {entry.Frame.Picture.File}, and {entries[0].Frame.Name} on {entries[0].Frame.Picture.File}; use a {FrameList.Extension} file for the frames of each sheet");
        }
        all = files.Animation(animationFile).Find("");
        var old = entries.Select(e => all.First(f => f.Name == e.Frame.Name)).ToArray();

        foreach (var chain in entries.Zip(old).GroupBy(f => f.Second.Chain))
        {
            // The same art in two places can't share a box, and neither can two drawings.
            var fits = !newBoxes && chain.All(f => new Box(0, 0, f.Second.Box.Width, f.Second.Box.Height) is var frame && f.First.Visible is var v
                && v.Left >= 0 && v.Top >= 0 && v.Right <= frame.Width && v.Bottom <= frame.Height
                && !entries.Zip(old).Any(o => o.Second.Box.Overlaps(f.Second.Box) && (o.Second.Box != f.Second.Box || o.First.Look != f.First.Look)));
            var (left, top) = (Math.Min(0, chain.Min(f => f.First.Visible.Left)), Math.Min(0, chain.Min(f => f.First.Visible.Top)));
            var (right, bottom) = (chain.Max(f => Math.Max(f.Second.Box.Width, f.First.Visible.Right)), chain.Max(f => Math.Max(f.Second.Box.Height, f.First.Visible.Bottom)));
            foreach (var (entry, frame) in chain)
            {
                // An offset is to the middle of a frame, so a box that is an odd number of pixels bigger would put the art between two pixels.
                var (width, height) = (right - left + (right - left - frame.Box.Width) % 2, bottom - top + (bottom - top - frame.Box.Height) % 2);
                changes.Add(new(entry, frame, fits ? new(0, 0, frame.Box.Width, frame.Box.Height) : new(left, top, width, height)) { Moves = !fits });
            }
        }

        rest = [.. all.Where(f => SamePath(f.Image, old[0].Image) && !old.Contains(f))];
        var source = entries[0].Frame.Picture.Image;
        Image = source.Part(source.Whole);
        Place();
        var drawn = new List<Change>();
        foreach (var change in changes)
        {
            if (drawn.Exists(change.LooksLike)) continue;
            drawn.Add(change);
            var (x, y) = (change.Target.Left - change.Cell.Left, change.Target.Top - change.Cell.Top);
            if (change.Moves) source.Part(change.Old.Box).CopyTo(Image, x, y);
            change.Entry.Paint(Image, x, y);
        }
    }

    static bool SamePath(string a, string b) => Path.GetFullPath(a).Equals(Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>Finds a spot for each cell. Frames of the animation count as used even where they are blank.</summary>
    void Place()
    {
        foreach (var change in changes.Where(c => !c.Moves)) change.Target = change.Old.Box;
        var used = all.Where(f => SamePath(f.Image, changes[0].Old.Image)).Select(f => f.Box).ToList();
        foreach (var chain in changes.Where(c => c.Moves).GroupBy(c => (c.Old.Chain, c.Cell.Width, c.Cell.Height)))
        {
            var cells = new List<Change>();
            foreach (var change in chain)
                if (changes.TakeWhile(c => c != change).FirstOrDefault(change.LooksLike) is { } same && !cells.Contains(same) && same.Target.Width > 0) change.Target = same.Target;
                else if (cells.Find(change.LooksLike) == null) cells.Add(change);
            if (cells.Count > 0)
            {
                // The frames of a chain stay next to each other when there is room for that.
                var (width, height) = (chain.Key.Width, chain.Key.Height);
                if (Image.FindFree((width + gap) * cells.Count - gap, height, used, gap) is var (left, top))
                    for (var i = 0; i < cells.Count; i++) cells[i].Target = new(left + i * (width + gap), top, width, height);
                else
                    foreach (var cell in cells)
                    {
                        var spot = Image.FindFree(width, height, used, gap) ?? AddRows(width, height);
                        used.Add(cell.Target = new(spot.X, spot.Y, width, height));
                    }
                used.AddRange(cells.Select(c => c.Target));
            }
            foreach (var change in chain.Where(c => c.Target.Width == 0)) change.Target = cells.Find(change.LooksLike)!.Target;
        }

        (int X, int Y) AddRows(int width, int height)
        {
            var y = (Image.Height + Image.Step - 1) / Image.Step * Image.Step;
            // Art can reach down to the edge, and new cells of an earlier chain do.
            var above = Math.Max(0, y - gap);
            if (above < Image.Height && new Box(0, above, Math.Min(width + gap, Image.Width), Image.Height - above) is var edge && (Image.Visible(edge) != null || used.Exists(edge.Overlaps))) y += gap;
            if (Math.Max(width, Image.Width) > Image.MaxSide || y + height > Image.MaxSide) throw new CliError($"no transparent {width}x{height} spot on the sheet, and it can't get bigger than {Image.MaxSide} a side");
            var bigger = new Image(Math.Max(width, Image.Width), y + height);
            Image.CopyTo(bigger, 0, 0);
            Image = bigger;
            return (0, y);
        }
    }

    /// <summary>The operations, one a line. Every value is absolute, so applying them twice changes nothing more.</summary>
    /// <param name="texture">The PNG that the frames will show.</param>
    public string Operations(string texture)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(animationFile))!;
        var lines = new List<string>();
        foreach (var change in changes)
        {
            var (frame, target) = (Text(change.Old.Name), change.Target);
            if (!SamePath(texture, change.Old.Image)) lines.Add(TextureOf(change.Old, texture));
            if (target != change.Old.Box) lines.Add($$"""{"op":"set-frame-region","frame":{{frame}},"region":"{{target}}"}""");
            if (Offset(change) is var (x, y) && (x, y) != (change.Old.X, change.Old.Y)) lines.Add($$"""{"op":"set-frame-offset","frame":{{frame}},"x":{{Number(x)}},"y":{{Number(y)}}}""");
        }
        if (oneTexture && !SamePath(texture, changes[0].Old.Image)) lines.AddRange(rest.Select(f => TextureOf(f, texture)));
        return $"{{\"ops\":[\n{string.Join(",\n", lines)}\n]}}\n";

        string TextureOf(AnimationFrame frame, string file) => $$"""{"op":"set-frame-texture","frame":{{Text(frame.Name)}},"texture":{{Text(Path.GetRelativePath(folder, Path.GetFullPath(file)).Replace('\\', '/'))}}}""";
        static string Text(string text) => $"\"{JsonEncodedText.Encode(text, System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping)}\"";
    }

    static string Number(decimal number) => number.ToString("0.####", CultureInfo.InvariantCulture);

    /// <summary>The offset that keeps the art where it was. It is from the middle of the frame, up is positive, and flips turn the frame about its middle.</summary>
    static (decimal X, decimal Y) Offset(Change change)
    {
        var (frame, cell) = (change.Old, change.Cell);
        var (right, down) = (cell.Left + (cell.Width - frame.Box.Width) / 2m, cell.Top + (cell.Height - frame.Box.Height) / 2m);
        if (frame.FlipDiagonal) (right, down) = (down, right);
        return (frame.X + (frame.FlipHorizontal ? -right : right), frame.Y - (frame.FlipVertical ? -down : down));
    }

    /// <summary>What changed, for a person or an agent to read.</summary>
    /// <param name="texture">The PNG that the frames will show.</param>
    public string Report(string opsFile, string texture)
    {
        var text = new StringBuilder();
        foreach (var change in changes)
            text.Append($"{change.Old.Name} {change.Old.Box} -> ").Append(change.Moves ? $"{change.Target}, offset {Number(Offset(change).X)},{Number(Offset(change).Y)}\n" : "in the same box\n");

        // Frames that aren't in the file but show art that now has a drawing somewhere.
        var others = all.Where(f => SamePath(f.Image, changes[0].Old.Image) && !changes.Exists(c => c.Old == f))
            .Select(f => (Frame: f, With: changes.Find(c => !c.Moves && c.Old.Box.Overlaps(f.Box)) ?? changes.Find(c => c.Old.Box == f.Box))).Where(o => o.With != null);
        foreach (var group in others.GroupBy(o => (o.Frame.Chain, With: o.With!.Old.Chain, o.With.Moves, string.Join('\n', o.With.Entry.Entries.Select(e => e.Drawing.Text)))))
        {
            var frames = string.Join(' ', group.Select(o => o.Frame.Number));
            if (!group.Key.Moves)
            {
                text.Append($"ALSO CHANGED: {group.Key.Chain} (frames {frames}) shows boxes of {group.Key.With} on the sheet, so it gets the drawing too\n");
                continue;
            }
            var names = all.Count(f => f.Chain == group.Key.Chain) == group.Count() ? [group.Key.Chain] : group.Select(o => o.Frame.Name);
            text.Append($"WITHOUT THE DRAWING: {group.Key.Chain} (frames {frames}) shows the same boxes as {group.Key.With} did and stays as it was. To add it, run this, then draw again:\n");
            foreach (var drawing in group.First().With!.Entry.Entries.Select(e => e.Drawing))
                text.Append($"  pngcli follow {Quote(Short(framesFile))} {Quote(Short(Path.Combine(Path.GetDirectoryName(framesFile) ?? "", drawing.File)))} {string.Join(' ', names.Select(n => Quote($"{Short(animationFile)}#{n}")))} --on {Quote($"{Short(animationFile)}#{group.First().With!.Old.Name}")}{drawing.Options}\n");
        }
        // The new PNG is a copy of the sheet, so the frames that were left out can show it too, and the game then loads one texture instead of two.
        if (rest.Length > 0 && !SamePath(texture, changes[0].Old.Image))
            text.Append(oneTexture ? $"The other {rest.Length} frame(s) that were on {Path.GetFileName(changes[0].Old.Image)} show {Path.GetFileName(texture)} too, which has the same art in their boxes\n"
                : $"TWO TEXTURES: {rest.Length} other frame(s) of the animation still show {Path.GetFileName(changes[0].Old.Image)}. {Path.GetFileName(texture)} has their art too; add --one-texture to this command to make them show it\n");
        // aecli writes over the file it is given. The copy stays in the same folder, because that is what the textures are relative to.
        var copy = Path.Combine(Path.GetDirectoryName(animationFile) ?? "", Path.GetFileNameWithoutExtension(texture) + Path.GetExtension(animationFile));
        if (SamePath(copy, animationFile)) copy = Path.ChangeExtension(copy, null) + "-new" + Path.GetExtension(copy);
        return text.Append($"Next, with {Quote(Short(animationFile))} kept as it is:\n  cp {Quote(Short(animationFile))} {Quote(Short(copy))}{(File.Exists(copy) ? "   (it is there already; leave this out to keep other changes in it)" : "")}\n  aecli edit {Quote(Short(copy))} --ops {Quote(Short(opsFile))}").ToString();

        static string Quote(string text) => text.Contains(' ') ? $"\"{text}\"" : text;
        // The files next to the .frames file are known by their full path.
        static string Short(string path) => (Path.GetRelativePath(".", path) is var near && near.StartsWith("..", StringComparison.Ordinal) && Path.IsPathRooted(path) ? path : near).Replace('\\', '/');
    }
}
