namespace PngCli.Commands;

static class CutCommand
{
    record Piece(string Name, Image Image, string? Text)
    {
        public string File => Name + (Text != null ? Sprite.Extension : ".png");
    }

    public static string Run(string[] argv)
    {
        var args = new Arguments("cut", argv, 3, output: 2);
        var (imageFile, boxFile, output) = (args.Positional[0], args.Positional[1], args.Positional[2]);
        if (!SpriteSheet.IsSheet(output)) throw new CliError($"the output must be a {SpriteSheet.Extension}: {output}");
        SpriteCommand.CheckNew(output);
        var image = Image.Read(imageFile);
        if (!File.Exists(boxFile)) throw new CliError($"file not found: {boxFile}");

        var pieces = new Dictionary<string, Piece>(StringComparer.OrdinalIgnoreCase);
        var boxes = new List<(int Line, string Name, Box Box)>();
        var lines = File.ReadAllLines(boxFile);
        for (var i = 0; i < lines.Length; i++)
        {
            var (line, text) = (i + 1, lines[i].Trim());
            if (text == "") continue;
            var space = text.LastIndexOf(' ');
            if (space < 0) throw Grid.Error(boxFile, line, $"expected \"<name> x,y,w,h\", such as \"head 0,0,32,48\": {text}");
            var (name, box) = (text[..space].Trim().Replace('\\', '/'), default(Box));
            try
            {
                box = Box.Parse(text[(space + 1)..]);
                box.CheckInside(image, imageFile);
            }
            catch (CliError e) { throw Grid.Error(boxFile, line, e.Message); }
            // The characters Windows refuses, so a cut sheet works on every system.
            if (name.Split('/').Any(p => p.Trim(' ', '.') == "" || p.IndexOfAny([':', '*', '?', '"', '<', '>', '|']) >= 0))
                throw Grid.Error(boxFile, line, $"\"{name}\" can't be a file name; use a name such as head or player/head");
            if (boxes.Find(b => b.Box.Overlaps(box)) is { Line: > 0 } other) throw Grid.Error(boxFile, line, $"{name} at {box} overlaps {other.Name} at {other.Box}, on line {other.Line}");

            var part = image.Part(box);
            if (!pieces.TryGetValue(name, out var piece)) pieces[name] = new(name, part, Grid.Count(part, part.Whole).Colors.Length > Grid.Characters.Length ? null : Sprite.Create(part, part.Whole));
            else if (!part.LooksLike(piece.Image)) throw Grid.Error(boxFile, line, $"{name} already is another picture, on line {boxes.First(b => b.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Line}; the same name is only for the same pixels");
            boxes.Add((line, name, box));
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

        // What is left once every box is blanked is in none of them.
        foreach (var (_, _, box) in boxes) new Image(box.Width, box.Height).CopyTo(image, box.Left, box.Top);
        var outside = Grid.Count(image, image.Whole).Colors.Sum(c => c.Count);
        var bounds = image.Visible(image.Whole) is { } left ? $"\"{left}\"" : "null";
        var hidden = pieces.Values.Where(p => p.Text != null).Sum(p => Grid.Count(p.Image, p.Image.Whole).Hidden);
        return $$"""{"placed":{{boxes.Count}},"sprites":{{pieces.Values.Count(p => p.Text != null)}},"pngs":{{pieces.Values.Count(p => p.Text == null)}},"outsidePixels":{{outside}},"outsideBounds":{{bounds}},"hiddenColorPixels":{{hidden}}}""";
    }
}
