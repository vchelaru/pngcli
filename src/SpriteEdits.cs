namespace PngCli;

/// <summary>What changing the pixels of a layer needs from its sprite.</summary>
partial class Sprite
{
    /// <summary>All of the sprite, from the layer that starts furthest to the left of it and above it.</summary>
    public Box Area { get; private set; }

    public string LayerNames => Layers.Count == 0 ? "none" : string.Join(", ", Layers.Select(l => l.Name));

    /// <summary>The rows of a layer, without the numbers that can be in front of them.</summary>
    IEnumerable<string> RowsOf(SpriteLayer layer) => text.Split('\n').Skip(layer.Line).Take(layer.Image.Height).Select(l => Grid.Words(l)[^1]);

    /// <param name="margin">Pixels of room around the sprite.</param>
    public LayerPixels PixelsOf(SpriteLayer layer, int margin = 0)
    {
        var pixels = new LayerPixels(Area, margin);
        foreach (var (row, y) in RowsOf(layer).Select((r, i) => (r, layer.Y + i)))
            for (var x = 0; x < row.Length; x++)
                if (row[x] != Grid.Transparent) pixels[layer.X + x, y] = row[x];
        return pixels;
    }

    /// <summary>Refuses something that sticks out of the sprite, with the "resize" that makes room.</summary>
    public void CheckRoom(string what, Box box)
    {
        var missing = new[] { ("left", box.Left < Area.Left ? -box.Left : 0), ("top", box.Top < Area.Top ? -box.Top : 0), ("right", box.Right - Width), ("bottom", box.Bottom - Height) }.Where(s => s.Item2 > 0).Select(s => $" --{s.Item1} {s.Item2}").ToArray();
        if (missing.Length > 0) throw new CliError($"{what} sticks out of the {Width}x{Height} sprite; first make room with \"pngcli resize <file>{string.Concat(missing)}\", then add the same left and top to every x,y you give");
    }

    /// <summary>The character for a color, given as a character of the sprite or as RRGGBB, and the line to add when the sprite lacks the color.</summary>
    public (char Character, string[] Added) CharacterFor(string color)
    {
        if (color.Length == 1) return (GivenCharacter(color), []);
        var characters = Characters();
        var added = AddCharacters(characters, [VisibleColor(color)]);
        return (characters[VisibleColor(color)], added);
    }

    /// <summary>A free character for a color, whether or not the sprite has the color, and its line for the file.</summary>
    public (char Character, string Line) NewCharacterFor(string color, string note)
    {
        var characters = new Dictionary<uint, char>();
        var line = AddCharacters(characters, [VisibleColor(color)])[0];
        return (characters[VisibleColor(color)], $"{line} {note}");
    }

    /// <summary>The characters that stand for a color given as a character of the sprite or as RRGGBB.</summary>
    public char[] CharactersOf(string color) => color.Length == 1 ? [GivenCharacter(color)] : [.. colors.Where(c => c.Value == VisibleColor(color)).Select(c => c.Key)];

    /// <summary>The line of the color list that has a character.</summary>
    public int ColorLineOf(char character) =>
        Array.FindLastIndex(text.Split('\n'), lastColorLine - 1, l => Grid.Words(l) is [var word, var color, ..] && word == $"{character}" && Grid.ParseColor(color) != null) + 1;

    /// <summary>This sprite's text with other colors in its color list, and the old ones that it has.</summary>
    public (string Text, uint[] Found) WithColors(ColorMap map)
    {
        var lines = text.Split('\n');
        foreach (var (character, color) in colors)
        {
            if (map.New(color) is not { } to) continue;
            ChangeColor(lines, character, to);
        }
        return (string.Join('\n', lines), [.. map.Old.Where(colors.ContainsValue)]);
    }

    /// <summary>This sprite's text with other colors for some characters.</summary>
    public string WithColor(IEnumerable<char> characters, string color)
    {
        var lines = text.Split('\n');
        foreach (var character in characters) ChangeColor(lines, character, VisibleColor(color));
        return string.Join('\n', lines);
    }

    void ChangeColor(string[] lines, char character, uint to)
    {
        var index = ColorLineOf(character) - 1;
        // The note behind the color can hold the same text.
        var (line, old) = (lines[index], Grid.Words(lines[index])[1]);
        var start = line.IndexOf(old, line.IndexOf(character) + 1, StringComparison.Ordinal);
        lines[index] = line[..start] + Grid.Hex(to) + line[(start + old.Length)..];
    }

