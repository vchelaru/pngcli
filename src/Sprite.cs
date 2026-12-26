using System.Text;

namespace PngCli;

/// <summary>Part of a sprite with its own grid, cropped to what is visible in it.</summary>
/// <param name="Line">The line of its header in the file.</param>
record SpriteLayer(string Name, int X, int Y, bool Hidden, Image Image, int Line);

/// <summary>
/// A picture as text: a size, one list of colors and named layers, the first at the back. People and agents edit the file itself,
/// so its color characters never change, and nothing that can be counted from the rest is stored in it.
/// </summary>
partial class Sprite
{
    public const string Extension = ".sprite";
    const string HeaderForm = "\"layer <name> at x,y\", with the name in one word and \" hidden\" at the end to leave it out of the picture";

    public int Width { get; private set; }
    public int Height { get; private set; }
    public List<SpriteLayer> Layers { get; } = [];

    readonly Dictionary<char, uint> colors = Grid.NewColors();
    readonly string text;
    public IReadOnlyDictionary<char, uint> Colors => colors;

    /// <summary>The number of the last line of the color list.</summary>
    int lastColorLine;

    public static bool IsSprite(string path) => path.EndsWith(Extension, StringComparison.OrdinalIgnoreCase);

    public static Sprite Load(string path) => File.Exists(path) ? new(File.ReadAllText(path), path) : throw new CliError($"file not found: {path}");

    public static Sprite LoadToEdit(string path) => IsSprite(path) ? Load(path) : throw new CliError($"expected a {Extension} file to edit: {path}");

    /// <summary>Writes an edited sprite over its file, unless a mistake in it would keep it from being read again.</summary>
    public static Sprite Replace(string path, string text) => Replace([(path, text)])[0];

    /// <param name="file">Its name in messages.</param>
    public static Sprite Parse(string text, string file) => new(text, file);

    /// <summary>The sprite after a change, not written yet.</summary>
    public Sprite With(string text, string file) => new(text, file) { IsChanged = IsChanged || text != this.text };

    public bool IsChanged { get; private init; }

    public string Text => text;

    /// <summary>Writes all of the edited sprites, or none when one of them can't be.</summary>
    public static Sprite[] Replace((string Path, string Text)[] edits)
    {
        var sprites = edits.Select(e => new Sprite(e.Text, e.Path)).ToArray();
        var written = new List<(string Path, byte[] Before)>();
        try
        {
            foreach (var (path, text) in edits)
            {
                var before = File.ReadAllBytes(path);
                written.Add((path, before));
                File.WriteAllText(path, text, new UTF8Encoding(before.AsSpan().StartsWith(Encoding.UTF8.Preamble)));
            }
        }
        catch
        {
            foreach (var (path, before) in written) File.WriteAllBytes(path, before);
            throw;
        }
        return sprites;
    }

    Sprite(string text, string file)
    {
        this.text = text;
        var pending = new List<(int Line, string Name, int X, int Y, bool Hidden, List<(int Line, string Pixels)> Rows)>();
        var (inColors, blankLine) = (false, 0);
        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = i + 1;
            var words = Grid.Words(lines[i]);
            if (words.Length == 0) { if (blankLine == 0) blankLine = line; continue; }
            var afterBlank = blankLine;
            blankLine = 0;

            if (Width == 0)
            {
                if (words is not ["size", var size]) throw Grid.Error(file, line, "a sprite starts with its size, such as \"size 32,48\"");
                (Width, Height) = Image.ParseSize(size, file, line);
            }
            // A row of pixels can spell anything, so below a layer's rows a section only starts after a blank line.
            else if (words is [Grid.ColorsLine] && (pending.Count == 0 || afterBlank > 0))
            {
                if (lastColorLine > 0) throw Grid.Error(file, line, $"there already is a \"{Grid.ColorsLine}\" list; a sprite has one for all its layers");
                (inColors, lastColorLine) = (true, line);
            }
            else if (words is ["layer", _, ..])
            {
                var hidden = words is [.., "hidden"];
                var (name, x, y) = (hidden ? words[..^1] : words) is [_, var given, "at", var at] && Box.TryParsePoint(at) is var (left, top)
                    ? (given, left, top)
                    : throw Grid.Error(file, line, $"expected {HeaderForm}");
                if (pending.FirstOrDefault(l => l.Name == name) is { Line: > 0 } other) throw Grid.Error(file, line, $"there already is a layer \"{name}\", on line {other.Line}; give this one another name");
                CheckRows();
                pending.Add((line, name, x, y, hidden, []));
                inColors = false;
            }
            else if (inColors)
            {
                Grid.AddColor(colors, words, file, line);
                lastColorLine = line;
            }
            else if (pending.Count == 0) throw Grid.Error(file, line, $"expected \"{Grid.ColorsLine}\" or {HeaderForm}");
            else Grid.AddRow(pending[^1].Rows, words, pending[^1].Rows.Count > 0 ? afterBlank : 0, file, line);
        }
        if (Width == 0) throw new CliError($"{file} is empty; a sprite starts with its size, such as \"size 32,48\"");
        if (lastColorLine == 0) throw new CliError($"{file}: no \"{Grid.ColorsLine}\" line; the color of each character goes below it");
        CheckRows();

