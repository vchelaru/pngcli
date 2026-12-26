# pngcli

Command-line tool that lets AI agents read, draw, combine, compare and look at PNG pixel art, written in C#. It prints a sprite as text, one character per pixel, and turns the edited text back into a PNG:

```
box 0,0,5,4
0 .AAA.
1 ABBBA
2 ABCBA
3 .AAA.
colors:
A 27212A 10
B AA6669 5
C FFFFFF80 1
```

The way to work is a loop: print the sprite, edit the text, draw it, preview it enlarged next to the original or on top of another sprite, and look.

```
pngcli pixels Sheet.png --box 0,0,32,48 > head.txt
pngcli draw head.txt head.png
pngcli preview look.png --view "Before=Sheet.png:0,0,32,48" --view "After=head.png" --view "Hat=head.png + hat.png@4,-3"
```

Run `pngcli --help` for the command list and `pngcli <command> --help` for each command's options and an example. The help (`src/Help.cs`) is the only command reference; keep it current when changing a command.

Building, testing and releasing: [SETUP.md](SETUP.md). Working rules for Claude: [`.claude/skills/pngcli/SKILL.md`](.claude/skills/pngcli/SKILL.md), which also ships in the release zip.

## Known limits

- A grid shows up to 93 colors. An area with more is refused.
- PNGs with 16 bits per channel are refused.
- Written PNGs are always 32-bit RGBA, and keep no metadata.