    /// <summary>This sprite's text with other colors in a box of its layers, and the old ones that were there.</summary>
    /// <param name="layerName">Null for every layer.</param>
    public (string Text, uint[] Found) WithColors(ColorMap map, string? layerName, Box box)
    {
        var lines = text.Split('\n');
        var (inside, outside) = (new HashSet<char>(), new HashSet<char>());
        ForEachPixel((layer, x, y, c) => (IsPart(layer, x, y) ? inside : outside).Add(c));
        var changing = inside.Where(c => map.New(colors[c]) != null).ToArray();

        // A character that only this part has can change its color. The others need one that has the new color.
        var now = new Dictionary<char, uint>(colors);
        foreach (var c in changing.Where(c => !outside.Contains(c)))
        {
            now[c] = map.New(colors[c])!.Value;
            ChangeColor(lines, c, now[c]);
        }
        var (changes, added) = (new Dictionary<char, char>(), new List<string>());
        foreach (var c in changing.Where(outside.Contains))
        {
            var color = map.New(colors[c])!.Value;
            var character = now.FirstOrDefault(n => n.Value == color).Key;
            if (character == default)
            {
                CheckColors(now.Count, "with these colors the sprite");
                character = Grid.Characters.First(free => !now.ContainsKey(free));
                now[character] = color;
                added.Add(ColorLine(character, color));
            }
            changes[c] = character;
        }
        foreach (var layer in Layers)
            for (var row = 0; row < layer.Image.Height; row++)
            {
                var pixels = Grid.Words(lines[layer.Line + row])[^1];
                var changed = string.Concat(pixels.Select((c, i) => changes.TryGetValue(c, out var to) && IsPart(layer, layer.X + i, layer.Y + row) ? to : c));
                if (changed != pixels) lines[layer.Line + row] = ChangeWord(lines[layer.Line + row], ^1, changed);
            }
        return (InsertColors([.. lines], added), [.. map.Old.Where(o => inside.Any(c => colors[c] == o))]);

        bool IsPart(SpriteLayer layer, int x, int y) => (layerName == null || layer.Name == layerName) && box.Holds(x, y);
        void ForEachPixel(Action<SpriteLayer, int, int, char> action)
        {
            foreach (var layer in Layers)
                foreach (var (row, y) in RowsOf(layer).Select((r, i) => (r, i)))
                    for (var i = 0; i < row.Length; i++)
                        if (row[i] != Grid.Transparent) action(layer, layer.X + i, layer.Y + y, row[i]);
        }
    }

    /// <summary>The colors that each layer has in a box.</summary>
    /// <param name="layerName">Null for every layer.</param>
    public IEnumerable<(string Layer, IReadOnlySet<uint> Colors)> ColorsOf(string? layerName, Box box) => Layers.Where(l => layerName == null || l.Name == layerName)
        .Select(l => (l.Name, (IReadOnlySet<uint>)RowsOf(l).SelectMany((r, y) => r.Where((_, x) => box.Holds(l.X + x, l.Y + y))).Select(c => colors[c]).ToHashSet()));

    char GivenCharacter(string text) => colors.ContainsKey(text[0]) ? text[0]
        : throw new CliError($"\"{text}\" has no color in the sprite; add it below \"{Grid.ColorsLine}\", or give the color itself as RRGGBB");

    static uint VisibleColor(string text) => Grid.ParseColor(text) is { } color && (color & 0xFF) != 0 ? color
        : throw new CliError($"expected a character of the sprite, or a color as RRGGBB or RRGGBBAA that isn't fully transparent: \"{text}\"");

    /// <summary>
    /// This sprite's text with other pixels in a layer. Only rows that differ change. The rows get longer or more only when a pixel
    /// is outside them, and never fewer or shorter, because that would change all of them.
    /// </summary>
    /// <param name="layer">Null to add the layer in front.</param>
    public string WithPixels(SpriteLayer? layer, string name, LayerPixels pixels, IReadOnlyCollection<string> colorLines)
    {
        var box = pixels.Visible(Area);
        if (layer == null)
        {
            var visible = box ?? throw new CliError($"layer \"{name}\" would have nothing in it");
            return Append([.. colorLines], Enumerable.Range(visible.Top, visible.Height).Select(y => Row(visible, y)).Prepend($"layer {name} at {visible.Left},{visible.Top}"));
        }

        var old = new Box(layer.X, layer.Y, layer.Image.Width, layer.Image.Height);
        var area = box is not { } b ? old : FromSides(Math.Min(old.Left, b.Left), Math.Min(old.Top, b.Top), Math.Max(old.Right, b.Right), Math.Max(old.Bottom, b.Bottom));
        var lines = text.Split('\n');
        var end = lines[layer.Line - 1].EndsWith('\r') ? "\r" : "";
        var rows = Enumerable.Range(area.Top, area.Height).Select(y => y < old.Top || y >= old.Bottom ? Row(area, y) + end : ChangeWord(lines[layer.Line + y - old.Top], ^1, Row(area, y))).ToList();
        // The last line of a file may have no line end; a row added below it takes over.
        if (layer.Line + old.Height == lines.Length && area.Bottom > old.Bottom && end != "")
        {
            rows[old.Bottom - 1 - area.Top] += end;
            rows[^1] = rows[^1][..^1];
        }
        if ((area.Left, area.Top) != (old.Left, old.Top)) lines[layer.Line - 1] = ChangeWord(lines[layer.Line - 1], 3, $"{area.Left},{area.Top}");
        return InsertColors([.. lines[..layer.Line], .. rows, .. lines[(layer.Line + old.Height)..]], colorLines, lastColorLine > layer.Line ? rows.Count - old.Height : 0);

        string Row(Box box, int y) => string.Concat(Enumerable.Range(box.Left, box.Width).Select(x => pixels[x, y]));
        static Box FromSides(int left, int top, int right, int bottom) => new(left, top, right - left, bottom - top);
    }

    /// <summary>A line with another word in it. The spaces around the word stay.</summary>
    static string ChangeWord(string line, Index word, string value)
    {
        var old = Grid.Words(line)[word];
        var start = line.LastIndexOf(old, StringComparison.Ordinal);
        return line[..start] + value + line[(start + old.Length)..];
    }

    /// <param name="moved">How many lines further down the color list is than in the file.</param>
    string InsertColors(List<string> lines, IReadOnlyCollection<string> colorLines, int moved = 0)
    {
        var end = lines[lastColorLine + moved - 1].EndsWith('\r') ? "\r" : "";
        lines.InsertRange(lastColorLine + moved, colorLines.Select(l => l + end));
        return string.Join('\n', lines);
    }
}
