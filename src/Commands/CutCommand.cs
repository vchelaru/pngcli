namespace PngCli.Commands;

static class CutCommand
{
    record Piece(string Name, Image Image, string? Text)
    {
        public string File => Name + (Text != null ? Sprite.Extension : ".png");
    }

    public static string Run(string[] argv)
    {
        var args = new Arguments("cut", argv, 3, "empty", output: 2);
        var (imageFile, boxFile, output) = (args.Positional[0], args.Positional[1], args.Positional[2]);
        if (!SpriteSheet.IsSheet(output)) throw new CliError($"the output must be a {SpriteSheet.Extension}: {output}");
        SpriteCommand.CheckNew(output);
        var sheet = Image.Read(imageFile);
        var isAnimation = Animation.FileEnd(boxFile) >= 0;
        var listed = isAnimation ? null : ListedEmpty(boxFile);
        if (listed != null && args.Get("empty") != null) throw new CliError($"{boxFile} has an \"{Empty.Word}\" line; change that, or take it out to use --empty");
        var empty = listed ?? (args.Get("empty") is { } given ? Empty.Parse(given) : []);
        var image = Empty.Clear(sheet, empty);

        var pieces = new Dictionary<string, Piece>(StringComparer.OrdinalIgnoreCase);
        var boxes = new List<(string Where, string Name, Box Box)>();
        foreach (var (where, name, box) in isAnimation ? ReadFrames(boxFile, imageFile) : ReadBoxes(boxFile))
        {
            if (!box.FitsIn(image)) throw Error($"box {box} is outside the {image.Width}x{image.Height} image {imageFile}");
            // The characters Windows refuses, so a cut sheet works on every system.
            if (name.Split('/').Any(p => p.Trim(' ', '.') == "" || p.IndexOfAny([':', '*', '?', '"', '<', '>', '|']) >= 0))
                throw Error($"\"{name}\" can't be a file name; use a name such as head or player/head");
            if (boxes.Find(b => b.Box.Overlaps(box)) is { Where: not null } other) throw Error($"{name} at {box} overlaps {other.Name} at {other.Box}, on {other.Where}");

            var part = image.Part(box);
            if (!pieces.TryGetValue(name, out var piece)) pieces[name] = new(name, part, Grid.Count(part, part.Whole).Colors.Length > Grid.Characters.Length ? null : Sprite.Create(part, part.Whole));
            else if (!part.LooksLike(piece.Image)) throw Error($"{name} already is another picture, on {boxes.First(b => b.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Where}; the same name is only for the same pixels");
            boxes.Add((where, name, box));

            CliError Error(string message) => new($"{boxFile} {where}: {message}");
        }
        if (boxes.Count == 0) throw new CliError($"{boxFile}: no boxes");

        var folder = Path.GetDirectoryName(Path.GetFullPath(output))!;
        foreach (var piece in pieces.Values)
            if (File.Exists(Path.Combine(folder, piece.File))) throw new CliError($"{Path.Combine(folder, piece.File)} already exists; delete it first to make it anew");
        foreach (var piece in pieces.Values)
        {
            var path = Path.Combine(folder, piece.File);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if (piece.Text != null) File.WriteAllText(path, piece.Text);
            else piece.Image.Write(path);
        }
        File.WriteAllText(output, $"size {image.Width},{image.Height}\n\n{string.Concat(boxes.Select(b => $"{pieces[b.Name].File} at {b.Box.Left},{b.Box.Top}\n"))}");

        var enclosed = empty.Length == 0 ? "" : "," + SpriteCommand.Enclosed(pieces.Keys.Select(n => (n, sheet, boxes.First(b => b.Name.Equals(n, StringComparison.OrdinalIgnoreCase)).Box)), empty);

        // What is left once every box is blanked is in none of them.
        if (image == sheet) image = new(sheet.Width, sheet.Height, [.. sheet.Pixels]);
        foreach (var (_, _, box) in boxes) new Image(box.Width, box.Height).CopyTo(image, box.Left, box.Top);
        var outside = Grid.Count(image, image.Whole).Colors.Sum(c => c.Count);
        var bounds = image.Visible(image.Whole) is { } left ? $"\"{left}\"" : "null";
        var hidden = pieces.Values.Where(p => p.Text != null).Sum(p => Grid.Count(p.Image, p.Image.Whole).Hidden);
        return $$"""{"placed":{{boxes.Count}},"sprites":{{pieces.Values.Count(p => p.Text != null)}},"pngs":{{pieces.Values.Count(p => p.Text == null)}},"outsidePixels":{{outside}},"outsideBounds":{{bounds}},"hiddenColorPixels":{{hidden}}{{enclosed}}}""";
    }

    /// <summary>The colors of the list's "empty" line, or null when it has none.</summary>
    static uint[]? ListedEmpty(string file)
    {
        if (!File.Exists(file)) throw new CliError($"file not found: {file}");
        var lines = File.ReadAllLines(file);
        return Array.FindIndex(lines, IsEmptyLine) is >= 0 and var i ? Empty.Parse(lines[i].Trim()[Empty.Word.Length..].Trim()) : null;
    }

    /// <summary>Whether it is the list of background colors, and not a sprite that has that name.</summary>
    static bool IsEmptyLine(string line) => Grid.Words(line) is [Empty.Word, _, ..] and var words && words[1..].All(w => Grid.ParseColor(w) != null);

    static IEnumerable<(string Where, string Name, Box Box)> ReadBoxes(string file)
    {
        var lines = File.ReadAllLines(file);
        for (var i = 0; i < lines.Length; i++)
        {
            var (line, text) = (i + 1, lines[i].Trim());
            if (text == "" || text.StartsWith(BoxesCommand.Note, StringComparison.Ordinal) || IsEmptyLine(text)) continue;
            var space = text.LastIndexOf(' ');
            if (space < 0) throw Grid.Error(file, line, $"expected \"<name> x,y,w,h\", such as \"head 0,0,32,48\": {text}");
            Box box;
            try { box = Box.Parse(text[(space + 1)..]); }
            catch (CliError e) { throw Grid.Error(file, line, e.Message); }
            yield return ($"line {line}", text[..space].Trim().Replace('\\', '/'), box);
        }
    }

    /// <summary>The frames that are on this image. Art that several frames show is cut once, for the first of them.</summary>
    static IEnumerable<(string Where, string Name, Box Box)> ReadFrames(string text, string imageFile)
    {
        var end = Animation.FileEnd(text);
        var frames = new Animation(text[..end]).Find(text[end..].TrimStart('#'));
        var here = frames.Where(f => Path.GetFullPath(f.Image).Equals(Path.GetFullPath(imageFile), StringComparison.OrdinalIgnoreCase)).ToArray();
        if (here.Length == 0) throw new CliError($"none of the frames is on {imageFile}; they are on {string.Join(", ", frames.Select(f => f.Image).Distinct())}");
        return here.DistinctBy(f => f.Box).Select(f => ($"frame {f.Name}", f.Name, f.Box));
    }
}
