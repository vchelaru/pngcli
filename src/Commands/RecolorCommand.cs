namespace PngCli.Commands;

static class RecolorCommand
{
    public static string Run(string[] argv)
    {
        var args = new Arguments("recolor", argv, 1, "from to box out", repeatable: "map", more: argv.Contains("--map"), flags: "replace");
        var isFrames = args.Positional.Exists(p => Animation.FileEnd(p) >= 0);
        ColorMap[] maps = [.. args.All("map").Select(m => new ColorMap(m))];
        if (maps.Length > 0)
        {
            if (args.Get("from") != null || args.Get("to") != null) throw new CliError("give --map, or --from and --to, not both");
            if (isFrames) return RecolorFrames(args.Positional, maps, args.Get("box"), args.Get("out") ?? throw new CliError("--out <new.png> is needed for frames; the recolored sheet goes there, and an animation file that shows it next to it"), args.Has("replace"));
            if (args.Get("out") != null || args.Has("replace")) throw new CliError($"--out and --replace are for frames of an animation; a {Sprite.Extension} is changed itself");
            if (Array.Find(maps, m => m.Box != null) is { Box: { } own }) throw new CliError($"a box in --map is for frames of an animation; for a {Sprite.Extension}, write it after the file: {args.Positional[0]}:{own}");
            return RecolorFiles(args.Positional, new(maps), args.Get("box"));
        }
        if (isFrames) throw new CliError($"frames of an animation are recolored with --map \"<old>=<new>,...\" --out <new.png>: {args.Positional[0]}");
        if (args.Get("out") != null || args.Has("replace")) throw new CliError("--out and --replace are for frames of an animation, with --map");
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
        var places = new List<(string Name, IReadOnlySet<uint> Colors)>();
        foreach (var (target, file, layer, given) in parts)
        {
            // Several parts of one file change it one after the other.
            var path = Path.GetFullPath(file);
            var sprite = sprites.TryGetValue(path, out var changed) ? changed : Sprite.LoadToEdit(file);
            if (layer != null) sprite.Layer(layer);
            var area = given == null ? sprite.Area : Box.Parse(given);
            if (!sprite.Area.Holds(area)) throw new CliError($"box {area} is outside the {sprite.Width}x{sprite.Height} sprite {file}");
            var (text, found) = layer == null && given == null ? sprite.WithColors(map) : sprite.WithColors(map, layer, area);
            places.AddRange(sprite.ColorsOf(layer, area).Select(l => ($"{file}#{l.Layer}", l.Colors)));
            sprites[path] = sprite.With(text, file);
            results.Add((target, found));
        }
        var missing = map.Old.Except(results.SelectMany(r => r.Found)).Select(Grid.Hex).ToArray();
        if (missing.Length > 0) throw new CliError($"{string.Join(" and ", missing)} is in none of the {(parts.All(p => p.Layer == null && p.Box == null) ? "files" : "parts")}, so nothing was changed; \"pngcli palette\" lists the colors of a file");

        Sprite.Replace([.. sprites.Where(s => s.Value.IsChanged).Select(s => (s.Key, s.Value.Text))]);
        var lines = results.Select(r => $"{r.Target}: {r.Found.Length} color(s) changed" + (map.Old.Except(r.Found).ToArray() is { Length: > 0 } others ? $", without {string.Join(' ', others.Select(Grid.Hex))}" : ""));
        return string.Join('\n', lines.Concat(map.Shading(places).DefaultIfEmpty(ColorMap.Kept)));
    }

