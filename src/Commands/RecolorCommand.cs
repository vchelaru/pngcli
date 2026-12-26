namespace PngCli.Commands;

static class RecolorCommand
{
    public static string Run(string[] argv)
    {
        var args = new Arguments("recolor", argv, 1, "from to map box", more: argv.Contains("--map"));
        if (args.Get("map") is { } map)
        {
            if (args.Get("from") != null || args.Get("to") != null) throw new CliError("give --map, or --from and --to, not both");
            return RecolorFiles(args.Positional, new(map), args.Get("box"));
        }
        if (args.Get("box") is { } given) throw new CliError($"--box is for --map; without it, write the box after the layer: {args.Positional[0]}:{given}");
        var edit = new LayerEdit(args.Positional[0]);
        var (sprite, box) = (edit.Sprite, edit.Box ?? edit.Sprite.Area);
        var (from, to) = (Color("from"), Color("to"));
        if (from == $"{Grid.Transparent}") throw new CliError("--from can't be transparent; use \"pngcli fill\" to color transparent pixels");
        var used = Used((x, y) => box.Holds(x, y)).ToHashSet();
        var old = sprite.CharactersOf(from).Where(used.Contains).ToArray();
        if (old.Length == 0) throw new CliError($"{from} is not used in {args.Positional[0]}; it has {(used.Count == 0 ? "no visible pixels" : string.Join(' ', used.Order()))}");

        // A character that nothing else uses is the part's own already, so only its line in the color list changes.
        if (to.Length != 1)
        {
            var elsewhere = sprite.Layers.Where(l => l.Name != edit.Name).SelectMany(l => Characters(sprite.PixelsOf(l), sprite.Area)).Concat(Used((x, y) => !box.Holds(x, y))).ToHashSet();
            if (!old.Any(elsewhere.Contains)) return edit.SaveColor(old, to, box);
        }

        var character = to.Length == 1 ? edit.Character(to) : edit.OwnCharacter(to);
        for (var y = box.Top; y < box.Bottom; y++)
            for (var x = box.Left; x < box.Right; x++)
                if (old.Contains(edit.Pixels[x, y])) edit.Pixels[x, y] = character;
        return edit.Save(LayerEdit.Json(character));

        string Color(string option) => args.Get(option) ?? throw new CliError($"--{option} is needed: a character of the sprite, or a color as RRGGBB or RRGGBBAA");
        IEnumerable<char> Used(Func<int, int, bool> where) => Characters(edit.Pixels, sprite.Area, where);
    }

    /// <summary>Changes colors in sprites, or in a layer or a box of them. A whole sprite only gets another color list, so no row changes.</summary>
    static string RecolorFiles(List<string> targets, ColorMap map, string? box)
    {
        var parts = targets.Select(t =>
        {
            var (file, layer, own) = Picture.Split(t);
            if (own != null && box != null) throw new CliError($"give the box once, as --box or after the file: {t}");
            return (Text: t, File: file, Layer: layer, Box: own ?? box);
        }).DistinctBy(p => (Path.GetFullPath(p.File).ToUpperInvariant(), p.Layer, p.Box)).ToArray();

        var sprites = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        var results = new List<(string Target, uint[] Found)>();
        foreach (var (target, file, layer, given) in parts)
        {
            // Several parts of one file change it one after the other.
            var path = Path.GetFullPath(file);
            var sprite = sprites.TryGetValue(path, out var changed) ? changed : Sprite.LoadToEdit(file);
            if (layer != null) sprite.Layer(layer);
            var area = given == null ? sprite.Area : Box.Parse(given);
            if (!sprite.Area.Holds(area)) throw new CliError($"box {area} is outside the {sprite.Width}x{sprite.Height} sprite {file}");
            var (text, found) = layer == null && given == null ? sprite.WithColors(map) : sprite.WithColors(map, layer, area);
            sprites[path] = sprite.With(text, file);
            results.Add((target, found));
        }
        var missing = map.Old.Except(results.SelectMany(r => r.Found)).Select(Grid.Hex).ToArray();
        if (missing.Length > 0) throw new CliError($"{string.Join(" and ", missing)} is in none of the {(parts.All(p => p.Layer == null && p.Box == null) ? "files" : "parts")}, so nothing was changed; \"pngcli palette\" lists the colors of a file");

        Sprite.Replace([.. sprites.Where(s => s.Value.IsChanged).Select(s => (s.Key, s.Value.Text))]);
        var lines = results.Select(r => $"{r.Target}: {r.Found.Length} color(s) changed" + (map.Old.Except(r.Found).ToArray() is { Length: > 0 } others ? $", without {string.Join(' ', others.Select(Grid.Hex))}" : ""));
        return string.Join('\n', lines.Append(map.Shading()));
    }

    static IEnumerable<char> Characters(LayerPixels pixels, Box area, Func<int, int, bool>? where = null)
    {
        for (var y = area.Top; y < area.Bottom; y++)
            for (var x = area.Left; x < area.Right; x++)
                if (pixels.IsVisible(x, y) && where?.Invoke(x, y) != false) yield return pixels[x, y];
    }
}
