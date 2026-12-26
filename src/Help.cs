namespace PngCli;

/// <summary>One command's help: Summary is its line in the overview, the rest prints with --help.</summary>
record CommandHelp(string Name, string Summary, string Usage, string Details, string Example);

/// <summary>The single source of truth for what each command does.</summary>
static class Help
{
    static readonly CommandHelp[] Commands =
    [
        new("pixels",
            "Print an image, one layer or a box of it as a character grid with the color of each character",
            "pngcli pixels <image> [--box x,y,w,h]",
            """
            Save the output to a file, edit it, and "pngcli draw" turns it back into a PNG. The first line gives the box. The
            "x" lines number the columns, read from top to bottom, and each row starts with its y, both counted in the whole image.
            <image> is a .png, .sprite or .sheet. art.sprite#hat is only the layer "hat" of a sprite, hidden or not, in a picture as
            big as the sprite, so its numbers are positions in the sprite. A sprite's colors keep the characters they have in the
            file; of two characters with the same color, the first is printed. "." is a transparent pixel. Below "colors:", each line is a character, its color as
            RRGGBB (or RRGGBBAA when it is partly transparent) and its pixel count, most common first.
            A color hidden in a fully transparent pixel is left out, and a last line says so.
            A grid can show 93 colors. An area with more is refused; print a smaller box.
            --box x,y,w,h   In pixels from the top-left corner. It must be inside the image. Default: the whole image.
            """,
            """
            pngcli pixels Sheet.png --box 0,0,32,48 > head.txt
              pngcli pixels head.sprite#hat --box 4,0,24,12
            """),
        new("draw",
            "Turn a sprite, a sheet or a character grid into a PNG",
            "pngcli draw <art.sprite | art.sheet | grid.txt> <out.png>",
            """
            A .sprite file is drawn with the layers that aren't hidden; "pngcli sprite --help" describes it.
            A .sheet file is drawn with every sprite in it; "pngcli cut --help" describes it.
            Any other file is a grid. It reads what "pngcli pixels" prints, or a grid written by hand:

              .AA.
              ABBA
              .AA.
              colors:
              A 27212A
              B FFFFFF80 glass

            "." is always transparent. Any other character without a space can be a pixel once it has a color below "colors:", written
            RRGGBB or RRGGBBAA, not fully transparent; the rest of that line is ignored. The numbers in front of rows, the "box" line and
            the "x" lines are optional and ignored, so rows and columns can be added or removed without renumbering. The picture is as wide and high as the grid.
            A row of another width or a character without a color is refused with its line number, and nothing is written.
            Prints one line of JSON with the picture's width and height.
            """,
            "pngcli draw head.txt head.png"),
        new("sprite",
            "Make a .sprite, a text file with layers to edit and keep in git, from a PNG or a box of it",
            "pngcli sprite <file.png> <out.sprite> [--box x,y,w,h]",
            """
            The picture becomes one layer, "base", cropped to what is visible, so its position is often not 0,0; the size stays that of
            the picture. From then on, edit the text of the file:

              size 8,6

              colors:
              K 27212A outline
              R A43C36
              S EFA38C80

              layer head at 1,2
              .KKKK.
              KSSSSK
              KSKSKK
              .KKKK.

              layer hat at 1,0
              ..KK..
              .KRRK.

            Layers are drawn in the order of the file, so the last one is in front. A layer's position is where the top-left corner of
            its rows goes. Its name is one word. " hidden" at the end of its line leaves it out of the picture.
            All layers share the colors. "." is transparent, and any other character without a space can be a color, written RRGGBB
            or RRGGBBAA; what follows it on the line is ignored, so it can be a name. Recolor by changing the color, move by changing
            the position, and add, delete or reorder whole layers. No command changes a character's color or takes it away later.
            Two characters can have the same color. Give a part its own, even if it looks the same now, to recolor it alone later.
            "resize" changes the size and keeps every layer in its place. "shape" makes a new layer that fits around another.
            To see or compare one layer, write art.sprite#hat where a command takes an image, as in "pixels", "diff" and "preview".
            Every command that reads a PNG reads a .sprite or a .sheet too, and "draw" writes it as a PNG.
            A row of another width, a character without a color, a layer name used twice and visible pixels outside the size are
            refused with their line number. So is a picture with more than 93 colors; keep that one as a PNG.
            <out.sprite> must not exist yet.
            --box x,y,w,h   The part of the PNG to use. Default: the whole image.
            Prints one line of JSON: width, height, colors, and hiddenColorPixels (fully transparent pixels that hold a color; the
            sprite leaves it out).
            """,
            "pngcli sprite Sheet.png head.sprite --box 0,0,32,48"),
        new("layer",
            "Add a PNG, or a box of it, to a .sprite as a new layer in front",
            "pngcli layer <file.sprite> <image.png> <name> [--box x,y,w,h] [--at x,y]",
            """
            Changes the .sprite itself, and only by adding lines: the layer at the end, and the colors the sprite doesn't have yet
            below its others. A color it does have uses its character, the first one if there are more. To put the layer further back, move its lines up in the file.
            --box x,y,w,h   The part of the image to use. Default: the whole image.
            --at x,y        Where the top-left corner of the image or box goes in the sprite. Default: 0,0. The layer is cropped to
                            what is visible, so its own position can be further in.
            Prints one line of JSON: layer (the x,y,w,h it takes up) and line (its first line in the file).
            """,
            "pngcli layer head.sprite hat.png hat --at 4,0"),
        new("shape",
            "Add a layer to a .sprite that fits around another layer, such as a helmet around a head",
            "pngcli shape <file.sprite> <layer> <new-layer> --outline <color> --fill <color> [--grow <n>] [--box x,y,w,h]",
            """
            Takes everything visible in <layer>, grows it, and adds it in front as a one pixel wide outline with a fill, to draw the
            details into. Like "layer", it only adds lines to the file.
            --outline <color>, --fill <color>   A character the sprite has, or RRGGBB or RRGGBBAA. A color the sprite has uses its
                            character. A fill of "." leaves only the outline.
            --grow <n>      Pixels to grow on every side, from 0 to 64. The outline is the outer one of them. Default: 1.
            --box x,y,w,h   The part of the sprite to stay in, such as the top half of the head. The outline follows its sides.
                            A side at the edge of the sprite is no limit.
            A shape that sticks out of the sprite is refused with the "resize" that makes room.
            Prints one line of JSON: layer (the x,y,w,h it takes up) and line (its first line in the file).
            """,
            "pngcli shape head.sprite head helmet --grow 2 --outline K --fill 8E9CAE --box 0,0,36,24"),
        new("resize",
            "Add or take away space on any side of a .sprite, with every layer staying where it is in the picture",
            "pngcli resize <file.sprite> [--left <n>] [--top <n>] [--right <n>] [--bottom <n>]",
            """
            Each is the number of pixels to add on that side; a negative number takes them away. Changes the size line of the file
            and, when the left or top changes, the position of each layer. Cutting off visible pixels is refused.
            Prints one line of JSON: width, height and before (the x,y,w,h that the old picture takes up now). To check that a layer
            is unchanged: pngcli diff old.sprite#head new.sprite#head:<before>
            """,
            "pngcli resize head.sprite --top 12 --left 2 --right 2"),
        new("cut",
            "Cut a sheet PNG into .sprite files, and make the .sheet that puts them back together",
            "pngcli cut <sheet.png> <boxes.txt> <out.sheet>",
            """
            <boxes.txt> has a line for each sprite, its name and its box in the sheet:

              player/head 0,0,32,48
              player/hat 32,0,32,48

            Each becomes a .sprite next to <out.sheet>, or in a folder there when the name has one. A box with more than 93 colors
            becomes a .png instead. A name can be used again for a box with the same pixels, which are then stored once. Boxes that
            overlap or reach outside the image, and files that already exist, are refused, and nothing is written.
            The .sheet is a text file to edit, with files relative to it. Moving a sprite changes one line:

              size 1024,1024

              player/head.sprite at 0,0
              player/hat.sprite at 32,0

            "pngcli draw" writes it as one PNG. It can list .png files too, and the same file more than once. Sprites that overlap,
            transparent parts included, or reach past the edge are refused with their line number.
            Prints one line of JSON: placed (boxes), sprites and pngs (files written), outsidePixels and outsideBounds (visible pixels
            that are in no box and so are missing from the .sheet), and hiddenColorPixels (as in "sprite").
            """,
            "pngcli cut Sheet.png boxes.txt art/Sheet.sheet"),
        new("place",
            "Paste a PNG into a sheet, at a position or in the first free spot, and print where",
            "pngcli place <sheet.png> <image.png> <out.png> [--at x,y]",
            """
            Writes the sheet with the image's pixels copied over the target area: replaced, not blended, transparent ones included.
            <out.png> must be a new path: the PNG is encoded anew, so copy it over the sheet after checking it.
            Without --at, takes the first fully transparent spot at a multiple of 16 pixels, top to bottom, then left to right.
            Transparent is not proof that a spot is unused: an animation may point at blank pixels.
            --at x,y        Where the image's top-left corner goes.
            Prints one line of JSON: rect (x,y,w,h) and covered (visible sheet pixels replaced; 0 for a free spot).
            """,
            "pngcli place Sheet.png head.png NewSheet.png --at 0,0"),
        new("diff",
            "Count the pixels that differ between two images, layers or boxes of the same size",
            "pngcli diff <a> <b> [--out <diff.png>]",
            """
            Each is a .png, .sprite or .sheet, then optionally a layer of the sprite and the box to compare: art.sprite#head:x,y,w,h.
            A layer is a picture as big as its sprite with nothing else in it, hidden or not.
            Fully transparent pixels are the same whatever color they hold. Prints one line of JSON: different (count) and bounds
            (x,y,w,h in <a>, or null when nothing differs).
            --out <diff.png>   Also write <a> at a quarter of its opacity, with the pixels that differ in solid magenta.
            """,
            """
            pngcli diff Sheet.png NewSheet.png --out diff.png
              pngcli diff Sheet.png:0,0,32,48 head.sprite#head:2,12,32,48
            """),
        new("preview",
            "Enlarge images in one titled picture to look at, side by side or on top of each other",
            "pngcli preview <out.png> --view \"<title>=<image>[ + <image>]...\"... [--zoom <n>]",
            """
            For looking at only; never use the picture as game art. Gray squares show through where a view is transparent.
            --view <title>=<image>   Repeatable. An image is a .png, .sprite or .sheet, optionally followed by a layer of the
                                     sprite, the box to show and where that goes: art.sprite#hat:x,y,w,h@x,y. Without a box it is the whole file, and without a position it
                                     goes at 0,0. Further images after " + " are blended on top, so list what is behind first. A
                                     position can be negative, such as a hat's that sticks out above the head.
            --zoom <n>               Picture pixels per image pixel. Default: 10, or the most that fits.
            Every view shows the same area, the one that holds all images, so the same pixel is at the same place in each.
            A picture over 2000 pixels wide or high is refused, because it gets shrunk when it is looked at.
            Prints one line of JSON: width, height, zoom and area (the x,y,w,h each view shows).
            """,
            """
            pngcli preview look.png --view "Before=Sheet.png:0,0,32,48" --view "After=head.png"
              pngcli preview look.png --view "Hat=head.png + hat.png@4,-3" --view "Cape behind=cape.png@2,20 + head.png"
            """),
    ];

    public static CommandHelp? Find(string command) => Commands.FirstOrDefault(c => c.Name == command);

    public static string Overview()
    {
        var width = Commands.Max(c => c.Name.Length);
        var list = string.Join("\n", Commands.Select(c => $"  {c.Name.PadRight(width)}  {c.Summary}"));
        return $"""
            pngcli - read, draw, combine, compare and look at pixel art, as PNGs or as text files with layers.

            Usage: pngcli <command> [args]
                   pngcli <command> --help    full usage, options and an example

            Commands:
            {list}

            Art to keep working on: make a .sprite with "sprite", add parts with "layer" or "shape", edit its text, "preview" it and look, then "draw" the PNG.
            A whole sprite sheet: "cut" it into sprites once, edit those, and "draw" the .sheet.
            A quick change to a PNG: "pixels" to a file, edit the rows, "draw", then "preview" before and after and look.
            """.ReplaceLineEndings("\n");
    }

    public static string For(CommandHelp c) =>
        $"{c.Summary}\n\nUsage: {c.Usage}\n\n{c.Details}\n\nExample:\n  {c.Example}".ReplaceLineEndings("\n");
}
