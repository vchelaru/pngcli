---
name: pngcli
description: "pngcli, the command-line tool for drawing, layering, pasting, comparing and previewing pixel art. Triggers: .sprite, .sheet and .frames files, drawing or editing a sprite, reading the pixels of a PNG, putting a sprite into a sprite sheet, checking which pixels of a PNG changed, looking at a sprite enlarged or on top of another, putting a hat or other part on every frame of an animation, taking a sprite sheet apart, listing or checking a palette, finding recolored copies."
---

# pngcli

Run `pngcli --help`, then `pngcli <command> --help` before using a command; the help is the only command reference. When a job takes many calls or a one-off script, a command is missing: add it to the source, https://github.com/vchelaru/pngcli, with a help entry and a test, then use it. If you may not change that repository, finish the job and say which command was missing.

## Working rules

- **Keep art as a `.sprite`, with a layer for each part that may change on its own**, such as the hat apart from the head. Edit its text, commit it, and `draw` the PNG from it; never make it again from the PNG, which has no layers. `pngcli sprite --help` describes the file.
- **Start a part that has to fit, such as a helmet, with `shape`**, which makes a layer from the outline of another one. Add `--round 60 --symmetrical left-right` when hair or ears would leave bumps in it. Then draw the details into it. When there is no room, `resize` the sprite first; it keeps every layer in its place.
- **Draw with commands before typing rows:** `band` for a strap or any line that slopes or curves and is about 4 pixels or wider, `fill`, `mirror` for the other half of a symmetrical part, `flip`, and `grow` to make a part thicker. Type rows for the details that are left.
- **After `grow`, look at the boxes it lists as `unsure`.** It picks what to repeat by color only.
- **Give each part its own color characters**, even for a color another part has. Two characters may share a color, and only then can one part be recolored alone. The other commands reuse a character the sprite has; `recolor` gives a part its own, even with `--to` set to the color it has now.
- **For a recolored version of an enemy or item, copy its sprites and use `recolor` with all the files and one `--map`.** When it says the light to dark order changed, pick new colors by the brightness that `palette` prints.
- **To work on one layer, write `art.sprite#hat`** for `pixels`, `diff` and `preview`. `pixels` numbers the rows and columns, so don't count them by hand.
- **Work in a loop: edit, preview, look.** `preview` before and after in one picture and open that picture. Repeat until it looks right; a grid that reads well can still look wrong.
- **Draw a part once and let `follow` put it on the rest of the animation.** Then open `preview --frames hat.frames` and look at every frame, those it was NOT SURE of first; it compares pixels, and a back view can match a front view. Fix a frame by changing its line. When it is not sure because an arm or leg next to the drawing moves, use `--track` on a part that keeps its shape, such as a hat or belt. A frame that was not placed has a line starting with `#`: switch it on only for the same view, and draw another direction as its own layer.
- **For a drawing with several layers, or one that goes behind the character,** such as a backpack with a strap, keep the character as a layer between them and use `follow --around <that layer>`. The sprite then looks as the frame will.
- **To put followed frames into the game, use `draw hat.frames HeroHat.png --ops hat.json`, then `aecli edit`** with that file, then render each changed chain with `aecli render` and look. Add `--new-boxes` when the old frames have to stay on the sheet. Don't work out boxes or offsets by hand from `--cells`. Add the chains it lists as WITHOUT THE DRAWING, often the mirrored walk, with the command it prints, unless they should stay as they are.
- **For a one-time change to a PNG, use a plain grid:** save `pixels --box` to a file, edit the rows, and `draw` it.
- **Look at a sprite where it will be used**, such as a hat on the head: `preview` with `+` between the images, back to front.
- **For a sheet that keeps changing, `cut` it once and edit the sprites**, then `draw` the `.sheet`. Give `cut` the animation file that uses the sheet. When there is none, `boxes` suggests a list; open its `--out` picture before you `cut`. Put `note: text` in place of the name of a line that is no sprite, give a name to a `note:` line that is one, and read the other notes: they give the command for sprites that touch or fell apart. When you run `boxes` again after naming, add `--names` with the old list. Check `outsidePixels`: art in no box is missing from the new sheet.
- **When `cut` or `sprite` made a background color transparent, look at the `enclosed` areas** in the `cut --marked` picture. A hole in the drawing is fine; `fill` an area that belongs to it.
- **After drawing in an existing style, run `palette --only`** with a sprite of that style, to find colors that crept in.
- **To put a sprite into a sheet that is only a PNG**, `place` it with `--at` set to the box's x,y; it takes several at once. `diff --ignore` with the same boxes then shows that nothing else changed.
- **Check every edit** with `diff --out` against the original, and look at the picture. For a sprite, diff the layers that should not have changed. The bounds show at once when an edit went outside the sprite.
- **The same letter can be another color in another file.** Read the colors of both before copying rows between two. In a printed grid the letters also shift when the picture changes; in a `.sprite`, and in a grid printed from one, they stay.
- **`place` replaces, transparent pixels included.** A new sprite that is smaller than the old one leaves the old one's edges around it, so keep the box the same size.
- **In Git Bash, write paths inside `--view` as `C:/...`.** Git Bash turns `/c/...` into a Windows path only when it starts the argument.
