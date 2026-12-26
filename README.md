# pngcli

Command-line tool that lets AI agents read, draw, combine and compare PNG pixel art, written in C#. It prints a sprite as text, one character per pixel, and turns the edited text back into a PNG:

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

Run `pngcli --help` for the command list and `pngcli <command> --help` for each command's options and an example. The help (`src/Help.cs`) is the only command reference; keep it current when changing a command.

Building, testing and releasing: [SETUP.md](SETUP.md). Working rules for Claude: [`.claude/skills/pngcli/SKILL.md`](.claude/skills/pngcli/SKILL.md), which also ships in the release zip.

## Known limits

- A grid shows up to 93 colors. An area with more is refused.
- PNGs with 16 bits per channel are refused.
- Written PNGs are always 32-bit RGBA, and keep no metadata.
