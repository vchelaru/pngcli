---
name: pngcli
description: "pngcli, the command-line tool for reading, drawing, pasting and comparing PNG pixel art as text. Triggers: drawing or editing a sprite, reading the pixels of a PNG, putting a sprite into a sprite sheet, checking which pixels of a PNG changed."
---

# pngcli

Run `pngcli --help`, then `pngcli <command> --help` before using a command; the help is the only command reference. When a PNG job takes many calls or a one-off script, add the missing command or option first, with a help entry and a test, then use it.

## Working rules

- **To edit a sprite in a sheet**, save `pixels --box` to a file, edit the rows, `draw` it, and `place` it with `--at` set to the box's x,y.
- **Check every edit** with `diff --out` against the original, and look at the picture. The bounds show at once when an edit went outside the sprite.
- **Characters are given out by pixel count**, so the same letter can be another color in another grid. Read the colors below each grid before copying rows between two.
- **`place` replaces, transparent pixels included.** A new sprite that is smaller than the old one leaves the old one's edges around it, so keep the box the same size.
