---
name: pngcli
description: "pngcli, the command-line tool for drawing, layering, pasting, comparing and previewing pixel art, and for matching an existing art style. Triggers: .sprite, .sheet and .frames files, drawing or editing a sprite, reading the pixels of a PNG, putting a sprite into a sprite sheet, checking which pixels of a PNG changed, looking at a sprite enlarged or on top of another, putting a hat or other part on every frame of an animation, taking a sprite sheet apart, listing or checking a palette, finding recolored copies, drawing a sprite that has to look like others, drawing or checking a walk or other animation, making a GIF, checking whether two pictures are mirrored or moved, counting the tiles of a tile set, checking the seams of a tile."
---

# pngcli

Run `pngcli --help`, then `pngcli <command> --help` before using a command; the help is the only command reference. When a job takes many calls or a one-off script, a command is missing: add it to the source, https://github.com/vchelaru/pngcli, with a help entry and a test, then use it. If you may not change that repository, finish the job and say which command was missing.

## Working rules

- **Keep art as a `.sprite`, with a layer for each part that may change on its own**, such as the hat apart from the head. Edit its text, commit it, and `draw` the PNG from it; never make it again from the PNG, which has no layers. `pngcli sprite --help` describes the file.
- **Start a part that has to fit, such as a helmet, with `shape`**, which makes a layer from the outline of another one. Add `--round 60 --symmetrical left-right` when hair or ears would leave bumps in it. Then draw the details into it. When there is no room, `resize` the sprite first; it keeps every layer in its place.
- **Draw with commands before typing rows:** `band` for a strap or any line that slopes or curves and is about 4 pixels or wider, `fill`, `mirror` for the other half of a symmetrical part, `flip`, `move` to shift a box or some rows, and `grow` to make a part thicker. Type rows for the details that are left.
- **After `grow`, look at the boxes it lists as `unsure`.** It picks what to repeat by color only.
- **Give each part its own color characters**, even for a color another part has. Two characters may share a color, and only then can one part be recolored alone. The other commands reuse a character the sprite has; `recolor` gives a part its own, even with `--to` set to the color it has now.
- **For a recolored version of an enemy or item, copy its sprites and use `recolor` with all the files and one `--map`.** When it says the light to dark order changed, pick new colors by the brightness that `palette` prints.
- **For a second hero or enemy from an animation, use `recolor hero.achx --out hero2.png`** with one `--map` for each part that has its own shades. It writes the new sheet and animation file. Then compare them with `preview --frames "Before=hero.achx" --frames "Second hero=hero2.achx"`.
- **For new clothes that share colors with skin or hair, recolor one frame** with `recolor` and boxes, then let `repaint` carry it to the other frames. Look at the places it is NOT SURE of, correct them with `fill` in its .sprite, and recolor a frame of the back view as well.
- **To work on one layer, write `art.sprite#hat`** for `pixels`, `diff` and `preview`. `pixels` numbers the rows and columns, so don't count them by hand.
- **Work in a loop: edit, preview, look.** `preview` before and after in one picture and open that picture. Repeat until it looks right; a grid that reads well can still look wrong.
- **Draw a part once and let `follow` put it on the rest of the animation.** Then open `preview --frames hat.frames` and look at every frame, those it was NOT SURE of first, and add `--onion` to see jitter; it compares pixels, and a back view can match a front view. Fix a frame by changing its line. When it is not sure because an arm or leg next to the drawing moves, use `--track` on a part that keeps its shape, such as a hat or belt. A frame that was not placed has a line starting with `#`: switch it on only for the same view, and draw another direction as its own layer.
- **For a part that is drawn again in each pose, such as a cape, keep the poses as layers of one `.sprite`.** Write the `.frames` lines yourself, such as `Walk*/0 at 0,0` below `drawing cape.sprite#walk0 behind on hero.achj`. Put parts that only move, such as the clasp, in with `follow`; a frame can have several drawings. A layer can start at a negative position, so a pose that reaches out of the frame on the left needs no shifting. Start each pose from `pixels cape.sprite#walk0 --over hero.achj#Walk/0`, and give the changed grid to `layer`.
- **For a frame that the game mirrors, work `in-game`.** `pixels --in-game` prints it as the pictures show it, and a drawing made on that goes below `drawing cape.sprite#left0 in-game on hero.achj`. Without the word, a drawing is mirrored along with the frame and counts on the sheet, where a bigger x moves it left; that is right for one drawing that serves both directions.
- **Mark a hand or neck as a `point` before placing the first item on it**, in a `.frames` file of its own. Look at it with `preview --frames`. Every later item then takes one line, such as `Walk*/* at hand -4,-4`; see `pngcli follow --help`.
- **For a drawing with several layers, or one that goes behind the character,** such as a backpack with a strap, keep the character as a layer between them and use `follow --around <that layer>`. The sprite then looks as the frame will.
- **To put followed frames into the game, use `draw hat.frames HeroHat.png --ops hat.json`, then `aecli edit`** with that file on a copy, as `draw` prints it, then render each changed chain with `aecli render` and look. Add `--new-boxes` when the old frames have to stay on the sheet, and `--one-texture` when it says TWO TEXTURES. Don't work out boxes or offsets by hand from `--cells`. Add the chains it lists as WITHOUT THE DRAWING, often the mirrored walk, with the command it prints, unless they should stay as they are.
- **For a one-time change to a PNG, use a plain grid:** save `pixels --box` to a file, edit the rows, and `draw` it.
- **Look at a sprite where it will be used**, such as a hat on the head: `preview` with `+` between the images, back to front.
- **For a sheet that keeps changing, `cut` it once and edit the sprites**, then `draw` the `.sheet`. Give `cut` the animation file that uses the sheet. When there is none, `boxes` suggests a list; open its `--out` picture before you `cut`. Put `note: text` in place of the name of a line that is no sprite, give a name to a `note:` line that is one, and read the other notes: they give the command for sprites that touch or fell apart. When you run `boxes` again after naming, add `--names` with the old list. Check `outsidePixels`: art in no box is missing from the new sheet.
- **When `cut` or `sprite` made a background color transparent, look at the `enclosed` areas** in the `cut --marked` picture. A hole in the drawing is fine; `fill` an area that belongs to it.
- **After drawing in an existing style, run `palette --only`** with a sprite of that style, to find colors that crept in.
- **To put a sprite into a sheet that is only a PNG**, `place` it with `--at` set to the box's x,y; it takes several at once. `diff --ignore` with the same boxes then shows that nothing else changed.
- **Check every edit** with `diff --out` against the original, and look at the picture. For a sprite, diff the layers that should not have changed. The bounds show at once when an edit went outside the sprite.
- **To find out whether pictures or frames are the same, mirrored or moved, use `diff --relation`** with all of them at once, not `pixels` and counting. On a solid background add `--empty`.
- **For a tile set, `tiles --grid 16,16`** lists the different tiles and their cells. `--field` with `--out` draws one next to itself, and moved by half so that its edges meet in the middle; open that picture. `--beside` and `--above` give the pixel differences where two tiles meet. The numbers don't say whether a seam is wrong: a brick edge differs on purpose.
- **The same letter can be another color in another file.** Read the colors of both before copying rows between two. In a printed grid the letters also shift when the picture changes; in a `.sprite`, and in a grid printed from one, they stay.
- **`place` replaces, transparent pixels included.** A new sprite that is smaller than the old one leaves the old one's edges around it, so keep the box the same size.
- **In Git Bash, write paths inside `--view` as `C:/...`.** Git Bash turns `/c/...` into a Windows path only when it starts the argument.