    /// <summary>Changes colors in the boxes that frames of an animation show, on a copy of their sheet, and writes a copy of the animation file that shows it.</summary>
    static string RecolorFrames(List<string> targets, ColorMap[] maps, string? box, string output, bool replaces)
    {
        if (box != null) throw new CliError($"write the box in the --map it is for, counted from each frame's corner, as --map \"<old>=<new>:{box}\"");
        var files = new ReadFiles();
        if (targets.Find(t => Animation.FileEnd(t) < 0) is { } other) throw new CliError($"give frames of an animation or {Sprite.Extension} files, not both: {other}");
        var names = targets.Select(t => (File: t[..Animation.FileEnd(t)], Frames: t[Animation.FileEnd(t)..].TrimStart('#'))).ToArray();
        var file = names[0].File;
        if (Array.Find(names, n => Path.GetFullPath(n.File) != Path.GetFullPath(file)).File is { } second) throw new CliError($"the frames are of one animation file, because one new file is made from it: {file} and {second}");
        var animation = files.Animation(file);
        var frames = names.SelectMany(n => animation.Find(n.Frames)).Distinct().ToArray();
        var sheetFile = frames[0].Image;
        if (Array.Find(frames, f => f.Image != sheetFile) is { } far) throw new CliError($"{far.Name} is on {far.Image}, and {frames[0].Name} on {sheetFile}; give only frames of one sheet");

        Image.CheckOutput(output, sheetFile);
        var newFile = Path.ChangeExtension(output, Path.GetExtension(file));
        if (Path.GetFullPath(newFile).Equals(Path.GetFullPath(file), StringComparison.OrdinalIgnoreCase)) throw new CliError($"{newFile} is the animation itself; give --out another name, because the new animation file is named after it");
        var text = animation.WithTexture(newFile, frames, output);
        if (File.Exists(newFile) && !replaces && !File.ReadAllBytes(newFile).AsSpan().SequenceEqual(text)) throw new CliError($"{newFile} already exists and has something else in it; add --replace to write over it, or give --out another name");

        var boxes = frames.Select(f => (f.Name, Picture.Of(f, file, files).Box)).DistinctBy(f => f.Box).ToArray();
        var before = files.Image(sheetFile);
        var after = before.Part(before.Whole);
        var found = maps.Select(_ => new HashSet<uint>()).ToArray();
        // Boxes can overlap, and a map's box is counted from each frame, so two frames could want other colors for one pixel.
        var wanted = new Dictionary<(int X, int Y), (uint Color, string Frame)>();
        foreach (var (name, frame) in boxes)
            for (var y = 0; y < frame.Height; y++)
                for (var x = 0; x < frame.Width; x++)
                {
                    var pixel = (X: frame.Left + x, Y: frame.Top + y);
                    var old = Grid.Color(before.At(pixel.X, pixel.Y));
                    var map = Array.FindIndex(maps, m => m.New(old) != null && m.Box?.Holds(x, y) != false);
                    var color = map < 0 ? old : maps[map].New(old)!.Value;
                    if (map >= 0) found[map].Add(old);
                    if (!wanted.TryAdd(pixel, (color, name)) && wanted[pixel] is var first && first.Color != color)
                        throw new CliError($"{first.Frame} and {name} both show pixel {pixel.X},{pixel.Y} of the sheet, and the box in --map gives it {Grid.Hex(first.Color)} in one and {Grid.Hex(color)} in the other; give only one of them, or a box that treats both alike");
                    if (map < 0) continue;
                    var target = after.At(pixel.X, pixel.Y);
                    (target[0], target[1], target[2], target[3]) = ((byte)(color >> 24), (byte)(color >> 16), (byte)(color >> 8), (byte)color);
                }
        for (var i = 0; i < maps.Length; i++)
            if (maps[i].Old.Except(found[i]).Select(Grid.Hex).ToArray() is { Length: > 0 } missing)
                throw new CliError($"{string.Join(" and ", missing)} of --map {i + 1} is in none of the frames{(maps[i].Box is { } part ? $" in box {part}" : "")}, or an earlier --map has it, so nothing was written; \"pngcli palette\" lists the colors of an image");

        after.Write(output);
        File.WriteAllBytes(newFile, text);
        var lines = new List<string> { $"{output}: {boxes.Length} box(es) of {frames.Length} frame(s) recolored", $"{newFile}: these frames show it, and the rest is as in {file}" };
        var left = animation.Find("").Except(frames).GroupBy(f => f.Chain).Select(c => $"{c.Key} ({c.Count()})").ToArray();
        if (left.Length > 0) lines.Add($"NOT GIVEN, so these still have the old colors: {string.Join(", ", left)}");
        return string.Join('\n', lines.Concat(maps.SelectMany((m, i) => m.Shading([($"--map {i + 1}", found[i])])).DefaultIfEmpty(ColorMap.Kept)));
    }

    static IEnumerable<char> Characters(LayerPixels pixels, Box area, Func<int, int, bool>? where = null)
    {
        for (var y = area.Top; y < area.Bottom; y++)
            for (var x = area.Left; x < area.Right; x++)
                if (pixels.IsVisible(x, y) && where?.Invoke(x, y) != false) yield return pixels[x, y];
    }
}
