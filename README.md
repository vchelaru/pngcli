# pngcli

Command-line tool that lets AI agents draw, edit, combine, compare and look at pixel art, written in C#. Art lives in a `.sprite`, a text file with one character per pixel, named layers and one list of colors:

```
size 6,5

colors:
K 27212A outline
R A43C36
S EFA38C

layer head at 0,2
.KKKK.
KSKSKK
.KKKK.

layer hat at 0,0
..KK..
.KRRK.
KRRRRK
```

The text is the source and the PNG is made from it. Recoloring or moving the hat changes one line, so git shows exactly what an edit did.

```
pngcli sprite Sheet.png head.sprite --box 0,0,32,48
pngcli resize head.sprite --left 2 --top 12 --right 2
pngcli layer head.sprite hat.png hat --at 6,0
pngcli shape head.sprite base helmet --outline 27212A --fill 8E9CAE --box 0,0,36,34 --round 60 --symmetrical left-right
pngcli band head.sprite#strap --through "2,25 18,22 34,25" --thickness 5 --outline 27212A --fill 5B6C8C --inside base
pngcli grow head.sprite#strap --bottom 1
pngcli recolor head.sprite#strap --from 27212A --to 4A3226
pngcli recolor walk0.sprite walk1.sprite --map "B82800=1860B8,F88800=40B8D8"
pngcli mirror head.sprite#helmet:0,0,18,34 right
pngcli diff Sheet.png:0,0,32,48 head.sprite#base:2,12,32,48
pngcli preview look.png --view "Before=Sheet.png:0,0,32,48" --view "After=head.sprite"
pngcli draw head.sprite head.png
```

`diff --relation` says how pictures, or the frames of an animation, are made from the first one: the same, mirrored around which line, moved by x,y, or part by part. `tiles` counts the different tiles of a tile set, lists the cells of each, and prints the pixel difference where two edges meet:

```
pngcli diff walk0.png walk1.png walk2.png --relation
pngcli tiles Tiles.png --grid 16,16
pngcli tiles Tiles.png --grid 16,16 --field 3,0 --out field.png --beside "3,0 4,0"
```

A `.sheet` lists sprites and where each goes on a sprite sheet. `cut` makes one from an existing sheet PNG and a list of boxes, and `draw` writes it as a PNG again:

```
size 1024,1024

player/head.sprite at 0,0
player/hat.sprite at 32,0
```

`boxes` finds the sprites on a sheet, also on one laid out for people, with a solid background, cells, labels and palettes. Its picture shows what it took for a sprite and what it left out:

```
pngcli boxes Sheet.png --out found.png > boxes.txt
pngcli cut Sheet.png boxes.txt art/Sheet.sheet
pngcli draw art/Sheet.sheet Rebuilt.png
pngcli diff Sheet.png Rebuilt.png --ignore boxes.txt
pngcli recolors art/Sheet.sheet
pngcli palette new.sprite --only art/hero.sprite
pngcli measure new.sprite --against art/Sheet.sheet
pngcli lineup look.png art/hero.sprite new.sprite art/enemy.sprite --zoom 1,6 --numbered
```

`animate` makes a GIF from sprites or frames of an animation, and a still picture that marks what changed in each step. It fails when a part named with `--solid` isn't the same in every frame:

```
pngcli animate walk.gif walk0.sprite walk1.sprite walk2.sprite --times 0.15,0.1,0.15 --solid beak --solid head
```

A `.frames` file puts a part that was drawn once, such as the hat, on every frame of an animation. `follow` writes it, with the place in each frame found from how the art moves, and changing a place is one line:

```
pngcli follow hat.frames head.sprite#hat hero.achj#WalkDown
pngcli repaint red.frames idle.sprite hero.achj
pngcli preview look.png --frames hat.frames
pngcli draw hat.frames HeroHat.png --ops hat.json
aecli edit hero.achj --ops hat.json
```

```
drawing head.sprite#hat on hero.achj

WalkDown/0 at 0,-6
WalkDown/1 at 0,-5
```

A place can also be a named point that is written once for each frame, so a sword and then a shield both go `at hand`. With `in-game`, a drawing and its places are as the game shows a mirrored frame, and `pixels --in-game` prints the frame that way:

```
point hand in-game on hero.achj

WalkLeft/0 at 11,27

drawing shield.sprite in-game on hero.achj

WalkLeft/* at hand -4,-4
```

The frames come from an `.achj` or `.achx` animation file, which pngcli never changes. A frame can have several drawings, such as a cape with a layer for each pose and a clasp in front of it. A drawing can also go behind the character, or partly behind and partly in front, such as a backpack and its strap: keep the character as a layer between the two, and use `follow --around <layer>`. `repaint` gives every frame the new colors that one frame got, also when skin and clothes share colors. `draw --ops` moves frames that need more room to free spots on the sheet, and writes the new boxes and offsets as operations for `aecli`, the FlatRedBall2 animation tool, which changes the file. `--one-texture` moves the rest of the animation to the new sheet too.

For a quick change to a PNG, `pixels` prints it as one plain grid and `draw` turns the edited grid back.

Run `pngcli --help` for the command list and `pngcli <command> --help` for each command's options and an example. The help (`src/Help.cs`) is the only command reference; keep it current when changing a command.

Building, testing and releasing: [SETUP.md](SETUP.md). Working rules for Claude: [`.claude/skills/pngcli/SKILL.md`](.claude/skills/pngcli/SKILL.md), which also ships in the release zip.

`recolor` also makes a second hero from an animation: a new sheet with other colors in the boxes of the frames, and a new animation file that shows it. `preview` compares the two frame by frame, as the game shows them:

```
pngcli recolor hero.achx --map "472D3C=2B5742,5E3643=397B44" --map "A93B3B=A05B53:0,23,16,9" --out hero2.png
pngcli preview look.png --frames "Before=hero.achx" --frames "Second hero=hero2.achx"
```

## Known limits

- A sprite or a grid holds up to 93 colors. Art with more is refused; keep it as a PNG.
- Animation files are read only with Pixel coordinates, not UV.
- `boxes` guesses. Sprites that touch come out as one until `--grid` splits them; it suggests how, but misses some and can take a single big drawing for tiles. Letters drawn with an outline or in several colors can come out as sprites.
- `recolors` doesn't find a copy that has two of the colors made one.
- `diff --relation` finds only exact relations. A move that takes parts out of the picture both sideways and up or down is not called a fit; only its count of differing pixels is printed.
- `tiles` reads tiles with no space between them.
- `follow` tells frames apart by their pixels. A plain round head can look 97% the same from behind, so look at the frames it is NOT SURE of. `--track` follows one part of the art, such as a hat, when the rest moves on its own.
- `repaint` finds clothes by the art around each pixel. Check the places it is NOT SURE of, and recolor a frame of each view that looks different.
- PNGs with 16 bits per channel are refused.
- Written PNGs are always 32-bit RGBA, and keep no metadata.
