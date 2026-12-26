namespace PngCli.Commands;

static class RecolorCommand
{
    public static string Run(string[] argv)
    {
        var args = new Arguments("recolor", argv, 1, "from to map", more: argv.Contains("--map"));
        if (args.Get("map") is { } map)
        {
            if (args.Get("from") != null || args.Get("to") != null) throw new CliError("give --map, or --from and --to, not both");
            return RecolorFiles(args.Positional, new(map));
        }
        var edit = new LayerEdit(args.Positional[0]);
        var (sprite, box) = (edit.Sprite, edit.Box ?? edit.Sprite.Area);
        var (from, to) = (Color("from"), Color("to"));
        if (from == $"{Grid.Transparent}") throw new CliError("--from can't be transparent; use \"pngcli fill\" to color transparent pixels");
        var used = Used((x, y) => box.Holds(x, y)).ToHashSet();
        var old = sprite.CharactersOf(from).Where(used.Contains).ToArray();
        if (old.Length == 0) throw new CliError($"{from} is not used in {args.Positional[0]}; it has {(used.Count == 0 ? "no visible pixels" : string.Join(' ', used.Order()))}");

        // A character that nothing else uses is the part's own already, and changing its color changes one line.
        if (to.Length != 1)
        {
            var elsewhere = sprite.Layers.Where(l => l.Name != edit.Name).SelectMany(l => Characters(sprite.PixelsOf(l), sprite.Area)).Concat(Used((x, y) => !box.Holds(x, y))).ToHashSet();
            if (!old.Any(elsewhere.Contains))
            {
                sprite.CharacterFor(to);
                throw new CliError($"only this part uses {string.Join(" and ", old.Select(c => $"\"{c}\""))}, so no other character is needed; write {to} as the color on {string.Join(" and ", old.Select(c => $"line {sprite.ColorLineOf(c)}"))} of the file");
            }
        }

        var character = to.Length == 1 ? edit.Character(to) : edit.OwnCharacter(to);
        for (var y = box.Top; y < box.Bottom; y++)
            for (var x = box.Left; x < box.Right; x++)
                if (old.Contains(edit.Pixels[x, y])) edit.Pixels[x, y] = character;
        return edit.Save($",\"character\":\"{(character is '"' or '\\' ? "\\" : "")}{character}\"");

        string Color(string option) => args.Get(option) ?? throw new CliError($"--{option} is needed: a character of the sprite, or a color as RRGGBB or RRGGBBAA");
        IEnumerable<char> Used(Func<int, int, bool> where) => Characters(edit.Pixels, sprite.Area, where);
    }

    /// <summary>Changes the color lists of whole sprites, so no row changes.</summary>
    static string RecolorFiles(List<string> files, ColorMap map)
    {
        if (files.Find(f => !File.Exists(f) && Picture.FileEnd(f) is >= 0 and var end && end < f.Length) is { } part)
            throw new CliError($"--map recolors whole files; give {part[..Picture.FileEnd(part)]}, or use --from and --to for a layer or a box");
        var edits = files.DistinctBy(Path.GetFullPath, StringComparer.OrdinalIgnoreCase).Select(f => (File: f, Edit: Sprite.LoadToEdit(f).WithColors(map))).ToArray();
        var missing = map.Old.Except(edits.SelectMany(e => e.Edit.Found)).Select(Grid.Hex).ToArray();
        if (missing.Length > 0) throw new CliError($"{string.Join(" and ", missing)} is in none of the files, so nothing was changed; \"pngcli palette\" lists the colors of a file");

        Sprite.Replace([.. edits.Where(e => e.Edit.Found.Length > 0).Select(e => (e.File, e.Edit.Text))]);
        var lines = edits.Select(e => $"{e.File}: {e.Edit.Found.Length} color(s) changed" + (map.Old.Except(e.Edit.Found).ToArray() is { Length: > 0 } others ? $", without {string.Join(' ', others.Select(Grid.Hex))}" : ""));
        return string.Join('\n', lines.Append(map.Shading()));
    }

    static IEnumerable<char> Characters(LayerPixels pixels, Box area, Func<int, int, bool>? where = null)
    {
        for (var y = area.Top; y < area.Bottom; y++)
            for (var x = area.Left; x < area.Right; x++)
                if (pixels.IsVisible(x, y) && where?.Invoke(x, y) != false) yield return pixels[x, y];
    }
}
