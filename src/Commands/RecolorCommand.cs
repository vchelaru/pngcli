namespace PngCli.Commands;

static class RecolorCommand
{
    public static string Run(string[] argv)
    {
        var args = new Arguments("recolor", argv, 1, "from to");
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

    static IEnumerable<char> Characters(LayerPixels pixels, Box area, Func<int, int, bool>? where = null)
    {
        for (var y = area.Top; y < area.Bottom; y++)
            for (var x = area.Left; x < area.Right; x++)
                if (pixels.IsVisible(x, y) && where?.Invoke(x, y) != false) yield return pixels[x, y];
    }
}