## Animations

- **Name every part that must not change shape with `--solid` in `animate`**, such as the beak, head or helmet, and run it after each edit of a frame. People and agents miss a beak that is a pixel longer in one frame when they only look. Keep such a part as a layer with the same name in every frame's `.sprite`. Look yourself where it prints UNSURE or a note; that part is not checked.
- **To check a walk, open the still that `animate` writes, not the GIF**, which shows an agent only its first frame. Ask of each step:
  - Which foot stays on the floor? Compare the floor columns it prints. The planted foot stays put when the picture moves along, or slides back by the same amount in every step when the figure walks in place.
  - What changes for no reason? Marks on a part that should rest, or that only moves, are flicker.
  - How does the loop close? The step from the last frame to the first should be as big as the others.

## Matching an existing style

- **Measure the references first**, before drawing: `measure` with several sprites of that style, then the new one with `--against` them. Fix or justify each `*`.
- **Form gives a new sprite away more than colors and outline do.** Before drawing, enlarge the references with `lineup`, write down their answers to these, and do the same:
  - What big masses is a figure built from, and how do they join: flowing into each other, or as separate parts?
  - Which parts do inner lines describe, how long are they, and are there any at all?
  - Where does shading sit, and what shape do its areas have: patches, bands, dithering, or flat color?
  - What does a face have, how big is it, and what makes its expression?
  - How are hands and feet drawn: color, size against the body, and stance?
- **Then judge in a `lineup --numbered` with real sprites, by an agent that doesn't know which one is new.** Put the new one in a random place, and give the judge only the picture, because the command prints the names. Ask which one doesn't belong and why.
- **Fix the details the judge named and keep the character.** Simplifying a figure until it no longer reads is worse.