        Area = new(0, 0, Width, Height);
        foreach (var (line, name, x, y, hidden, rows) in pending)
        {
            var image = Grid.Paint(rows, colors, file);
            if (Math.Min(x, y) < -Image.MaxSide) throw Grid.Error(file, line, $"layer \"{name}\" is too far away from the sprite: {x},{y}");
            for (var row = 0; row < image.Height; row++)
                for (var column = 0; column < image.Width; column++)
                    if (image.At(column, row)[3] != 0 && ((long)x + column is var px && (long)y + row is var py) && (px >= Width || py >= Height))
                        throw Grid.Error(file, rows[row].Line, $"pixel {column + 1} of the row is at {px},{py}, outside the {Width}x{Height} sprite; move layer \"{name}\" or make the size on the first line bigger");
            Layers.Add(new(name, x, y, hidden, image, line));
            // To the left and above there is no size to make bigger without moving every layer, so a part of a frame can just stick out there.
            if (image.Visible(image.Whole) is { } seen) Area = Box.Around([Area, new(x + seen.Left, y + seen.Top, seen.Width, seen.Height)]);
        }

        void CheckRows()
        {
            if (pending.Count > 0 && pending[^1].Rows.Count == 0) throw Grid.Error(file, pending[^1].Line, $"layer \"{pending[^1].Name}\" has no rows of pixels below it");
        }
    }

    /// <summary>The layers that aren't hidden, blended back to front.</summary>
    public Image Draw() => Draw([.. Layers.Where(l => !l.Hidden)]);

    /// <summary>Only these layers, on a canvas as big as the sprite. Refuses those that start left of it or above.</summary>
    public Image Draw(params SpriteLayer[] layers)
    {
        var outside = layers.Where(l => l.Image.Visible(l.Image.Whole) is { } seen && (l.X + seen.Left < 0 || l.Y + seen.Top < 0)).ToArray();
        if (outside.Length > 0) throw new CliError($"layer \"{outside[0].Name}\" starts at {outside[0].X},{outside[0].Y}, left of the sprite or above it, which only shows on a frame, as in a {FrameList.Extension} file, and in \"preview\" and \"pixels\"; for a picture, first make room with \"pngcli resize <file>{(Area.Left < 0 ? $" --left {-Area.Left}" : "")}{(Area.Top < 0 ? $" --top {-Area.Top}" : "")}\"");
        return DrawAll(layers) is var all && Area == new Box(0, 0, Width, Height) ? all : all.Part(new(-Area.Left, -Area.Top, Width, Height));
    }

    /// <summary>Only these layers, on a canvas as big as Area.</summary>
    public Image DrawAll(params SpriteLayer[] layers)
    {
        var image = new Image(Area.Width, Area.Height);
        foreach (var layer in layers)
            for (var y = 0; y < layer.Image.Height; y++)
                for (var x = 0; x < layer.Image.Width; x++)
                    // Only transparent pixels can be outside, which the constructor checks.
                    if (layer.Image.At(x, y) is var pixel && pixel[3] != 0) Blend(image.At(layer.X + x - Area.Left, layer.Y + y - Area.Top), pixel);
        return image;
    }

    public SpriteLayer Layer(string name) => Layers.Find(l => l.Name == name)
        ?? throw new CliError($"there is no layer \"{name}\"; the sprite has {LayerNames}");

    /// <summary>The character of each color, the first in the list when several share it.</summary>
    public Dictionary<uint, char> Characters()
    {
        var characters = new Dictionary<uint, char>();
        foreach (var (character, color) in colors) if (character != Grid.Transparent) characters.TryAdd(color, character);
        return characters;
    }

    public static void Blend(Span<byte> below, ReadOnlySpan<byte> pixel)
    {
        if (pixel[3] == 255 || below[3] == 0) { pixel.CopyTo(below); return; }
        // Opacities out of 255 * 255.
        var (over, under) = (pixel[3] * 255, below[3] * (255 - pixel[3]));
        var total = over + under;
        for (var c = 0; c < 3; c++) below[c] = (byte)((pixel[c] * over + below[c] * under + total / 2) / total);
        below[3] = (byte)((total + 127) / 255);
    }

    /// <summary>A new sprite's text, with a box of an image as its only layer.</summary>
    public static string Create(Image image, Box box)
    {
        var (counts, _) = Grid.Count(image, box);
        CheckColors(counts.Length, $"{box}");
        var characters = counts.Select((c, i) => (c.Color, Grid.Characters[i])).ToDictionary();
        var text = new StringBuilder($"size {box.Width},{box.Height}\n\n{Grid.ColorsLine}\n");
        foreach (var (color, _) in counts) text.Append(ColorLine(characters[color], color)).Append('\n');
        // A box with nothing in it is a sprite without layers.
        if (image.Visible(box) is { } visible)
            text.Append('\n').AppendJoin('\n', LayerLines("base", image, visible, visible.Left - box.Left, visible.Top - box.Top, characters)).Append('\n');
        return text.ToString();
    }

    /// <summary>This sprite's text with a box of an image as a new layer in front. Everything already there stays as it is.</summary>
    /// <param name="x">Where the box's left edge goes.</param>
    /// <param name="replaces">Whether the layer is there and gets this as its new rows.</param>
    /// <param name="typed">The rows of the grid that the image is from. A character that has the same color here stays as it was typed.</param>
    public string WithLayer(string name, Image image, Box box, int x, int y, string? behind = null, bool replaces = false, string[]? typed = null)
    {
        if (!replaces) CheckNewName(name);
        var replaced = replaces ? Layer(name) : null;
        if (image.Visible(box) is not { } visible) throw new CliError($"nothing is visible in {box} of the image");
        var (left, top) = ((long)x + visible.Left - box.Left, (long)y + visible.Top - box.Top);
        if (left < -Image.MaxSide || top < -Image.MaxSide || left + visible.Width > Width || top + visible.Height > Height)
            throw new CliError($"the layer's visible pixels would take up {left},{top},{visible.Width},{visible.Height}, outside the {Width}x{Height} sprite; use another --at, or make room with \"pngcli resize\"");

        var characters = Characters();
        var added = AddCharacters(characters, Grid.Count(image, visible).Colors.Select(c => c.Color));
        string[] layerLines = [.. LayerLines(name, image, visible, (int)left, (int)top, characters)];
        if (typed != null)
            for (var row = 0; row < visible.Height; row++)
                layerLines[row + 1] = string.Concat(layerLines[row + 1].Select((c, i) => typed[visible.Top + row][visible.Left + i] is var own
                    && colors.TryGetValue(own, out var color) && color == Grid.Color(image.At(visible.Left + i, visible.Top + row)) ? own : c));
        if (replaced != null)
        {
            var all = text.Split('\n').ToList();
            var (header, rowEnd, lastEnd) = (all[replaced.Line - 1], all[replaced.Line - 1].EndsWith('\r') ? "\r" : "", all[replaced.Line + replaced.Image.Height - 1].EndsWith('\r') ? "\r" : "");
            all.RemoveRange(replaced.Line, replaced.Image.Height);
            all[replaced.Line - 1] = ChangeWord(header, 3, $"{left},{top}");
            all.InsertRange(replaced.Line, layerLines.Skip(1).Select((l, i) => l + (i == visible.Height - 1 ? lastEnd : rowEnd)));
            return InsertColors(all, added, lastColorLine > replaced.Line ? visible.Height - replaced.Image.Height : 0);
        }
        if (behind == null) return Append(added, layerLines);
        var lines = text.Split('\n').ToList();
        var line = Layer(behind).Line;
        var end = text.Contains("\r\n") ? "\r" : "";
        string[] inserted = [.. layerLines.Append("").Select(l => l + end)];
        lines.InsertRange(line - 1, inserted);
        return InsertColors(lines, added, lastColorLine > line ? inserted.Length : 0);
    }

    /// <summary>This sprite's text with a new layer in front: the visible part of another layer, grown on all sides, as an outline with a fill.</summary>
    /// <param name="limit">The part of the sprite to stay in. A side of it at the sprite's edge is no limit, so that a shape too big for the sprite is refused.</param>
    /// <param name="outline">A character of the sprite, or a color.</param>
    /// <param name="round">How round to make it, in percent, before it grows.</param>
    /// <param name="symmetrical">The sides to make alike before that, as Outline names them.</param>
    public string WithShape(string name, string from, int grow, Box? limit, string outline, string fill, int? round = null, string? symmetrical = null)
    {
        CheckNewName(name);
        var layer = Layer(from);
        if (layer.Image.Visible(layer.Image.Whole) is not { } visible) throw new CliError($"nothing is visible in layer \"{from}\"");
        var characters = Characters();
        var added = AddCharacters(characters, new[] { outline, fill }.Where(c => c.Length != 1).Select(VisibleColor).Distinct());
        var (outlineCharacter, fillCharacter) = (CharacterOf(outline), CharacterOf(fill));
        if (outlineCharacter == Grid.Transparent) throw new CliError("the outline can't be transparent; only the fill can");

        var pixels = new HashSet<(int X, int Y)>();
        for (var y = visible.Top; y < visible.Bottom; y++)
            for (var x = visible.Left; x < visible.Right; x++)
                if (layer.Image.At(x, y)[3] != 0) pixels.Add((layer.X + x, layer.Y + y));
        if (round != null || symmetrical != null)
        {
            // What is outside the box, such as the face below a helmet, has no say in the shape.
            pixels.RemoveWhere(p => IsCut(p.X, p.Y));
            if (pixels.Count == 0) throw new CliError($"no part of layer \"{from}\" is in box {limit}");
            if (symmetrical != null) pixels = Outline.Symmetrical(pixels, symmetrical);
            if (round is { } percent) pixels = Outline.Round(pixels, percent);
        }

        // One pixel of margin on each side, so that every pixel of the shape has neighbors.
        var (left, top) = (pixels.Min(p => p.X) - grow - 1, pixels.Min(p => p.Y) - grow - 1);
        var shape = new bool[pixels.Max(p => p.Y) - top + grow + 2, pixels.Max(p => p.X) - left + grow + 2];
        var (rows, columns) = (shape.GetLength(0), shape.GetLength(1));
        foreach (var (x, y) in pixels)
            for (var dy = -grow; dy <= grow; dy++)
                for (var dx = -grow; dx <= grow; dx++)
                    if (dx * dx + dy * dy <= grow * grow) shape[y - top + dy, x - left + dx] = true;

        var (minX, minY, maxX, maxY) = (int.MaxValue, int.MaxValue, int.MinValue, int.MinValue);
        for (var row = 0; row < rows; row++)
            for (var column = 0; column < columns; column++)
            {
                if (!shape[row, column]) continue;
                var (x, y) = (left + column, top + row);
                if (IsCut(x, y))
                    shape[row, column] = false;
                else (minX, minY, maxX, maxY) = (Math.Min(minX, x), Math.Min(minY, y), Math.Max(maxX, x), Math.Max(maxY, y));
            }
        if (maxX < minX) throw new CliError($"no part of the shape is in box {limit}");
        CheckRoom("the shape", new(minX, minY, maxX + 1 - minX, maxY + 1 - minY));

        return Append(added, Enumerable.Range(minY - top, maxY - minY + 1)
            .Select(row => string.Concat(Enumerable.Range(minX - left, maxX - minX + 1).Select(column =>
                !shape[row, column] ? Grid.Transparent
                : shape[row - 1, column] && shape[row + 1, column] && shape[row, column - 1] && shape[row, column + 1] ? fillCharacter : outlineCharacter)))
            .Prepend($"layer {name} at {minX},{minY}"));

        bool IsCut(int x, int y) => limit is { } box && ((x < box.Left && box.Left > 0) || (y < box.Top && box.Top > 0) || (x >= box.Right && box.Right < Width) || (y >= box.Bottom && box.Bottom < Height));
        char CharacterOf(string text) => text.Length != 1 ? characters[VisibleColor(text)] : GivenCharacter(text);
    }

    /// <summary>This sprite's text with pixels added to its sides, or taken away, and every layer where it was in the picture.</summary>
    public string Resized(int left, int top, int right, int bottom)
    {
        var (width, height) = (Width + left + right, Height + top + bottom);
        if (width is < 1 or > Image.MaxSide || height is < 1 or > Image.MaxSide) throw new CliError($"the sprite would be {width}x{height}; each side has to be 1 to {Image.MaxSide}");
        foreach (var layer in Layers)
            if (layer.Image.Visible(layer.Image.Whole) is { } box && new Box(layer.X + box.Left + left, layer.Y + box.Top + top, box.Width, box.Height) is var moved
                && ((moved.Left < 0 && left < 0) || (moved.Top < 0 && top < 0) || moved.Right > width || moved.Bottom > height))
                throw new CliError($"layer \"{layer.Name}\" would be cut off: its visible pixels would take up {moved} of {width}x{height}; take away less, or erase or move those pixels first");

        var lines = text.Split('\n');
        var size = Array.FindIndex(lines, l => Grid.Words(l).Length > 0);
        lines[size] = ChangeWord(lines[size], 1, $"{width},{height}");
        if ((left, top) != (0, 0))
            foreach (var layer in Layers) lines[layer.Line - 1] = ChangeWord(lines[layer.Line - 1], 3, $"{(long)layer.X + left},{(long)layer.Y + top}");
        return string.Join('\n', lines);
    }

    public void CheckNewName(string name)
    {
        if (Grid.Words(name) is not [var word] || word != name) throw new CliError($"a layer's name is one word, such as left-arm: \"{name}\"");
        if (Layers.Find(l => l.Name == name) is { } other) throw new CliError($"there already is a layer \"{name}\", on line {other.Line}; use another name, or delete that layer from the file first");
    }

    /// <summary>Gives the colors that have no character yet a free one, and returns their lines for the file.</summary>
    string[] AddCharacters(Dictionary<uint, char> characters, IEnumerable<uint> wanted)
    {
        var added = wanted.Where(c => !characters.ContainsKey(c)).ToArray();
        CheckColors(colors.Count - 1 + added.Length, "with this layer the sprite");
        foreach (var (color, character) in added.Zip(Grid.Characters.Where(c => !colors.ContainsKey(c)))) characters[color] = character;
        return [.. added.Select(c => ColorLine(characters[c], c))];
    }

    /// <summary>The text with colors added below the others and a layer added at the end.</summary>
    string Append(string[] colorLines, IEnumerable<string> layerLines)
    {
        var newLine = text.Contains("\r\n") ? "\r\n" : "\n";
        var result = InsertColors([.. text.Split('\n')], colorLines);
        if (!result.EndsWith('\n')) result += newLine;
        return result + newLine + string.Join(newLine, layerLines) + newLine;
    }

    static void CheckColors(int count, string what)
    {
        if (count > Grid.Characters.Length) throw new CliError($"{what} has {count} colors, and a sprite can hold {Grid.Characters.Length}; keep this art as a PNG");
    }

    static string ColorLine(char character, uint color) => $"{character} {Grid.Hex(color)}";

    static IEnumerable<string> LayerLines(string name, Image image, Box box, int x, int y, Dictionary<uint, char> characters) =>
        Enumerable.Range(box.Top, box.Height).Select(row => Grid.Row(image, box, row, characters)).Prepend($"layer {name} at {x},{y}");
}
