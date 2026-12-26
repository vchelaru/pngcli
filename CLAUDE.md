# pngcli

**Core principle: changes are diffable.** A small change to the content makes a small, readable change in git. Check every new command, file format and output layout against this before building it.

Art that is kept is a `.sprite` (`src/Sprite.cs`). Its color characters are fixed once given out: no command reassigns, reorders or reformats what it didn't add, and nothing that can be counted from the rest is stored. A `.sheet` (`src/SpriteSheet.cs`) has one line per sprite, so moving one changes one line. The grid that `pixels` prints is for quick edits only; it gives out characters by how common each color is, so they shift between two prints.

How to use the tool: [`.claude/skills/pngcli/SKILL.md`](.claude/skills/pngcli/SKILL.md). Building, testing and releasing: [SETUP.md](SETUP.md).
