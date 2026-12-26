namespace PngCli;

/// <summary>One command's help: Summary is its line in the overview, the rest prints with --help.</summary>
record CommandHelp(string Name, string Summary, string Usage, string Details, string Example);

/// <summary>The single source of truth for what each command does.</summary>
static class Help
{
    static readonly CommandHelp[] Commands =
    [
        new("pixels",
            "Print a PNG, or a box of it, as a character grid with the color of each character",
            "pngcli pixels <file.png> [--box x,y,w,h]",
            """
            Save the output to a file, edit it, and "pngcli draw" turns it back into a PNG. The first line gives the box; each row
            starts with its y in the image. "." is a transparent pixel. Below "colors:", each line is a character, its color as
            RRGGBB (or RRGGBBAA when it is partly transparent) and its pixel count, most common first.
            A color hidden in a fully transparent pixel is left out, and a last line says so.
            A grid can show 93 colors. An area with more is refused; print a smaller box.
            --box x,y,w,h   In pixels from the top-left corner. It must be inside the image. Default: the whole image.
            """,
            "pngcli pixels Sheet.png --box 0,0,32,48 > head.txt"),
        new("draw",
            "Turn a character grid back into a PNG",
            "pngcli draw <grid.txt> <out.png>",
            """
            Reads what "pngcli pixels" prints, or a grid written by hand:

              .AA.
              ABBA
              .AA.
              colors:
              A 27212A
              B FFFFFF80 glass

            "." is always transparent. Any other character without a space can be a pixel once it has a color below "colors:", written
            RRGGBB or RRGGBBAA; the rest of that line is ignored. The numbers in front of rows and the "box" line are optional and
            ignored, so rows can be added or removed without renumbering. The picture is as wide and high as the grid.
            A row of another width or a character without a color is refused with its line number, and nothing is written.
            Prints one line of JSON with the picture's width and height.
            """,
            "pngcli draw head.txt head.png"),
        new("place",
            "Paste a PNG into a sheet, at a position or in the first free spot, and print where",
            "pngcli place <sheet.png> <image.png> <out.png> [--at x,y]",
            """
            Writes the sheet with the image's pixels copied over the target area: replaced, not blended, transparent ones included.
            <out.png> must not be the sheet itself: the PNG is encoded anew, so copy it over the sheet after checking it.
            Without --at, takes the first fully transparent spot at a multiple of 16 pixels, top to bottom, then left to right.
            Transparent is not proof that a spot is unused: an animation may point at blank pixels.
            --at x,y        Where the image's top-left corner goes.
            Prints one line of JSON: rect (x,y,w,h) and covered (visible sheet pixels replaced; 0 for a free spot).
            """,
            "pngcli place Sheet.png head.png NewSheet.png --at 0,0"),
        new("diff",
            "Count the pixels that differ between two PNGs of the same size",
            "pngcli diff <a.png> <b.png> [--out <diff.png>]",
            """
            Fully transparent pixels are the same whatever color they hold. Prints one line of JSON: different (count) and bounds
            (x,y,w,h, or null when nothing differs).
            --out <diff.png>   Also write a.png at a quarter of its opacity, with the pixels that differ in solid magenta.
            """,
            "pngcli diff Sheet.png NewSheet.png --out diff.png"),
    ];

    public static CommandHelp? Find(string command) => Commands.FirstOrDefault(c => c.Name == command);

    public static string Overview()
    {
        var width = Commands.Max(c => c.Name.Length);
        var list = string.Join("\n", Commands.Select(c => $"  {c.Name.PadRight(width)}  {c.Summary}"));
        return $"""
            pngcli - read, draw, combine and compare PNG pixel art.

            Usage: pngcli <command> [args]
                   pngcli <command> --help    full usage, options and an example

            Commands:
            {list}
            """.ReplaceLineEndings("\n");
    }

    public static string For(CommandHelp c) =>
        $"{c.Summary}\n\nUsage: {c.Usage}\n\n{c.Details}\n\nExample:\n  {c.Example}".ReplaceLineEndings("\n");
}
