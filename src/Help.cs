namespace PngCli;

/// <summary>One command's help: Summary is its line in the overview, the rest prints with --help.</summary>
record CommandHelp(string Name, string Summary, string Usage, string Details, string Example);

/// <summary>The single source of truth for what each command does.</summary>
static class Help
{
    const string EditOutput = """
        Changes the .sprite itself, and only the rows and colors that have to change. A row gets longer when a pixel is outside it.
        Prints one line of JSON: layer (the x,y,w,h it takes up), line (its first line in the file), changed (pixels) and bounds (the
        x,y,w,h around them, or null).
        """;

    static readonly CommandHelp[] Commands =
    [
        new("pixels",
            "Print an image, one layer or a box of it as a character grid with the color of each character",
            "pngcli pixels <image> [--box x,y,w,h] | <file.sprite>[#<layer>] --over <frame> [--at x,y] [--in-game]",
            """
            Save the output to a file, edit it, and "pngcli draw" turns it back into a PNG. The first line gives the box. The
            "x" lines number the columns, read from top to bottom, and each row starts with its y, both counted in the whole image.
            <image> is a .png, .sprite or .sheet. art.sprite#hat is only the layer "hat" of a sprite, hidden or not, in a picture as
            big as the sprite, so its numbers are positions in the sprite. A sprite's colors keep the characters they have in the
            file; of two characters with the same color, the first is printed. "." is a transparent pixel. Below "colors:", each line is a character, its color as
            RRGGBB (or RRGGBBAA when it is partly transparent) and its pixel count, most common first.
            hero.achj#Walk/0 is one frame of an animation, numbered from the frame's own corner.
            A color hidden in a fully transparent pixel is left out, and a last line says so.
            A grid can show 93 colors. An area with more is refused; print a smaller box.
            --box x,y,w,h   In pixels from the top-left corner. It must be inside the image. Default: the whole image.
            --over <frame>  Shows a sprite, or a layer that can be new, with another image where it is transparent, to draw against the edges of
                            a character. The other image has characters of its own, marked "under" below "colors:". Save the output, change
                            it and give it to "layer", which leaves them out. --box can start left of the frame or above it, as in --box -4,-2,24,34,
                            to draw there; those rows and columns have negative numbers.
            --at x,y        For --over: where the sprite's corner goes in the frame, as in "follow". Default: 0,0 when both have the same size.
            --in-game       Prints a frame of an animation mirrored or turned the way the game shows it, and counts --at that way too. The first
                            line of the output says which way round the frame is. A drawing made over it goes in a .frames file below
                            "drawing <drawing> in-game on <animation>".
            """,
            """
            pngcli pixels Sheet.png --box 0,0,32,48 > head.txt
              pngcli pixels hero.achj#Walk/0
              pngcli pixels cape.sprite#walk0 --over hero.achj#Walk/0 > walk0.txt
              pngcli pixels cape.sprite#left0 --over hero.achj#WalkLeft/0 --in-game > left0.txt
            """),
        new("draw",
            "Turn a sprite, a sheet, a .frames file or a character grid into a PNG",
            "pngcli draw <art.sprite | art.sheet | hat.frames | grid.txt> <out.png> [--ops <ops.json> [--new-boxes] [--one-texture] [--gap <n>] [--texture <file.png>]]\n       pngcli draw <hat.frames | image>... <out.png> --cells [--columns <n>] [--gap <n>]",
            """
            A .sprite file is drawn with the layers that aren't hidden; "pngcli sprite --help" describes it.
            A .sheet file is drawn with every sprite in it; "pngcli cut --help" describes it.
            A .frames file is drawn as the image its frames are on, with the drawing added to each; "pngcli follow --help" describes it.
            A drawing that sticks out of its frame is refused, because it would land on other art. These two make room for it:
            --ops <ops.json>       For the frames of one animation file. Chains with a drawing that sticks out move to free spots on the
                                   sheet, or to new rows at its bottom, in bigger boxes. Writes the new boxes, and the offsets that
                                   keep the art where it was, to a file for "aecli edit", which changes the animation file it is given.
                                   Prints how to do that on a copy, so that the old one stays. Also names the chains that show the same boxes and don't get the drawing.
            --new-boxes            With --ops, gives every frame a new box, also when the drawing has room in the old one, so that
                                   the old frames stay on the sheet as they are.
            --one-texture          With --ops, makes the frames that aren't in the .frames file show the new PNG too, so that the game loads one
                                   texture. Without it, they stay on the old one, and the output says how many.
            --texture <file.png>   The PNG that the animation will use, if <out.png> gets copied there before running aecli. Default: <out.png>.
            --cells                Puts only these frames side by side on a new PNG, in equal boxes with room for the drawing, and
                                   prints the boxes. For a look, or for art that no animation file uses; for one that does, use --ops.
                                   Also takes images, such as several .sprite files. Smaller ones go in the middle at the bottom.
            --columns <n>          Boxes in a row, for --cells. Default: as many as make the picture nearly square.
            --gap <n>              Transparent pixels around each box. With --ops, around each new box. Default: 1 for --ops, 0 for --cells.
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
            """
            pngcli draw head.txt head.png
              pngcli draw hat.frames HeroHat.png --ops hat.json
              pngcli draw walk0.sprite walk1.sprite walk.png --cells --columns 2 --gap 1
            """),
        new("sprite",
            "Make a .sprite, a text file with layers to edit and keep in git, from a PNG, a box of it or an animation frame",
            "pngcli sprite <file.png | hero.achj#chain/0> <out.sprite> [--box x,y,w,h] [--empty <colors>]",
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
            its rows goes. It can be negative, such as for the end of a scarf left of the frame it is put on with "follow". "draw" can't make a
            picture of such a layer and says how to "resize" for it. Its name is one word. " hidden" at the end of its line leaves it out of the picture.
            All layers share the colors. "." is transparent, and any other character without a space can be a color, written RRGGBB
            or RRGGBBAA; what follows it on the line is ignored, so it can be a name. Recolor by changing the color, move by changing
            the position, and add, delete or reorder whole layers. No command changes a character's color or takes it away later.
            Two characters can have the same color. "recolor" gives a part its own, to recolor it alone later.
            "resize" changes the size and keeps every layer in its place. "shape" makes a new layer that fits around another. "band", "fill",
            "recolor", "flip", "mirror", "move" and "grow" change the pixels of a layer, given as art.sprite#hat or art.sprite#hat:x,y,w,h.
            To see or compare one layer, write art.sprite#hat where a command takes an image, as in "pixels", "diff" and "preview".
            Every command that reads a PNG reads a .sprite or a .sheet too, and "draw" writes it as a PNG.
            A row of another width, a character without a color, a layer name used twice and visible pixels right of the size or below it are
            refused with their line number. So is a picture with more than 93 colors; keep that one as a PNG.
            <out.sprite> must not exist yet.
            --box x,y,w,h      The part of the PNG to use. Default: the whole image.
            --empty <colors>   Background colors to make transparent, such as 008000,FF00FF.
            Prints one line of JSON: width, height, colors, and hiddenColorPixels (fully transparent pixels that hold a color; the
            sprite leaves it out). With --empty also enclosedPixels and enclosed: the areas, as x,y,w,h in the sprite, that became
            transparent in the middle of it. Most are holes; "fill" one that was part of the drawing.
            """,
            """
            pngcli sprite Sheet.png head.sprite --box 0,0,32,48
              pngcli sprite hero.achj#WalkDown/0 head.sprite
            """),
        new("layer",
            "Add an image, or a grid typed by hand, to a .sprite as a new layer, or replace a layer with it",
            "pngcli layer <file.sprite> <image | grid.txt> <name> [--box x,y,w,h] [--at x,y] [--behind <layer> | --replace]",
            """
            Changes the .sprite itself, and only by adding lines: the layer, and the colors the sprite doesn't have yet
            below its others. A color it does have uses its character, the first one if there are more.
            The image is a .png, a .sprite, a layer of one, such as cape.sprite#walk0, or a frame, such as hero.achj#Walk/0.
            Any other file is a grid, as "pngcli draw --help" describes. It can use the sprite's characters without listing their colors.
            "pixels --over" prints one to start from, with the art to draw against.
            --box x,y,w,h   The part of the image to use. Default: the whole image.
            --at x,y        Where the top-left corner of the image or box goes in the sprite. Default: 0,0, or for a grid the
                            place in its "box" line. The layer is cropped to what is visible, so its own position can be further in.
            --behind <layer>   The layer to put it right behind. Default: in front of all.
            --replace       Gives the layer <name>, which has to be there, new rows, such as a pose drawn again. Nothing else changes. A
                            grid without a "box" line that isn't as big as the sprite goes where the layer was.
            Prints one line of JSON: layer (the x,y,w,h it takes up) and line (its first line in the file).
            """,
            """
            pngcli layer head.sprite hat.png hat --at 4,0
              pngcli layer hero.sprite cape.png cape --behind base
              pngcli layer cape.sprite walk0.txt walk0 --replace
            """),
        new("shape",
            "Add a layer to a .sprite that fits around another layer, such as a helmet around a head",
            "pngcli shape <file.sprite> <layer> <new-layer> --outline <color> --fill <color> [--grow <n>] [--box x,y,w,h] [--round <n>] [--symmetrical <sides>]",
            """
            Takes everything visible in <layer>, grows it, and adds it in front as a one pixel wide outline with a fill, to draw the
            details into. Like "layer", it only adds lines to the file.
            --outline <color>, --fill <color>   A character the sprite has, or RRGGBB or RRGGBBAA. A color the sprite has uses its
                            character. A fill of "." leaves only the outline.
            --grow <n>      Pixels to grow on every side, from 0 to 64. The outline is the outer one of them. Default: 1.
            --box x,y,w,h   The part of the sprite to stay in, such as the top half of the head. The outline follows its sides.
                            A side at the edge of the sprite is no limit.
            --round <n>     Smooth the outline, so that hair or ears leave no bumps in a helmet: from 1, nearly straight lines around
                            the layer, to 100, a circle. 60 makes a dome. All of the layer in the box stays covered.
            --symmetrical <left-right | top-bottom>   Make these two sides alike, by adding what only one of them has.
            With these two, only what is in the box counts, so a face below the helmet does not change its shape.
            A shape that sticks out of the sprite is refused with the "resize" that makes room.
            Prints one line of JSON: layer (the x,y,w,h it takes up) and line (its first line in the file).
            """,
            """
            pngcli shape head.sprite head helmet --outline K --fill 8E9CAE --box 0,0,36,24 --round 60 --symmetrical left-right
              pngcli shape head.sprite head hood --grow 2 --outline K --fill 8E9CAE
            """),
        new("band",
            "Draw a line or a band that can slope or curve, such as a strap, on a layer of a .sprite",
            "pngcli band <file.sprite>#<layer>[:x,y,w,h] --through \"x,y x,y ...\" [--thickness <n>] [--outline <color>] [--fill <color>] [--inside <layer>]",
            """
            Draws on the layer, over what is there, or on a new layer in front when the sprite has none with that name.
            --through "x,y x,y ..."   The points that the middle goes through, as "pixels" numbers them. Two make a straight line, more a
                              smooth curve. To make the ends of a strap hang lower: "2,13 16,10 30,13".
            --thickness <n>   In pixels, outline included. Counted straight down in a band that runs mainly sideways, sideways in one that
                              runs mainly up or down, and across it in one that does both. An even one has the extra pixel below or to
                              the right of the points. Default: 1.
            --outline <color>, --fill <color>   A character the sprite has, or RRGGBB or RRGGBBAA. One of the two is enough. The outline
                              is one pixel wide and closes the ends and sides where the band is cut off.
            --inside <layer>  Draw only where that layer is visible, so that a strap ends at the edge of the head. The points can then be
                              past the edge.
            :x,y,w,h          The part of the sprite to stay in.
            Suits parts of about 4 pixels and wider. Thinner ones are quicker to type as rows.
            For a line of shading, draw a second band on the same layer, with the points moved down and a box that leaves out the outline.
            A band that sticks out of the sprite is refused with the "resize" that makes room.
            """ + "\n" + EditOutput,
            """
            pngcli band head.sprite#strap --through "0,13 14,10 28,13" --thickness 5 --outline K --fill 5B6C8C --inside head
              pngcli band head.sprite#strap:2,0,25,48 --through "0,14 14,11 28,14" --fill 43506E
            """),
        new("fill",
            "Color a connected area or a box of a layer",
            "pngcli fill <file.sprite>#<layer>[:x,y,w,h] --color <color> [--at x,y]",
            """
            With --at, colors the pixel there and all with the same character that are connected to it by their sides. With a box it
            stays in the box. A transparent area that is open to the edge of the sprite is refused; the outline around it has a gap.
            With only a box, colors every pixel of the box, transparent ones too.
            --color <color>   A character the sprite has, or RRGGBB or RRGGBBAA. "." erases.
            """ + "\n" + EditOutput,
            """
            pngcli fill head.sprite#helmet --at 12,6 --color 8E9CAE
              pngcli fill head.sprite#helmet:4,10,6,2 --color .
            """),
        new("recolor",
            "Replace one color in a layer or a box of it, or several colors in several sprites or in frames of an animation",
            "pngcli recolor <file.sprite>#<layer>[:x,y,w,h] --from <color> --to <color> | <file.sprite>[#<layer>][:x,y,w,h]... --map \"<old>=<new>,...\" [--box x,y,w,h]\n       pngcli recolor <hero.achx#frames>... --map \"<old>=<new>,...[:x,y,w,h]\"... --out <new.png> [--replace]",
            """
            With --map, changes these colors in every layer of all the files, or in none of them when something is wrong. It goes by
            color, because a character can be another color in the next file, and only changes the color lists:
              pngcli recolor walk0.sprite walk1.sprite --map "B82800=1860B8,F88800=40B8D8"
            With a layer or a box after a file, only that part changes. --box is a box for all the files.
            Prints how many of the colors each file has, and which it lacks. Then says whether darker colors stayed darker, comparing the
            colors of one --map in one layer. Where they did not, it names the layer and the brightness of each, as "palette" prints it.
            Give --map several times for parts with shades of their own, such as a cape and a shield. "recolors" prints a map to copy.

            With frames, makes another hero from an animation. Frames are as in "boxes":
              pngcli recolor hero.achx#Walk* hero.achx#Idle --map "472D3C=2B5742,5E3643=397B44" --map "A93B3B=A05B53:0,23,16,9" --out hero2.png
            writes hero2.png, a copy of the sheet with these colors changed in the boxes of these frames, and hero2.achx, a copy of the
            animation file in which these frames show it. Everything else in the two stays as it is, and so do hero.achx and its sheet.
            A box behind a map is counted from the corner of each frame on the sheet, and the map is used only there. When two maps have
            the same color for a pixel, the first one counts, so give the one with the box first.
            --out <new.png>   The new sheet. The animation file gets the same name, next to it.
            --replace         Writes over an animation file with that name that has something else in it.

            With --from and --to, the part gets a new character, even for a color the sprite has, so that it can be recolored alone
            from then on by changing that color in the file. The layer's name is written behind it. To only prepare for that, give the color it has now as --to.
            --from <color>   A character the sprite has, or RRGGBB or RRGGBBAA for every character with that color.
            --to <color>     RRGGBB or RRGGBBAA. A character the sprite has is used as it is, without a new one.
            When nothing else uses the character, it stays, and its line in the color list gets the new color.
            """ + "\n" + EditOutput + "\ncharacter is the one the part has now.",
            """
            pngcli recolor head.sprite#strap --from S --to 8A5A3C
              pngcli recolor walk0.sprite walk1.sprite --map "B82800=1860B8,F88800=40B8D8"
              pngcli recolor idle.sprite:0,20,32,12 --map "B82800=1860B8"
              pngcli recolor hero.achx --map "472D3C=2B5742,5E3643=397B44" --out hero2.png
            """),
        new("flip",
            "Flip a layer or a box of it in its place",
            "pngcli flip <file.sprite>#<layer>[:x,y,w,h] <left-right | top-bottom>",
            """
            The second argument is the sides to swap. Without a box, the box around everything visible in the layer is used, so the
            layer stays where it is.
            """ + "\n" + EditOutput,
            "pngcli flip head.sprite#feather left-right"),
        new("mirror",
            "Make the other half of a symmetrical part from the half that is drawn",
            "pngcli mirror <file.sprite>#<layer>[:x,y,w,h] <left | right | top | bottom> [--middle <n>]",
            """
            Copies the box flipped to that side of it, on the same layer. What was there is replaced, also by transparent pixels.
            Without a box, the box around everything visible in the layer is used.
            For two separate parts, such as ears, use a box that reaches from the one that is drawn to the middle between the two.
            --middle <n>   How many columns (rows for top and bottom) of the box, on that side, are the middle and so aren't repeated.
                           Default: 0, which makes the whole an even number wide.
            A copy that sticks out of the sprite is refused with the "resize" that makes room.
            """ + "\n" + EditOutput,
            "pngcli mirror head.sprite#helmet:2,0,15,20 right --middle 1"),
        new("move",
            "Move part of a layer, a box or some rows of it, by a few pixels",
            "pngcli move <file.sprite>#<layer>:x,y,w,h --by x,y | <file.sprite>#<layer> --rows <first>-<last> --by x,y",
            """
            What is visible in the box or the rows goes that far, over what is there. The place it leaves becomes transparent; "fill" a gap
            in the drawing. Boxes and rows are counted as "pixels" numbers them.
            --by x,y                 Pixels to the right and down. Negative numbers go left and up, such as -1,0.
            --rows <first>-<last>    Whole rows of the layer, such as 4-9, or one, such as 4.
            To move a whole layer, change its position in the file.
            A part that would stick out of the sprite is refused with the "resize" that makes room.
            """ + "\n" + EditOutput,
            """
            pngcli move hero.sprite#base --rows 0-11 --by 1,0
              pngcli move hero.sprite#base:4,20,6,5 --by 0,-1
            """),
        new("grow",
            "Make a layer or a box of it thicker or thinner on any side, and keep its outline and shading",
            "pngcli grow <file.sprite>#<layer>[:x,y,w,h] [--left <n>] [--top <n>] [--right <n>] [--bottom <n>]",
            """
            Each is the number of pixels to add on that side; a negative number takes them away. For --top and --bottom each column
            is stretched by itself, and for --left and --right each row, from that side up to the first transparent pixel. The main
            color, which most pixels inside the outline have, is repeated or removed where it is nearest to the side. So the outline
            and shading beyond it move along and keep their thickness.
            It knows nothing of what is drawn: a pattern, or a detail such as a buckle, can end up uneven without being unsure.
            A layer that would stick out of the sprite is refused with the "resize" that makes room.
            """ + "\n" + EditOutput + "\n" + """
            unsure is a list of the x,y,w,h around columns or rows where the main color could not decide. They had none of it, only
            single pixels of it between other colors, or lost the last of it. The longest piece of another color was stretched there
            instead, or the detail was kept: look at each box and correct it.
            """,
            "pngcli grow head.sprite#strap --bottom 1"),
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
        new("boxes",
            "List the frames of an animation, or find the separate sprites in a picture, with the box of each",
            "pngcli boxes <hero.achj[#chain] | image> [--out <look.png>] [--names <old.txt>] [--empty <colors>] [--grid w,h[:x,y,w,h]]... [--box x,y,w,h] [--gap <n>]",
            """
            An animation is an .achj or .achx file, which is only read. Its frames are hero.achj#WalkDown/0, counted from 0. "#WalkDown"
            is the whole chain, "#Walk*" every chain that starts so, "#Walk/0-2" or "#Walk/0,3" some of its frames, and no "#" every frame. A command that takes an image takes one
            frame too: it is the frame's box of the image the animation names. A frame that the game flips is shown as it is in the image.
            Prints a line for each frame: its name, then its image and box as other commands take them.
            For a picture, prints "sprite1 x,y,w,h" for each group of visible pixels, row by row. These are guesses: sprites that touch
            come out as one, and loose parts as several. Look at them with --out, correct and name the lines, and "cut" takes the list.
            On a sheet with a solid background the first line is "empty" and the colors that were treated as transparent: the sheet's
            own, found from its edge, and those of the cells sprites sit in. "cut" uses them too. A sprite in a cell gets the box
            of the whole cell, so that the frames of an animation stay lined up.
            What looks like something else is listed below the sprites, for you to check: "note: text x,y,w,h", or palette (plain
            blocks in a row), frame (reaches from edge to edge) and empty-cell. Put a name in place of "note: text" to cut it anyway.
            Other notes name sprites that look like several cells, with the command that splits them, and two that look like one.
            --out <look.png>   Also show where they are: blue lines and numbers for the sprites, red lines for what was left out.
            --names <old.txt>  Keep the names of an earlier list: a sprite gets the name of the box in it, wherever it is in the new list.
                               Notes say which sprites are new and which old names found no box. Write the new list to another file.
            --empty <colors>   The background colors, such as 008000,FF00FF, instead of the ones found; "none" for no color.
            --grid w,h         The size of a cell, for sprites side by side with nothing between them. Splits the cells whose size is a
                               multiple of it, or, when there are none, the picture or --box from its top-left corner.
                               With a part, such as 16,16:0,96,256,48, only that part is split, whatever is in it, and the rest is
                               found as usual. Repeatable. A small sprite that reaches into it from outside stays whole.
            --box x,y,w,h      Look only in this part of the picture.
            --gap <n>          Parts with up to this many transparent pixels between their boxes are one sprite. 0 to 64. Default: 0,
                               which joins only pixels that touch and boxes that overlap.
            """,
            """
            pngcli boxes hero.achj#Walk*
              pngcli boxes Sheet.png --out found.png > boxes.txt
              pngcli boxes Sheet.png --grid 32,48:0,96,256,48 --names boxes.txt > new.txt
            """),
        new("cut",
            "Cut a sheet PNG into .sprite files, and make the .sheet that puts them back together",
            "pngcli cut <sheet.png> <boxes.txt | hero.achj[#chain]> <out.sheet> [--empty <colors>] [--marked <look.png>]",
            """
            <boxes.txt> has a line for each sprite, its name and its box in the sheet:

              player/head 0,0,32,48
              player/hat 32,0,32,48

            "pngcli boxes" suggests such a list. A line "empty 008000 FF00FF" names the background colors to make transparent, and lines
            that start with "note:" are skipped. Without such a line, --empty 008000,FF00FF does the same.
            An animation gives the boxes of its frames on this sheet, with names such as WalkDown/0; a box that several frames show is
            cut once, for the first of them.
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
            that are in no box and so are missing from the .sheet), and hiddenColorPixels (as in "sprite"). With background colors also
            enclosedPixels and enclosed, as in "sprite", one entry for each sprite, by name.
            --marked <look.png>   Also show the sheet as "boxes --out" does, with those enclosed areas in yellow.
            """,
            """
            pngcli cut Sheet.png boxes.txt art/Sheet.sheet
              pngcli cut Sheet.png hero.achj#Walk* art/Sheet.sheet
            """),
        new("palette",
            "List the colors of images, or find the pixels that are not in a given palette",
            "pngcli palette <image | all.sheet | folder>... [--only <image | all.sheet | folder | colors>] [--empty <colors>]",
            """
            Prints the number of colors, then each color with how many pixels have it and its brightness, from 0 for black to 100 for
            white, most common first. An image can be a box, such as a palette drawn on a sheet: Sheet.png:16,33,49,7. A 1-pixel
            color next to a similar one is often a mistake.
            A .sheet is all of its sprites, and a folder every .sprite and .png in it and its folders. With more than one image, each
            color also has the number of images that have it, and --only lists the images with other colors.
            --only <palette>   Instead lists the colors that this palette does not have, each with its count and the x,y of its pixels,
                               up to 10. The palette is every color of other images, or a list such as 000000,F8F8F8.
            --empty <colors>   Background colors to leave out, in both.
            """,
            """
            pngcli palette new.sprite
              pngcli palette new.sprite --only old.sprite
            """),
        new("measure",
            "Measure how sprites are drawn, such as outline, shading and shape, and compare a new one with others",
            "pngcli measure <image | all.sheet | folder | hero.achj#chain>... [--against <the same>]... [--empty <colors>] [--dark <n>]",
            """
            Prints a row for each sprite. An image can be a box on a sheet, such as Sheet.png:0,0,32,48. Give several at once.
              at, width, height     The box around everything visible. All the rest is about what is in it.
              pixels, colors        How many are visible, and how many colors they have.
              no-outline            How much of the outer edge has no outline: the drawing itself ends there. An edge color is an outline
                                    when for half of it or more the next color inward is brighter, after about the same number of
                                    pixels, up to a quarter of the sprite. A half-transparent fringe counts as what is behind it.
                                    No outline color can be thicker than the most common one. A dark body with a big bright
                                    middle can count as an outline too, so look at the picture.
              dark-inside           Dark pixels that are not on the edge or part of the outline: inner lines, eyes, dark areas.
              straight-left, ...    The longest straight run of the shape as seen from that side.
              single                Pixels that touch no other pixel of their own color.
              changes               How often the color changes along a row, on average.
              outline               Each outline color with its part of the outer edge.
              colors                Each color with its part of the pixels, most common first.
            --against <references>  Repeatable. Adds a row with the range of these sprites, and puts a "*" in front of each value outside it. A
                                    color also gets its range behind it; one that all the references have and the sprite lacks is listed with 0%.
                                    A sprite that is among its own references, such as in the same folder, is left out of them.
            --empty <colors>        Background colors to leave out, such as 008000,FF00FF.
            --dark <n>              The brightness up to which a color is dark, as "palette" prints it. Default: that of the most
                                    common outline of the references, or without them of the sprites, and a little more.
            The numbers show what is different, not whether it looks right. For that, look at a "lineup".
            """,
            """
            pngcli measure hero.png Sheet.png:0,0,32,48 Sheet.png:32,0,32,48
              pngcli measure new.sprite --against art/enemies --against hero.achj#Walk
            """),
        new("recolors",
            "Find the sprites that are the same drawing in other colors, or flipped",
            "pngcli recolors <all.sheet | image> [<image>...]",
            """
            Compares every sprite on a .sheet, or every image given. Prints a group for each drawing that is there more than once: the
            first one with its colors, then the others with the colors that changed, as old>new, or "the same".
            A flipped copy says "flipped left-right", "flipped top-bottom" or both, then its new colors.
            Where the drawing is inside its box doesn't matter. A copy that merges two colors into one is not found.
            """,
            """
            pngcli recolors art/Sheet.sheet
              pngcli recolors red.sprite blue.sprite
            """),
        new("follow",
            "Put one drawing, such as a hat, on every frame of an animation, moving along with the art",
            "pngcli follow <hat.frames> <drawing> <frames>... [--on <frame>] [--at x,y] [--track x,y,w,h] [--behind | --around <layer>] [--mirrored | --in-game]",
            """
            Compares the art around the drawing in the frame it was made for with every other frame, and writes where the drawing goes
            in each to a .frames file. When the file exists, adds to it. Draw the hat once, as a layer over one frame, then:

              pngcli follow hat.frames head.sprite#hat hero.achj#WalkDown

            <drawing> is an image, layer or box of one, or a point such as "point hand"; see below.
            <frames> are as in "boxes", or a box of a picture such as Sheet.png:0,0,32,48, or a whole one, such as walk0.sprite walk1.sprite.
            --on <frame>    The frame the drawing was made for; it is listed too. Default: the first of <frames>.
            --at x,y        Where the drawing's top-left corner goes in that frame; a layer is as big as its sprite. Left out, it is
                            found from the sprite's layer that is that frame, or 0,0 when both have the same size.
            --track x,y,w,h   The part of that frame to follow, counted from the frame's top-left corner, instead of the art around the
                            drawing. For a drawing next to a swinging arm, use a part that keeps its shape, such as a hat or a belt.
            --behind        Puts the drawing behind the character.
            --around <layer>   For a .sprite with the character as that layer: the layers before it go behind the character and those
                            after it in front, such as a backpack and its strap. The layer itself is not drawn, so this also is the
                            way to follow several layers, such as a hat and its feather.
            --mirrored      Also every chain that shows the same boxes in the same order, such as WalkLeft for WalkRight.
            --in-game       Draws and counts the way the game shows each frame; see below.
            Prints a line for each frame. "sure" is at least 98% the same art; look at one that is NOT SURE, which has the next best place
            behind it. It also names an earlier frame with the same box or picture, and frames that show such a box but weren't given.
            Under 60%, a frame shows another direction or pose, and gets a line with "#" in front, which leaves it out until you delete
            the "#". The file, to edit, with paths relative to it:

              drawing head.sprite#hat on hero.achj

              WalkDown/0 at 0,-6
              WalkDown/1 at 0,-5 hat down
              # WalkDown/2 at 0,-6

              drawing cape.png behind on hero.achj

              WalkUp/0 at 2,8

              drawing pack.sprite around base on hero.achj

              WalkLeft/0 at 16,-6

            Places are on the picture as it is on the sheet, and the drawing is mirrored along with the frame. So in a frame that the game
            mirrors, a bigger x moves the drawing to the left. With "in-game", the drawing and its places are as the game shows the frame:

              drawing shield.sprite in-game on hero.achj

              WalkLeft/0 at 7,23

            A point is a place in each frame, such as a hand, for drawings to go to. Type it once, and the next drawing uses it too:

              point hand in-game on hero.achj

              WalkLeft/0 at 11,27
              WalkLeft/1 at 10,26

              drawing shield.sprite in-game on hero.achj

              WalkLeft/* at hand -4,-4

            "at hand -4,-4" puts the drawing's corner 4 to the left of the point and 4 above it, and "at hand" on it. Either of the two
            can be in-game without the other. "points from hero-points.frames" uses the points of another file, also for the frames with the
            same names of a second character. "follow" finds a point in the other frames, with --at for where it is in the first:

              pngcli follow hero-points.frames "point hand" hero.achj#Walk* --at 11,27 --track 8,24,6,6

            Change the numbers of a line to move the drawing in that frame, or delete the line. What follows them is a name for titles. On a
            picture, a line starts with a box.
            For a part with a drawing for each pose, such as a cape, keep the poses as layers of one .sprite, and write the lines yourself when the
            poses were drawn in place. One line can be for several frames, written Walk*/0, Walk/0-2, Walk/0,3 or Walk/*:

              drawing cape.sprite#idle behind on hero.achj

              Idle*/0 at 0,0

              drawing cape.sprite#walk0 behind on hero.achj

              Walk*/0 at 0,0

            A frame can be in several drawings, such as this and a clasp in front. The first in the file is the furthest back.
            Frames that show the same box can have different drawings; "draw --ops" gives each its own box.
            "pngcli preview look.png --frames hat.frames" shows every frame before and after, or its points when it has only those, and "pngcli draw" makes the PNG;
            its --ops also writes the change to the animation, for "aecli edit".
            """,
            """
            pngcli follow hat.frames head.sprite#hat hero.achj#WalkDown --on hero.achj#IdleDown/0
              pngcli follow pack.frames pack.sprite hero.achj#WalkLeft --around base --track 9,15,15,3
            """),
        new("repaint",
            "Give every frame of an animation the new colors that one frame got, such as other clothes",
            "pngcli repaint <new.frames> <recolored> <frames>... [--on <frame>] [--mirrored]",
            """
            Skin and hair often have the same colors as clothes, so a map of colors is not enough. Recolor one frame by hand, then this
            finds the same places in the others by the art around each pixel:

              pngcli sprite hero.achj#Idle/0 idle.sprite
              pngcli recolor idle.sprite:0,20,32,12 --map "2040A0=A02020,5070D0=D05050"
              pngcli repaint red.frames idle.sprite hero.achj#Idle hero.achj#Walk

            <new.frames> is made, or added to, with every frame. The new colors go to a sprite with the same name, red.sprite, with a layer for each
            different picture, named after its frame. "pngcli draw" then makes the sheet, and drawings from "follow" can be in the same file.
            <recolored> is the recolored copy of the first of <frames>, or of --on, with nothing added or erased.
            --on <frame>    The frame it is a copy of.
            --mirrored      Also every chain that shows the same boxes in the same order, such as WalkLeft for WalkRight.
            Prints a line for each frame, with the boxes it is NOT SURE of, counted from the frame's corner, and colors that the
            recolored frame doesn't have. Look at them with "pngcli preview look.png --frames red.frames", and correct one in its layer:
              pngcli fill red.sprite#Walk/2:9,25,1,1 --color .       (the old color again)
              pngcli fill red.sprite#Walk/2:9,25,2,1 --color A02020  (the new one)
            For a view that looks different, such as from behind, recolor a frame of it too and run repaint again with that and its frames.
            """,
            """
            pngcli repaint red.frames idle.sprite hero.achj#*Right --on hero.achj#IdleRight/0 --mirrored
            """),
        new("place",
            "Paste images into a sheet, at a position or in the first free spot, and print where",
            "pngcli place <sheet.png> <image>... <out.png> [--at x,y]...",
            """
            An image is a .png, .sprite or .sheet, optionally with a layer of the sprite and a box: art.sprite#hat:x,y,w,h. A .sprite needs no "draw" first.
            Writes the sheet with each image's pixels copied over the target area: replaced, not blended, transparent ones included.
            <out.png> must be a new path: the PNG is encoded anew, so copy it over the sheet after checking it.
            Without --at, takes the first fully transparent spot at a multiple of 16 pixels, top to bottom, then left to right.
            Transparent is not proof that a spot is unused: an animation may point at blank pixels.
            --at x,y        Where the image's top-left corner goes. For several images, one for each in the same order, or none at all.
                            Images that would cover each other are refused.
            Prints one line of JSON for each image: rect (x,y,w,h) and covered (visible sheet pixels replaced; 0 for a free spot).
            """,
            """
            pngcli place Sheet.png head.sprite NewSheet.png --at 0,0
              pngcli place Sheet.png walk0.sprite walk1.sprite NewSheet.png --at 256,0 --at 288,0
            """),
        new("diff",
            "Count the pixels that differ between two images, layers or boxes, or say how they are mirrored or moved",
            "pngcli diff <a> <b> [--ignore <x,y,w,h | hero.achj#chain | boxes.txt>]... [--empty <colors>] [--out <diff.png>] | <image | hero.achj#chain>... --relation [--empty <colors>]",
            """
            Each is a .png, .sprite or .sheet, then optionally a layer of the sprite and the box to compare: art.sprite#head:x,y,w,h.
            A layer is a picture as big as its sprite with nothing else in it, hidden or not.
            Fully transparent pixels are the same whatever color they hold. Prints one line of JSON: different (count) and bounds
            (x,y,w,h in <a>, or null when nothing differs).
            When <b> is mostly <a> moved by up to 16 pixels, adds moved (x,y to the right and down) and differentAfterMove (the pixels that
            still differ after that). Not looked for in pictures with more pixels than 256x256. When a color around both can hide a move,
            hint says how to leave it out.
            --ignore <boxes>   Repeatable. Don't count what differs here: a box of <a>, frames as in "boxes", a .frames file for all of its frames,
                               or the list from "boxes" for what its notes left out; its background colors are then used too. "different":0 then means that nothing else changed. Adds ignored (count of pixels that differ there).
            --empty <colors>   Treat these colors as transparent in both, to compare a sprite with a sheet that has a background.
            --out <diff.png>   Also write <a> at a quarter of its opacity, with the pixels that differ in solid magenta.
            --relation         Print how each picture relates to the first one: the same, mirrored, moved x,y to the right and down, or
                               mirrored and moved. Takes any number of pictures or frames, also of different sizes; frames are
                               compared as they are on the sheet. Columns and rows are counted from the top-left corner of each box.
                               Only relations that fit every pixel are said, and all of them when several fit, as with a symmetric
                               picture. When a move takes a part out of the picture, says how many pixels that is.
                               When none fits all of it, splits the picture into the fewest parts, by rows and by columns, that one
                               fits each, such as "rows 0..7 the same; rows 8..15 mirrored left-right around the middle". A row that
                               fits two parts is in the first. Rows of the first picture that are nowhere in the other one are not
                               named. A move, or a mirror line other than the middle, is only said for 3 rows or columns or more.
                               When neither split covers all of it, also prints how many pixels differ for each relation tried: the
                               same and mirrored around the middle, and each of these moved so that the top-left corners of the boxes
                               around all that isn't transparent meet. Pixels that a move takes out of the picture count too.
                               Pictures with the same answer share a line. Can't be used with --out or --ignore.
            """,
            """
            pngcli diff Sheet.png NewSheet.png --out diff.png
              pngcli diff Sheet.png:0,0,32,48 head.sprite#head:2,12,32,48
              pngcli diff Sheet.png NewSheet.png --ignore hero.achj#WalkDown
              pngcli diff Sheet.png Rebuilt.png --ignore boxes.txt
              pngcli diff Sheet.png:0,0,16,16 Sheet.png:16,0,16,16 --relation
              pngcli diff hero.achj#Walk --relation
            """),
        new("tiles",
            "Count the different tiles of a tile set, list the cells of each, and compare edges that meet",
            "pngcli tiles <image> --grid w,h [--field <cell> [--out <look.png>]] [--beside \"<cell> <cell>\"]... [--above \"<cell> <cell>\"]... [--empty <colors>]",
            """
            <image> is a .png, .sprite or .sheet, optionally with a box, such as Tiles.png:0,0,128,64. --grid is the size of a tile,
            counted from the top-left corner. A cell is column,row from 0,0. 2..5,0..1 is columns 2 to 5 of rows 0 and 1.
            Prints how many cells are empty, how many tiles are different, and how many when mirrored ones count as one. Empty cells are
            in neither. Then the empty cells, the cells whose tile is nowhere else, and a line for each other tile, named by its first cell,
            with the cells that have it and those that have it mirrored. "left-right or up-down" means that both give the same
            picture. Lists up to 100 tiles, and says how many more there are.
            With any of the next three options, prints only what they ask for: how many of the pixel pairs that meet differ, the average over
            all pairs, the largest, and each row or column that differs. A difference is the largest one in red, green, blue or
            opacity, from 0 to 255. Against a fully transparent pixel only opacity counts.
            --field <cell>       The tile beside itself and above itself.
            --out <look.png>     With --field: also a picture of the tile 4 times in each direction, and next to it one tile moved by
                                 half its size, so that its edges meet in the middle.
            --beside "<a> <b>"   Repeatable. The right edge of <a> with the left edge of <b>.
            --above "<a> <b>"    Repeatable. The bottom edge of <a> with the top edge of <b>.
            --empty <colors>     Treat these colors as transparent, such as 008000,FF00FF.
            """,
            """
            pngcli tiles Tiles.png --grid 16,16
              pngcli tiles Tiles.png --grid 16,16 --field 3,0 --out field.png
              pngcli tiles Tiles.png --grid 16,16 --beside "3,0 4,0" --above "3,0 3,1"
            """),
        new("preview",
            "Enlarge images in one titled picture to look at, side by side or on top of each other",
            "pngcli preview <out.png> --view \"<title>=<image>[ + <image>]...\"... | --frames <frames>... [--zoom <n>] [--columns <n>] [--onion]",
            """
            For looking at only; never use the picture as game art. Gray squares show through where a view is transparent.
            --view <title>=<image>   Repeatable. An image is a .png, .sprite or .sheet, optionally followed by a layer of the
                                     sprite, the box to show and where that goes: art.sprite#hat:x,y,w,h@x,y. Without a box it is the whole file, and without a position it
                                     goes at 0,0. Further images after " + " are blended on top, so list what is behind first. A
                                     position can be negative, such as a hat's that sticks out above the head.
                                     hero.achj#WalkDown/0 is one frame of an animation.
            --frames <frames>        Repeatable, instead of --view. Every frame with its number: hero.achj#WalkDown, or a .frames file
                                     to see each frame before and after its drawing. Frames are shown as in the game, and the
                                     title says when that is mirrored, upside down or turned. --view shows them as on the sheet.
                                     Room that is empty in all of them is left out.
                                     With several files, each file is a column and each frame a row, lined up by the offsets. Many rows go on
                                     in a second part beside the first when that shows them larger.
                                     A column can have a name: "Before=hero.achj#Walk*". Selections with the same name are one column.
            --zoom <n>               Picture pixels per image pixel. Default: 10, or the most that fits.
            --view empty             Leaves a cell empty. --view new-row goes on in the next row and leaves the rest of this one empty; without
                                     --columns, the longest row then says how many there are.
            --columns <n>            Views in a row. Default: as many as make the picture nearly square, or for a table the parts that show it largest;
                                     there, 3 files with --columns 6 are two parts side by side.
            --onion                  Shows the view before, or the frame before in the same chain, faintly behind each one, so that jitter
                                     shows as a rim. The offsets of an animation's frames are only used to line up several files.
            Every view shows the same area, the one that holds all images. Views are lined up at the bottom of their first image, so a
            character with a hat stands level with one without. Give a first image a position, such as @0,0, to line up at 0,0 instead.
            A picture over 2000 pixels wide or high is refused, because it gets shrunk when it is looked at; the message says what fits.
            Prints one line of JSON: width, height, zoom and area (the x,y,w,h each view shows).
            """,
            """
            pngcli preview look.png --view "Before=Sheet.png:0,0,32,48" --view "After=head.png"
              pngcli preview look.png --view "Hat=head.png + hat.png@4,-3" --view "Cape behind=cape.png@2,20 + head.png"
              pngcli preview look.png --frames hat.frames
              pngcli preview look.png --frames hero.achj#Walk --onion --columns 4
              pngcli preview look.png --frames "Before=hero.achj#Walk*" --frames "New hat=hero2.achj#Walk*"
            """),
        new("lineup",
            "Show sprites side by side on one floor line and one background, to see whether they belong together",
            "pngcli lineup <out.png> <image | all.sheet | folder | hero.achj#chain>... [--zoom <n>,<n>...] [--numbered] [--background <color>] [--empty <colors>]",
            """
            For looking at only. Each sprite is cut to what is visible and stands with its lowest pixel on the floor, in the order given.
            An image can be a box on a sheet, such as Sheet.png:0,0,32,48. Frames are shown as in the game.
            --zoom <n>,<n>...       Picture pixels per image pixel, with a row of all sprites for each, such as 1,6. Default: 10, or the most that fits.
            --numbered              Numbers in place of names, for someone who should not know which one is new. The names are only printed.
            --background <color>    RRGGBB. Default: A0A0A0, or another when a sprite has that color. Use one from the game.
            --empty <colors>        Colors of a sheet's background to leave out, such as 008000,FF00FF.
            A picture over 2000 pixels wide or high is refused, and the message says what fits.
            Prints one line of JSON: width, height and zoom. With --numbered, then a line with the number and name of each sprite.
            """,
            """
            pngcli lineup look.png Sheet.png:0,0,32,48 new.sprite Sheet.png:32,0,32,48 --zoom 1,6 --numbered
            """),
        new("animate",
            "Make an animated GIF, a still that marks what changes in each step, and check that solid parts stay the same",
            "pngcli animate <out.gif> <image | hero.achj#chain>... [--times <s>,<s>...] [--solid <part>]... [--covered <part>]... [--scale <n>] [--background <color>] [--title <text>]",
            """
            The frames play in the order given, over and over. An image can be given twice, and can be a box on a sheet, such as
            Sheet.png:0,0,32,48. Images stand on the same bottom edge; frames of an animation go where the game shows them. A line
            marks the floor, below the lowest pixel of all frames.
            Next to <out.gif> it writes <out>-still.png, for anyone who can't see motion. It has every frame with its time, and below
            it the frame in gray with what changed since the one before: came, gone or another color. The first frame is compared
            with the last one, because that is where the loop closes.
            --solid <part>     Repeatable. A part that may move by whole pixels and has to look the same in every frame, such as a beak: a
                               layer of the first frame, or a box in it as x,y,w,h or beak=x,y,w,h. In a .sprite that has a layer
                               with that name, the layer is checked; anywhere else the part is looked for in the picture. When it grew,
                               shrank, changed color or is behind something in one frame and not in another, the command says in
                               which frame, rows and pixels, marks them in the still and ends with exit code 2. Both pictures are
                               written all the same.
                               In a picture, other places can look like the part. When there are fewer of them than in the first frame,
                               it fails too, because the part or another one changed. A line with UNSURE or "note:" says what
                               can't be told from the picture; a layer with the same name in every frame settles it.
            --covered <part>   The same for a part that something else may be in front of. In a picture without layers, any other color on
                               the part then counts as something in front of it, so use layers to be sure.
            --times <s>,<s>    How long each frame is shown, in seconds: one for all, or one for each. Default: as in the animation
                               file, or 0.1 for images. A GIF counts in hundredths of a second, and 0.02 is the shortest.
            --scale <n>        Picture pixels per image pixel. Default: 10, or the most that fits. The still uses a smaller one when it has to.
            --background <color>    RRGGBB. Default: A0A0A0, or another when a frame has that color.
            --title <text>     Written above the picture.
            A box is counted from the corner of the first frame, as the game shows it. So are the rows and pixels of a frame that is wrong.
            Prints one line of JSON: width, height, scale, frames and seconds. Then the still's path, a line for each frame with its
            time and the columns of its lowest row, on the floor or above it, one for each step with what changed, and one for each part with how
            far it moved from its place in the first frame. Columns and boxes in these lines are counted from the first frame's corner.
            """,
            """
            pngcli animate walk.gif walk0.sprite walk1.sprite walk2.sprite --times 0.15,0.1,0.15 --solid beak --solid head
              pngcli animate walk.gif hero.achj#WalkRight --solid helmet=8,2,16,10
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

            Art to keep working on: make a .sprite with "sprite", add parts with "layer", "shape" or "band", change them with
            "fill", "recolor", "flip", "mirror", "move" and "grow" or edit its text, "preview" it and look, then "draw" the PNG.
            A whole sprite sheet: "boxes" finds its sprites, "cut" makes them once, edit those, and "draw" the .sheet.
            A part on a whole animation: draw it on one frame, "follow" puts it on the others, "preview --frames" shows them all,
              and "draw --ops" puts them into the sheet and writes the change to the animation for "aecli edit".
            Another hero from an animation, with other colors: "recolor hero.achx --out hero2.png".
            A new sprite for existing art: "measure" it --against that art, then look at both in a "lineup".
            A walk or other motion: "animate" it with --solid for each part that has to stay the same, and look at the still.
            A tile set: "tiles" lists its different tiles, and compares the edges of two of them.
            A quick change to a PNG: "pixels" to a file, edit the rows, "draw", then "preview" before and after and look.
            An output path can also be given as "--out <path>".
            """.ReplaceLineEndings("\n");
    }

    public static string For(CommandHelp c) =>
        $"{c.Summary}\n\nUsage: {c.Usage}\n\n{c.Details}\n\nExample:\n  {c.Example}".ReplaceLineEndings("\n");
}
