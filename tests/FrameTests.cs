using Xunit;
using static PngCli.Tests.TestFiles;

namespace PngCli.Tests;

public class FrameTests
{
    const uint K = 0x202020FF, R = 0xC04040FF, B = 0x4060C0FF, W = 0xE0E0E0FF, Red = 0xFF0000FF, Clear = 0;

    /// <summary>An 8x8 head from the front, a pixel lower in each frame that is asked to be, then the same head from the side.</summary>
    static uint[] Head(int down, bool side = false)
    {
        string[] front = [".KKKKKK.", "KRRRRRRK", "KRRRRRRK", "KWBWWBWK", "KWWWWWWK", ".KKKKKK."];
        string[] left = ["..KKKK..", ".KWWWBRK", "KBKWBBBK", "KWWWBBBK", ".KWBBBK.", "..KKK..."];
        var rows = Enumerable.Repeat("........", 1 + down).Concat(side ? left : front);
        return [.. rows.Concat(Enumerable.Repeat("........", 8)).Take(8).SelectMany(r => r).Select(c => c switch { 'K' => K, 'R' => R, 'B' => B, 'W' => W, _ => Clear })];
    }

    /// <summary>A new folder with a 32x8 sheet of four heads, and hero.achj and hero.achx with the frames Walk/0 to Walk/2 and Side/0 on it.</summary>
    static string Folder()
    {
        var folder = Directory.CreateDirectory(NewPath("")).FullName;
        uint[][] heads = [Head(0), Head(1), Head(0), Head(0, side: true)];
        File.Copy(WritePng(32, [.. Enumerable.Range(0, 8).SelectMany(y => heads.SelectMany(h => h.Skip(y * 8).Take(8)))]), Path.Combine(folder, "sheet.png"));
        Directory.CreateDirectory(Path.Combine(folder, "anim"));
        File.WriteAllText(Path.Combine(folder, "anim", "hero.achj"), $$"""
            { "coordinateType": "Pixel", "animationChains": [
              { "name": "Walk", "frames": [{{Json(0)}}, {{Json(8)}}, {{Json(16)}}] },
              { "name": "Side", "frames": [{{Json(24)}}] },
              { "name": "SideFlipped", "frames": [{{Json(24)}}] } ] }
            """);
        File.WriteAllText(Path.Combine(folder, "anim", "hero.achx"), $"""
            <?xml version="1.0"?>
            <AnimationChainArraySave><CoordinateType>Pixel</CoordinateType>
              <AnimationChain><Name>Walk</Name>{Xml(0)}{Xml(8)}{Xml(16)}</AnimationChain>
              <AnimationChain><Name>Side</Name>{Xml(24)}</AnimationChain>
            </AnimationChainArraySave>
            """);
        // The hat was drawn over Walk/0, on a canvas with 2 more rows above it.
        File.WriteAllText(Path.Combine(folder, "head.sprite"), """
            size 8,10

            colors:
            K 202020
            R C04040
            B 4060C0
            W E0E0E0
            H FF0000

            layer base at 0,3
            .KKKKKK.
            KRRRRRRK
            KRRRRRRK
            KWBWWBWK
            KWWWWWWK
            .KKKKKK.

            layer hat at 1,2
            ..HH..
            HHHHHH
            """);
        return folder;

        static string Json(int left) => $$"""{ "textureName": "../sheet.png", "leftCoordinate": {{left}}, "rightCoordinate": {{left + 8}}.0, "topCoordinate": 0, "bottomCoordinate": 8 }""";
        static string Xml(int left) => $"<Frame><TextureName>..\\sheet.png</TextureName><LeftCoordinate>{left}</LeftCoordinate><RightCoordinate>{left + 8}</RightCoordinate><TopCoordinate>0</TopCoordinate><BottomCoordinate>8</BottomCoordinate></Frame>";
    }

    static string In(string folder, string name) => $"{folder}/{name}";

    /// <summary>A PNG of an image with left and right swapped.</summary>
    static string Mirrored(string image)
    {
        var path = NewPath();
        Cli.Run("draw", image, path, "--cells");
        var width = int.Parse(Cli.Run("pixels", image).Split('\n')[0].Split(',')[2]);
        return WritePng(width, [.. PixelsOf(path).Chunk(width).SelectMany(r => r.Reverse())]);
    }

    static string Follow(string folder, params string[] rest) => Cli.Run(["follow", In(folder, "hat.frames"), In(folder, "head.sprite#hat"), .. rest]);

    static string Animation(string text, string extension = ".achj") => WriteText(text, extension);

    // Frames of an animation

    [Theory]
    [InlineData("hero.achj"), InlineData("hero.achx")]
    public void AFrameIsAnImageForEveryCommand(string animation)
    {
        var folder = Folder();
        var frame = In(folder, $"anim/{animation}#Walk/1");
        Assert.StartsWith("box 0,0,8,8\n", Cli.Run("pixels", frame));
        Assert.Contains("\"width\":8,\"height\":8", Cli.Run("sprite", frame, In(folder, "new.sprite")));
        Assert.StartsWith("{\"different\":0,", Cli.Run("diff", frame, In(folder, "new.sprite")));
        Assert.Contains("\"area\":\"0,-2,8,10\"", Cli.Run("preview", NewPath(), "--view", $"A={frame} + {In(folder, "head.sprite#hat")}@0,-2"));
    }

    [Fact]
    public void BoxesListsTheFramesAskedFor()
    {
        var folder = Folder();
        var sheet = Path.GetFullPath(In(folder, "sheet.png")).Replace('\\', '/');
        Assert.Equal($"Side/0 {sheet}:24,0,8,8\nSideFlipped/0 {sheet}:24,0,8,8", Cli.Run("boxes", In(folder, "anim/hero.achj#Side*")));
        Assert.Equal(5, Cli.Run("boxes", In(folder, "anim/hero.achj")).Split('\n').Length);
        Assert.Equal($"Walk/2 {sheet}:16,0,8,8", Cli.Run("boxes", In(folder, "anim/hero.achj#Walk/2")));
    }

    [Theory]
    [InlineData("Walk", "is 3 frames; pick one, such as")]
    [InlineData("Walk/3", "Walk has 3 frame(s), counted from 0, so there is no Walk/3")]
    [InlineData("Run", "its chains are Walk (3), Side (1), SideFlipped (1)")]
    public void AFrameThatIsNotThereIsRefused(string frame, string message) => Refusal.Contains(message, "pixels", In(Folder(), $"anim/hero.achj#{frame}"));

    [Theory]
    [InlineData("{ \"animationChains\": [] }", "in UV coordinates, and only Pixel is read")]
    [InlineData("{ \"coordinateType\": \"UV\", \"animationChains\": [] }", "in UV coordinates, and only Pixel is read")]
    [InlineData("{ \"coordinateType\"", "can't read ")]
    [InlineData("[]", "can't read ")]
    [InlineData("{ \"coordinateType\": \"Pixel\", \"animationChains\": [{ \"name\": \"A\", \"frames\": [{ \"textureName\": \"no.png\", \"rightCoordinate\": 4, \"bottomCoordinate\": 4 }] }] }", "frame A/0: file not found: ")]
    [InlineData("{ \"coordinateType\": \"Pixel\", \"animationChains\": [{ \"name\": \"A\", \"frames\": [{ \"rightCoordinate\": \"x\" }] }] }", "RightCoordinate of frame A/0 is not a number: x")]
    public void ABadAnimationIsRefused(string text, string message) => Refusal.Contains(message, "boxes", Animation(text));

    [Fact]
    public void ABadXmlAnimationIsRefused() => Refusal.Contains("can't read ", "boxes", Animation("<A>", ".achx"));

    [Fact]
    public void AFrameOutsideItsImageIsRefused()
    {
        var folder = Folder();
        File.WriteAllText(In(folder, "far.achj"), "{\"coordinateType\":\"Pixel\",\"animationChains\":[{\"name\":\"A\",\"frames\":[{\"textureName\":\"sheet.png\",\"rightCoordinate\":33,\"bottomCoordinate\":8}]}]}");
        Refusal.Contains("frame A/0: box 0,0,33,8 is outside the 32x8 image", "pixels", In(folder, "far.achj#A"));
    }

    [Fact]
    public void CutTakesTheFramesOfAnAnimation()
    {
        var folder = Folder();
        Assert.Contains("\"placed\":4,\"sprites\":4,\"pngs\":0,\"outsidePixels\":0,", Cli.Run("cut", In(folder, "sheet.png"), In(folder, "anim/hero.achj"), In(folder, "all.sheet")));
        Assert.Equal("size 32,8\n\nWalk/0.sprite at 0,0\nWalk/1.sprite at 8,0\nWalk/2.sprite at 16,0\nSide/0.sprite at 24,0\n", File.ReadAllText(In(folder, "all.sheet")));
        Assert.StartsWith("{\"different\":0,", Cli.Run("diff", In(folder, "sheet.png"), In(folder, "all.sheet")));
    }

    [Fact]
    public void CutRefusesAnAnimationOfAnotherSheet()
    {
        var folder = Folder();
        Refusal.Contains("none of the frames is on ", "cut", WritePng(1, Red), In(folder, "anim/hero.achj"), In(folder, "all.sheet"));
        Assert.False(File.Exists(In(folder, "all.sheet")));
    }

    // Sprites found in a picture

    static string Boxes(string[] rows, params string[] options) =>
        Cli.Run(["boxes", WritePng(rows[0].Length, [.. rows.SelectMany(r => r).Select(c => c == '#' ? Red : Clear)]), .. options]);

    [Fact]
    public void SeparateSpritesAreFoundRowByRow() => Assert.Equal("sprite1 0,1,2,2\nsprite2 5,0,2,2\nsprite3 1,5,1,1", Boxes(
    [
        ".....##",
        "#....##",
        ".#.....",
        ".......",
        ".......",
        ".#.....",
    ]));

    [Theory]
    [InlineData("0", "sprite1 0,0,1,1\nsprite2 2,0,1,1\nsprite3 5,0,1,1")]
    [InlineData("1", "sprite1 0,0,3,1\nsprite2 5,0,1,1")]
    [InlineData("2", "sprite1 0,0,6,1")]
    public void PartsWithASmallGapAreOneSprite(string gap, string expected) => Assert.Equal(expected, Boxes(["#.#..#"], "--gap", gap));

    [Fact]
    public void ASpriteInsideAnotherOnesBoxIsPartOfIt() => Assert.Equal("sprite1 0,0,5,5", Boxes(["#####", "#....", "#....", "#...#", "#...."], "--gap", "0"));

    [Fact]
    public void OnlyTheBoxIsSearched() => Assert.Equal("sprite1 2,0,2,1", Boxes(["####"], "--box", "2,0,2,1"));

    [Fact]
    public void TheFoundListIsWhatCutTakes()
    {
        var sheet = WritePng(4, Red, Clear, Clear, Red);
        var boxes = WriteText(Cli.Run("boxes", sheet, "--out", NewPath()));
        Assert.Contains("\"placed\":2,\"sprites\":2,\"pngs\":0,\"outsidePixels\":0,", Cli.Run("cut", sheet, boxes, Path.Combine(Directory.CreateDirectory(NewPath("")).FullName, "all.sheet")));
    }

    [Fact]
    public void AnEmptyPictureIsRefused() => Refusal.Contains("nothing is visible in", "boxes", WritePng(1, Clear));

    // follow

    [Fact]
    public void ADrawingFollowsTheArt()
    {
        var folder = Folder();
        Assert.Equal("Walk/0 at 0,-2 - the frame it was drawn on\nWalk/1 at 0,-1 - sure, 100% of the art around it is the same\nWalk/2 at 0,-2 - sure, 100% of the art around it is the same; the same picture as Walk/0",
            Follow(folder, In(folder, "anim/hero.achj#Walk")));
        Assert.Equal("drawing head.sprite#hat on anim/hero.achj\n\nWalk/0 at 0,-2\nWalk/1 at 0,-1\nWalk/2 at 0,-2\n", File.ReadAllText(In(folder, "hat.frames")));
    }

    [Fact]
    public void AnotherDirectionIsNotPlaced()
    {
        var folder = Folder();
        var all = Follow(folder, In(folder, "anim/hero.achj#Walk"), In(folder, "anim/hero.achj#Side"));
        Assert.Contains("\nNOT PLACED, because less than 60% of the art around it is the same as in Walk/0:\nSide/0 at ", all);
        Assert.Contains("\nNOT GIVEN: SideFlipped (frames 0) shows some of the same boxes", all);

        // Its line is there once, and counts only without the "#".
        Follow(folder, In(folder, "anim/hero.achj#Side"), "--on", In(folder, "anim/hero.achj#Walk/0"));
        var text = File.ReadAllText(In(folder, "hat.frames"));
        Assert.Equal(2, text.Split("Side/0").Length);
        Assert.Contains("\n# Side/0 at ", text);
        Assert.DoesNotContain("Side", Cli.Run("draw", In(folder, "hat.frames"), NewPath(), "--cells"));
        // The line can be for several frames.
        File.WriteAllText(In(folder, "hat.frames"), text.Replace("Side/0", "Side/0-0"));
        Follow(folder, In(folder, "anim/hero.achj#Side"), "--on", In(folder, "anim/hero.achj#Walk/0"));
        Assert.DoesNotContain("Side/0 at", File.ReadAllText(In(folder, "hat.frames")));
        File.WriteAllText(In(folder, "hat.frames"), text.Replace("# ", ""));
        Assert.Contains("\nSide/0 ", Cli.Run("draw", In(folder, "hat.frames"), NewPath(), "--cells"));
    }

    [Fact]
    public void AFrameThatIsAlmostTheSameHasToBeChecked()
    {
        var folder = Folder();
        // Walk/2 loses its eyes, as a head from behind would.
        var sheet = In(folder, "sheet.png");
        File.Move(sheet, In(folder, "old.png"));
        Cli.Run("place", In(folder, "old.png"), WritePng(4, W, W, W, W), sheet, "--at", "18,4");
        Assert.Contains("Walk/2 at 0,-2 - NOT SURE, 9", Follow(folder, In(folder, "anim/hero.achj#Walk")));
    }

    [Fact]
    public void ADifferenceFurtherFromTheDrawingCountsToo()
    {
        // Two heads that differ only in the row of the eyes, 4 below the drawing.
        uint[] Row(uint left, uint right) => [.. Enumerable.Repeat(left, 8), .. Enumerable.Repeat(right, 8)];
        var sheet = WritePng(16, [.. Row(K, K), .. Row(R, R), .. Row(W, W), .. Row(B, B), .. Row(K, W), .. Row(R, R)]);
        Assert.Contains("\n8,0,8,6 at 0,0 - NOT SURE, 80%", Cli.Run("follow", NewPath(".frames"), WritePng(8, [.. Enumerable.Repeat(Red, 8)]), $"{sheet}:0,0,8,6", $"{sheet}:8,0,8,6", "--at", "0,0"));
    }

    [Fact]
    public void ASmallPartAwayFromTheArtFollowsIt()
    {
        // A dot 5 above two marks, the second a pixel lower.
        var pixels = new uint[16 * 10];
        foreach (var (x, y) in new[] { (3, 6), (4, 6), (3, 7), (11, 7), (12, 7), (11, 8) }) pixels[y * 16 + x] = K;
        var sheet = WritePng(16, pixels);
        Assert.Contains("\n8,0,8,10 at 3,2 - sure, 100%", Cli.Run("follow", NewPath(".frames"), WritePng(1, Red), $"{sheet}:0,0,8,10", $"{sheet}:8,0,8,10", "--at", "3,1"));
    }

    [Fact]
    public void MoreFramesAreAddedAndNothingElseChanges()
    {
        var folder = Folder();
        var file = In(folder, "hat.frames");
        Follow(folder, In(folder, "anim/hero.achj#Walk/0"), In(folder, "anim/hero.achj#Walk/1"));
        var edited = File.ReadAllText(file).Replace("Walk/1 at 0,-1", "Walk/1   at 1,-1");
        File.WriteAllText(file, edited);
        Assert.Equal("Walk/1 already is on line 4, and stays as it is\nWalk/2 at 0,-2 - sure, 100% of the art around it is the same; the same picture as Walk/0", Follow(folder, In(folder, "anim/hero.achj#Walk")));
        // The other direction gets a drawing of its own, here a box of a PNG.
        Cli.Run("follow", file, WritePng(8, [.. Enumerable.Repeat(Red, 8)]), In(folder, "anim/hero.achj#Side"), "--at", "0,1");
        Assert.StartsWith(edited + "Walk/2 at 0,-2\n\ndrawing ", File.ReadAllText(file));
        Assert.EndsWith(" on anim/hero.achj\n\nSide/0 at 0,1\n", File.ReadAllText(file));
    }

    [Fact]
    public void BoxesOfAPictureAreFramesToo()
    {
        var folder = Folder();
        Follow(folder, In(folder, "sheet.png:0,0,8,8"), In(folder, "sheet.png:8,0,8,8"));
        Assert.Equal("drawing head.sprite#hat on sheet.png\n\n0,0,8,8 at 0,-2\n8,0,8,8 at 0,-1\n", File.ReadAllText(In(folder, "hat.frames")));
        Assert.EndsWith("\n0,0,8,8 0,0,8,8\n8,0,8,8 0,8,8,8", Cli.Run("draw", In(folder, "hat.frames"), NewPath(), "--cells"));
    }

    [Fact]
    public void WithoutAtThePlaceHasToBeKnown()
    {
        var folder = Folder();
        Refusal.Contains("give --at x,y", "follow", In(folder, "hat.frames"), WritePng(1, Red), In(folder, "anim/hero.achj#Walk"));
    }

    // .frames files

    static string Frames(string folder, string text)
    {
        File.WriteAllText(In(folder, "hat.frames"), text);
        return In(folder, "hat.frames");
    }

    [Theory]
    [InlineData("Walk/0 at 0,0", "line 1: expected \"drawing <image> on <animation or picture>\"")]
    [InlineData("drawing head.sprite#hat", "line 1: expected \"drawing <image> on <animation or picture>\"")]
    [InlineData("drawing head.sprite#cap on anim/hero.achj", "line 1: there is no layer \"cap\"")]
    [InlineData("drawing head.sprite#hat on anim/hero.achj\nWalk/0 0,0", "line 2: expected \"<frame> at x,y\"")]
    [InlineData("drawing head.sprite#hat on anim/hero.achj\nWalk/9 at 0,0", "so there is no Walk/9")]
    [InlineData("drawing head.sprite#hat on anim/hero.achj\nWalk/0 at 0,0\nWalk/0 at 1,0", "line 3: Walk/0 already is on line 2")]
    [InlineData("drawing head.sprite#hat on anim/hero.achj", "has no frames")]
    public void ABadFileIsRefused(string text, string message) => Refusal.Contains(message, "draw", Frames(Folder(), text), NewPath(), "--cells");

    [Fact]
    public void DrawingAddsItToTheFramesOnTheSheet()
    {
        var folder = Folder();
        var output = NewPath();
        Cli.Run("draw", Frames(folder, "drawing head.sprite#hat on anim/hero.achj\n\nWalk/1 at 0,-1\nWalk/2 at 1,0\n"), output);
        var (before, after) = (PixelsOf(In(folder, "sheet.png")), PixelsOf(output));
        int[] hat = [32 + 11, 32 + 12, 64 + 9, 64 + 10, 64 + 11, 64 + 12, 64 + 13, 64 + 14];
        int[] moved = [64 + 20, 64 + 21, 96 + 18, 96 + 19, 96 + 20, 96 + 21, 96 + 22, 96 + 23];
        Assert.Equal(before.Select((p, i) => hat.Contains(i) || moved.Contains(i) ? Red : p), after);
        Assert.Equal("{\"different\":0,\"bounds\":null,\"ignored\":16}", Cli.Run("diff", In(folder, "sheet.png"), output, "--ignore", In(folder, "hat.frames")));
    }

    [Theory]
    [InlineData("Walk/0 at 0,-3", "line 2: the drawing sticks out of Walk/0 (1 top)")]
    [InlineData("Walk/0 at 2,0", "(1 right)")]
    [InlineData("Side/0 at 0,0\nSideFlipped/0 at 1,0", "line 3: SideFlipped/0 shares pixels of the sheet with Side/0, on line 2")]
    public void ADrawingThatWouldSpoilOtherArtIsRefused(string lines, string message)
    {
        var output = NewPath();
        Refusal.Contains(message, "draw", Frames(Folder(), "drawing head.sprite#hat on anim/hero.achj\n" + lines), output);
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void CellsHaveRoomForTheWholeDrawing()
    {
        var folder = Folder();
        var output = NewPath();
        Assert.Equal("frame corner at 0,1 of each box\nWalk/0 0,0,9,9\nSide/0 0,9,9,9",
            Cli.Run("draw", Frames(folder, "drawing head.sprite#hat on anim/hero.achj\nWalk/0 at 0,-3\nSide/0 at 2,0"), output, "--cells"));
        Assert.Equal("{\"different\":0,\"bounds\":null}", Cli.Run("diff", $"{output}:0,3,9,6", $"{Padded(Head(0), 2)}"));
        var pixels = PixelsOf(output);
        Assert.Equal([Clear, Clear, Clear, Red, Red, Clear, Clear, Clear, Clear], pixels[..9]);
        Assert.Equal([Clear, Red, Red, Red, Red, Red, Red, Clear, Clear], pixels[9..18]);

        // The rows of a head from one on, with an empty column at the right.
        static string Padded(uint[] head, int from) => WritePng(9, [.. head.Chunk(8).Skip(from).Append(new uint[8]).Take(6).SelectMany(r => r.Append(Clear))]);
    }

    [Fact]
    public void CellsOfImagesStandInTheMiddleAtTheBottom()
    {
        var (wide, small) = (WritePng(3, [.. Enumerable.Repeat(Red, 9)]), WritePng(1, K, K));
        var output = NewPath();
        Assert.Equal($"{Path.GetFileNameWithoutExtension(wide)} 1,1,3,3, frame corner at 0,0\n{Path.GetFileNameWithoutExtension(small)} 5,1,3,3, frame corner at 1,1\n{Path.GetFileNameWithoutExtension(wide)} 1,5,3,3, frame corner at 0,0",
            Cli.Run("draw", wide, small, wide, output, "--cells", "--columns", "2", "--gap", "1"));
        var pixels = PixelsOf(output);
        Assert.Equal(9 * 9, pixels.Length);
        Assert.Equal([Clear, Red, Red, Red, Clear, Clear, Clear, Clear, Clear], pixels[9..18]);
        Assert.Equal([Clear, Red, Red, Red, Clear, Clear, K, Clear, Clear], pixels[27..36]);
        Refusal.Contains("only for --cells", "draw", wide, output, "--gap", "1");
    }

    // Into the sheet, with operations for the animation file

    const string OnHero = "drawing head.sprite#hat on anim/hero.achj\n";

    /// <summary>Draws hat.frames with --ops.</summary>
    static (string Report, string[] Ops, string Sheet) IntoSheet(string folder, string text, params string[] options)
    {
        var (sheet, ops) = (In(folder, "new.png"), In(folder, "ops.json"));
        var report = Cli.Run(["draw", Frames(folder, text), sheet, "--ops", ops, .. options]);
        var written = File.ReadAllText(ops);
        using var json = System.Text.Json.JsonDocument.Parse(written);
        Assert.Equal(written.Count(c => c == '\n') - 2, Math.Max(1, json.RootElement.GetProperty("ops").GetArrayLength()));
        return (report, [.. written.Split('\n')[1..^2].Select(l => l.TrimEnd(','))], sheet);
    }

    [Fact]
    public void AChainThatNeedsRoomMovesAndKeepsItsPlace()
    {
        var folder = Folder();
        var before = File.ReadAllText(In(folder, "anim/hero.achj"));
        // Rows 2 and 3 of the hat's canvas are the hat, so it is one row above Walk/0, and at the top of Walk/1.
        var (report, ops, sheet) = IntoSheet(folder, OnHero + "Walk/0 at 0,-3\nWalk/1 at 0,-2\n");
        // One row more is an odd number, so the box gets two. The sheet is full, so it gets rows, from a multiple of 16.
        Assert.Equal([
            """{"op":"set-frame-texture","frame":"Walk/0","texture":"../new.png"}""",
            """{"op":"set-frame-region","frame":"Walk/0","region":"0,16,8,10"}""",
            """{"op":"set-frame-texture","frame":"Walk/1","texture":"../new.png"}""",
            """{"op":"set-frame-region","frame":"Walk/1","region":"16,16,8,10"}"""], ops);
        Assert.StartsWith("Walk/0 0,0,8,8 -> 0,16,8,10, offset 0,0\nWalk/1 8,0,8,8 -> 16,16,8,10, offset 0,0\nTWO TEXTURES: 3 other frame(s) of the animation still show sheet.png. new.png has their art too; add --one-texture to this command to make them show it\nNext, with ", report);
        Assert.Equal("{\"different\":0,\"bounds\":null}", Cli.Run("diff", In(folder, "sheet.png"), sheet + ":0,0,32,8"));
        Assert.Equal(before, File.ReadAllText(In(folder, "anim/hero.achj")));
    }

    /// <summary>A sheet with one 4x4 frame at 0,0 and free space, and an animation of it. Its hat is 2x3.</summary>
    static string Roomy(string frames, int width = 64, int height = 32)
    {
        var folder = Directory.CreateDirectory(NewPath("")).FullName;
        var pixels = new uint[width * height];
        for (var i = 0; i < 16; i++) pixels[i / 4 * width + i % 4] = i % 3 == 0 ? K : R;
        File.Copy(WritePng(width, pixels), In(folder, "sheet.png"));
        File.WriteAllText(In(folder, "a.achj"), $$"""{ "coordinateType": "Pixel", "animationChains": [{{frames}}] }""");
        File.WriteAllText(In(folder, "hat.sprite"), "size 2,3\ncolors:\nH 00FF00\nI 0000FF\nlayer hat at 0,0\nHH\nHI\nHI\nlayer other at 0,0 hidden\nII\nII\nII\n");
        return folder;
    }

    static string Chain(string name, string box = "0,0,4,4", string more = "")
    {
        var b = box.Split(',').Select(int.Parse).ToArray();
        return $$"""{ "name": "{{name}}", "frames": [{ "textureName": "sheet.png", "leftCoordinate": {{b[0]}}, "topCoordinate": {{b[1]}}, "rightCoordinate": {{b[0] + b[2]}}, "bottomCoordinate": {{b[1] + b[3]}}{{more}} }] }""";
    }

    // The hat reaches from 3,-2 to 5,1, so the box gets 2 more on the right and 2 more at the top: its middle moves by 1,-1.
    [Theory]
    [InlineData("", "\"x\":1,\"y\":1")]
    [InlineData(", \"relativeX\": 3.5, \"relativeY\": -2", "\"x\":4.5,\"y\":-1")]
    [InlineData(", \"flipHorizontal\": true", "\"x\":-1,\"y\":1")]
    [InlineData(", \"flipVertical\": true", "\"x\":1,\"y\":-1")]
    public void TheOffsetKeepsTheArtInPlace(string more, string offset)
    {
        var folder = Roomy(Chain("A", more: more));
        var (_, ops, sheet) = IntoSheet(folder, "drawing hat.sprite on a.achj\nA/0 at 3,-2\n");
        Assert.Equal("""{"op":"set-frame-region","frame":"A/0","region":"16,0,6,6"}""", ops[1]);
        Assert.Equal($$"""{"op":"set-frame-offset","frame":"A/0",{{offset}}}""", ops[2]);
        // The art is 0,2 in the new box, and the hat over it at 3,0.
        Assert.Equal("{\"different\":0,\"bounds\":null}", Cli.Run("diff", In(folder, "sheet.png:0,0,3,4"), sheet + ":16,2,3,4"));
        Assert.Equal("{\"different\":0,\"bounds\":null}", Cli.Run("diff", In(folder, "hat.sprite"), sheet + ":19,0,2,3"));
    }

    [Fact]
    public void ADiagonalFlipSwapsTheOffset()
    {
        var (_, ops, _) = IntoSheet(Roomy(Chain("A", more: ", \"flipDiagonal\": true")), "drawing hat.sprite on a.achj\nA/0 at 1,-2\n");
        Assert.Contains("\"x\":-1,\"y\":0", ops[2]);
    }

    [Fact]
    public void FreeSpotsAreNotInFramesThatAreBlank()
    {
        var folder = Roomy($"{Chain("A")}, {Chain("Blank", "16,0,32,8")}");
        const string text = "drawing hat.sprite on a.achj\nA/0 at 1,-2\n";
        Assert.Contains("\"region\":\"48,0,4,6\"", IntoSheet(folder, text, "--gap", "0").Ops[1]);
        // A new box keeps a pixel away from that one too.
        Assert.Contains("\"region\":\"0,16,4,6\"", IntoSheet(folder, text).Ops[1]);
    }

    [Theory]
    [InlineData("", 0, 16), InlineData("--gap 0", 16, 0), InlineData("--gap 1", 0, 16), InlineData("--gap 3", 0, 16), InlineData("--gap 12", 32, 16)]
    public void ANewBoxKeepsAGapToOtherArt(string options, int left, int top)
    {
        var folder = Roomy(Chain("A"));
        // 64x32 with the 4x4 frame, a pixel at 20,0 right of the 4x4 spot at 16,0, one at 31,0, one at 63,15, and one at 10,28.
        var pixels = PixelsOf(In(folder, "sheet.png"));
        foreach (var at in new[] { 20, 31, 48, 15 * 64 + 63, 28 * 64 + 10 }) pixels[at] = K;
        File.Copy(WritePng(64, pixels), In(folder, "sheet.png"), overwrite: true);
        var (_, ops, sheet) = IntoSheet(folder, "drawing hat.sprite on a.achj\nA/0 at 1,0\n", ["--new-boxes", .. options.Split(' ', StringSplitOptions.RemoveEmptyEntries)]);
        Assert.Contains($"\"region\":\"{left},{top},4,4\"", ops[1]);
        Assert.Equal(pixels.Length, PixelsOf(sheet).Length);
    }

    [Theory]
    [InlineData("0", 16), InlineData("1", 32)]
    public void ArtJustAboveASpotIsTooNear(string gap, int top)
    {
        var folder = Roomy(Chain("A"), 16);
        var pixels = PixelsOf(In(folder, "sheet.png"));
        pixels[15 * 16 + 2] = K;
        File.Copy(WritePng(16, pixels), In(folder, "sheet.png"), overwrite: true);
        Assert.Contains($"\"region\":\"0,{top},4,4\"", IntoSheet(folder, "drawing hat.sprite on a.achj\nA/0 at 1,0\n", "--new-boxes", "--gap", gap).Ops[1]);
    }

    [Fact]
    public void NewBoxesOfAChainKeepTheGapToEachOther()
    {
        // Two 16 wide frames in a row fill two steps, so with a gap they need more, also when the sheet has to get rows.
        var chain = $$"""{ "name": "A", "frames": [{{string.Join(", ", new[] { 0, 16 }.Select(x => $"{{ \"textureName\": \"sheet.png\", \"leftCoordinate\": {x}, \"topCoordinate\": 0, \"rightCoordinate\": {x + 16}, \"bottomCoordinate\": 32 }}"))}}] }""";
        var folder = Roomy(chain, 80);
        const string text = "drawing hat.sprite on a.achj\nA/* at 1,0\n";
        Assert.Equal(["32,0,16,32", "48,0,16,32"], Regions(IntoSheet(folder, text, "--new-boxes", "--gap", "0").Ops));
        Assert.Equal(["48,0,16,32", "0,33,16,32"], Regions(IntoSheet(folder, text, "--new-boxes").Ops));

        // With room for both, they are in one row.
        Assert.Equal(["48,0,16,32", "65,0,16,32"], Regions(IntoSheet(Roomy(chain, 96), text, "--new-boxes").Ops));

        static IEnumerable<string> Regions(string[] ops) => ops.Where(o => o.Contains("region")).Select(o => o.Split('"')[^2]);
    }

    [Theory]
    [InlineData(".achj"), InlineData(".achx")]
    public void TheWholeAnimationCanMoveToTheNewTexture(string type)
    {
        var folder = Folder();
        var text = OnHero.Replace(".achj", type) + "Walk/0 at 0,-3\n";
        var (told, two, _) = IntoSheet(folder, text);
        var (report, one, _) = IntoSheet(folder, text, "--one-texture");
        string[] others = type == ".achj" ? ["Walk/1", "Walk/2", "Side/0", "SideFlipped/0"] : ["Walk/1", "Walk/2", "Side/0"];
        Assert.Contains($"\nTWO TEXTURES: {others.Length} other frame(s) of the animation still show sheet.png. ", told);
        Assert.Contains("add --one-texture", told);
        Assert.Equal([.. two, .. others.Select(f => $$"""{"op":"set-frame-texture","frame":"{{f}}","texture":"../new.png"}""")], one);
        Assert.DoesNotContain("TWO TEXTURES", report);
        Assert.Contains($"The other {others.Length} frame(s) that were on sheet.png show new.png too", report);
        // Over the old PNG there is only one anyway.
        var (same, ops, _) = IntoSheet(folder, text, "--one-texture", "--texture", In(folder, "sheet.png"));
        Assert.DoesNotContain("texture", string.Join('\n', ops));
        Assert.DoesNotContain("other", same);
    }

    [Fact]
    public void ChainsThatShowTheSameBoxAreNamedUntilTheyAreAdded()
    {
        var folder = Roomy($"{Chain("A")}, {Chain("Mirrored", more: ", \"flipHorizontal\": true")}, {Chain("Else", "32,16,4,4")}");
        const string text = "drawing hat.sprite on a.achj\nA/0 at 3,-2\n";
        var (report, _, _) = IntoSheet(folder, text);
        var lines = report.Split('\n');
        Assert.Equal("WITHOUT THE DRAWING: Mirrored (frames 0) shows the same boxes as A did and stays as it was. To add it, run this, then draw again:", lines[1]);
        Assert.DoesNotContain("Else", report);
        Cli.Run([.. System.Text.RegularExpressions.Regex.Matches(lines[2], "\"[^\"]*\"|[^ ]+").Skip(1).Select(a => a.Value.Trim('"'))]);
        Assert.Equal(text + "Mirrored/0 at 3,-2\n", File.ReadAllText(In(folder, "hat.frames")));

        // Both show one new box.
        var (again, ops, _) = IntoSheet(folder, File.ReadAllText(In(folder, "hat.frames")));
        Assert.DoesNotContain("WITHOUT", again);
        Assert.Equal(["\"16,0,6,6\"}", "\"16,0,6,6\"}"], ops.Where(o => o.Contains("region")).Select(o => o[(o.LastIndexOf(':') + 1)..]));
        Assert.Contains("\"frame\":\"Mirrored/0\",\"x\":-1,\"y\":1", ops[5]);
    }

    [Fact]
    public void FramesWithRoomStayInTheirBox()
    {
        var folder = Roomy($"{Chain("A")}, {Chain("B")}");
        const string text = "drawing hat.sprite on a.achj\nA/0 at 1,0\n";
        var (report, ops, sheet) = IntoSheet(folder, text);
        Assert.Equal(["""{"op":"set-frame-texture","frame":"A/0","texture":"new.png"}"""], ops);
        Assert.StartsWith("A/0 0,0,4,4 -> in the same box\nALSO CHANGED: B (frames 0) shows boxes of A on the sheet, so it gets the drawing too\n", report);
        Assert.Equal("{\"different\":0,\"bounds\":null}", Cli.Run("diff", In(folder, "hat.sprite"), sheet + ":1,0,2,3"));
        // The animation keeps its texture when the PNG goes over the old one.
        Assert.Equal([""], IntoSheet(folder, text, "--texture", In(folder, "sheet.png")).Ops);
    }

    [Fact]
    public void TwoDrawingsOnOneBoxGetABoxEach()
    {
        var folder = Roomy($"{Chain("A")}, {Chain("B")}");
        var (_, ops, _) = IntoSheet(folder, "drawing hat.sprite on a.achj\nA/0 at 1,0\n\ndrawing hat.sprite#other on a.achj\nB/0 at 1,0\n");
        Assert.Contains("\"region\":\"16,0,4,4\"", ops[1]);
        Assert.Contains("\"region\":\"32,0,4,4\"", ops[3]);
    }

    [Fact]
    public void ABoxThatTwoChainsShowIsPaintedOnce()
    {
        var folder = Roomy($"{Chain("A")}, {Chain("B")}");
        File.WriteAllText(In(folder, "hat.sprite"), "size 2,3\ncolors:\nH 00FF0080\nlayer hat at 0,0\nHH\nHH\nHH\n");
        var once = PixelsOf(IntoSheet(folder, "drawing hat.sprite on a.achj\nA/0 at 1,0\n").Sheet);
        Assert.Equal(once, PixelsOf(IntoSheet(folder, "drawing hat.sprite on a.achj\nA/0 at 1,0\nB/0 at 1,0\n").Sheet));
    }

    [Theory]
    [InlineData("drawing hat.sprite on a.achj\nA/0 at 0,0\n\ndrawing hat.sprite on b.achj\nA/0 at 0,0", "ops.json", "use a .frames file for each animation")]
    [InlineData("drawing hat.sprite on a.achj\nA/0 at 0,0\nB/0 at 0,0", "ops.json", "use a .frames file for the frames of each sheet")]
    [InlineData("drawing hat.sprite on sheet.png\n0,0,4,4 at 0,0", "ops.json", "is a box of a picture; leave out --ops")]
    [InlineData("drawing hat.sprite on a.achj\nA/0 at 0,0", "ops.txt", "--ops must be a .json file")]
    [InlineData("drawing hat.sprite on a.achj\nA/0 at 0,0", "no/ops.json", "folder not found")]
    public void OpsRefusals(string text, string ops, string message)
    {
        var folder = Roomy($"{Chain("A")}, {Chain("B").Replace("sheet.png", "other.png")}");
        File.Copy(In(folder, "sheet.png"), In(folder, "other.png"));
        File.Copy(In(folder, "a.achj"), In(folder, "b.achj"));
        Refusal.Contains(message, "draw", Frames(folder, text), In(folder, "new.png"), "--ops", In(folder, ops));
        Assert.False(File.Exists(In(folder, "new.png")));
    }

    [Fact]
    public void OpsOptionsThatDoNotFitAreRefused()
    {
        var folder = Roomy(Chain("A"));
        Refusal.Contains("--ops is for a .frames file", "draw", In(folder, "hat.sprite"), NewPath(), "--ops", NewPath(".json"));
        Refusal.Contains("not both", "draw", In(folder, "hat.frames"), NewPath(), "--cells", "--ops", NewPath(".json"));
        Refusal.Contains("--texture, --new-boxes and --one-texture are only for --ops", "draw", In(folder, "hat.sprite"), NewPath(), "--texture", "a.png");
        Refusal.Contains("--texture, --new-boxes and --one-texture are only for --ops", "draw", In(folder, "hat.sprite"), NewPath(), "--one-texture");
        Refusal.Contains("--gap is only for --cells and --ops", "draw", In(folder, "hat.sprite"), NewPath(), "--gap", "1");
        Refusal.Contains("--columns is only for --cells", "draw", In(folder, "hat.frames"), NewPath(), "--ops", NewPath(".json"), "--columns", "1");
    }

    // Behind the art

    /// <summary>A sprite with a pack behind the 4x4 frame, a strap in front of it, and the frame itself in between.</summary>
    static string Packed()
    {
        var folder = Roomy(Chain("A") + ", " + Chain("B", "0,0,4,4"));
        Cli.Run("sprite", In(folder, "a.achj#A/0"), In(folder, "pack.sprite"));
        Cli.Run("resize", In(folder, "pack.sprite"), "--left", "2");
        Cli.Run("layer", In(folder, "pack.sprite"), WritePng(4, [.. Enumerable.Repeat(B, 8)]), "pack", "--at", "0,1", "--behind", "base");
        Cli.Run("layer", In(folder, "pack.sprite"), WritePng(1, W, W), "strap", "--at", "4,1");
        return folder;
    }

    [Theory]
    [InlineData("--cells")]
    [InlineData("--ops")]
    public void PartOfADrawingGoesBehindAndPartInFront(string how)
    {
        var folder = Packed();
        // The frame is 2 further right in the sprite, which is found from its layer.
        Assert.StartsWith("A/0 at -2,0 - the frame it was drawn on\n", Cli.Run("follow", In(folder, "p.frames"), In(folder, "pack.sprite"), In(folder, "a.achj#A"), "--around", "base"));
        Assert.Equal("drawing pack.sprite around base on a.achj\n\nA/0 at -2,0\n", File.ReadAllText(In(folder, "p.frames")));
        // Drawing it gives the sprite as it is.
        var output = In(folder, "new.png");
        var text = Cli.Run([.. (string[])["draw", In(folder, "p.frames"), output, how], .. how == "--ops" ? [In(folder, "o.json")] : Array.Empty<string>()]);
        Assert.Equal("{\"different\":0,\"bounds\":null}", Cli.Run("diff", In(folder, "pack.sprite"), output + (how == "--ops" ? ":16,0,6,4" : "")));
        if (how == "--ops") Assert.Contains("a.achj#B --on", text.Replace('\\', '/').Replace("\"", ""));
        if (how == "--ops") Assert.Contains("#A/0 --around base\n", text.Replace("\"", ""));
    }

    [Fact]
    public void TheCharacterInTheSpriteIsNotDrawn()
    {
        var (folder, output) = (Packed(), NewPath());
        // An empty part of the sheet, so only the pack and the strap can show.
        Cli.Run("draw", Frames(folder, "drawing pack.sprite around base on sheet.png\n16,0,4,4 at -2,0"), output, "--cells", "--columns", "5");
        Assert.Equal([B, B, B, B, W, W], PixelsOf(output).Where(p => p != Clear).GroupBy(p => p).OrderBy(g => g.Key).SelectMany(g => g.Take(g.Key == B ? 4 : 2)));
        Assert.Equal(6 * 4, PixelsOf(output).Length);
    }

    [Fact]
    public void AllOfADrawingGoesBehind()
    {
        var folder = Packed();
        var (cape, output) = (WritePng(5, [.. Enumerable.Repeat(B, 10)]), NewPath());
        Cli.Run("follow", In(folder, "c.frames"), cape, In(folder, "a.achj#A"), "--behind", "--at", "0,0");
        Assert.Contains(" behind on a.achj\n", File.ReadAllText(In(folder, "c.frames")));
        Cli.Run("draw", In(folder, "c.frames"), output, "--cells");
        // Only the column next to the frame shows.
        Assert.Equal("{\"different\":0,\"bounds\":null}", Cli.Run("diff", In(folder, "sheet.png:0,0,4,4"), output + ":0,0,4,4"));
        Assert.Equal([B, B, Clear, Clear], Enumerable.Range(0, 4).Select(y => PixelsOf(output)[y * 5 + 4]));
        // The preview is the same picture, enlarged.
        var (frames, byHand) = (NewPath(), NewPath());
        Cli.Run("preview", frames, "--frames", In(folder, "c.frames"), "--zoom", "2");
        Cli.Run("preview", byHand, "--view", $"A/0 before={In(folder, "sheet.png:0,0,4,4")}", "--view", $"after, at 0,0={output}", "--zoom", "2", "--columns", "2");
        Assert.Equal("{\"different\":0,\"bounds\":null}", Cli.Run("diff", frames, byHand));
    }

    [Fact]
    public void AroundNeedsTheCharacterAsALayer()
    {
        var folder = Packed();
        Refusal.Contains("there is no layer \"body\"", "follow", In(folder, "p.frames"), In(folder, "pack.sprite"), In(folder, "a.achj#A"), "--around", "body");
        Refusal.Contains("needs a .sprite", "follow", In(folder, "p.frames"), WritePng(1, B), In(folder, "a.achj#A"), "--around", "base");
        Refusal.Contains("not both", "follow", In(folder, "p.frames"), In(folder, "pack.sprite"), In(folder, "a.achj#A"), "--around", "base", "--behind");
    }

    // Tracking

    /// <summary>Two 8x8 frames next to each other: a hat that goes 1 down, and an arm, next to where the drawing is, that swings 2 to the right.</summary>
    static string Swinging() => WritePng(16, [.. new[] {
        "..RRRR..........", "..RBBR....RRRR..", "..........RBBR..", ".KW.............", ".KW........KW...", ".KW........KW...", "...........KW...", "................",
    }.SelectMany(r => r).Select(c => c switch { 'K' => K, 'R' => R, 'B' => B, 'W' => W, _ => Clear })]);

    [Fact]
    public void ATrackedPartDecidesWhereTheDrawingGoes()
    {
        var sheet = Swinging();
        string[] frames = [$"{sheet}:0,0,8,8", $"{sheet}:8,0,8,8"];
        string Run(params string[] options) => Cli.Run(["follow", NewPath(".frames"), WritePng(1, Red, Red), .. frames, "--at", "0,3", .. options]).Split('\n')[1];
        Assert.DoesNotContain("at 0,4", Run());
        Assert.Equal("8,0,8,8 at 0,4 - sure, 100% of the tracked art is the same", Run("--track", "2,0,4,2"));
        // Half of what is in the box went with the arm, and half with the hat.
        Assert.Matches("NOT PLACED|NOT SURE, [0-9]+% of the tracked art is the same, and [0-9]+% at -?[0-9]+,-?[0-9]+", string.Join('\n', Run("--track", "1,0,5,6")));
    }

    [Theory]
    [InlineData("8,0,8,8", "10,1,4,2", "makes that place on the sheet 2,1,4,2")]
    [InlineData("0,0,8,8", "6,4,4,2", "is outside the 8x8 frame")]
    [InlineData("0,0,8,8", "5,4,2,2", "nothing is visible in --track 5,4,2,2")]
    public void TrackRefusals(string on, string track, string message) =>
        Refusal.Contains(message, "follow", NewPath(".frames"), WritePng(1, Red), $"{Swinging()}:{on}", "--at", "0,3", "--track", track);

    [Fact]
    public void NewBoxesLeaveTheOldFramesAlone()
    {
        var folder = Roomy(Chain("A"));
        var (report, ops, sheet) = IntoSheet(folder, "drawing hat.sprite on a.achj\nA/0 at 1,0\n", "--new-boxes");
        Assert.StartsWith("A/0 0,0,4,4 -> 16,0,4,4, offset 0,0\n", report);
        Assert.Equal(2, ops.Length);
        Assert.Equal("{\"different\":0,\"bounds\":null}", Cli.Run("diff", In(folder, "sheet.png:0,0,16,32"), sheet + ":0,0,16,32"));
    }

    [Fact]
    public void FollowNamesTheSameBox()
    {
        var folder = Roomy($"{Chain("A")}, {Chain("B")}, {Chain("C")}");
        var all = Cli.Run("follow", In(folder, "hat.frames"), In(folder, "hat.sprite"), In(folder, "a.achj#A"), In(folder, "a.achj#B"), "--at", "0,0");
        Assert.EndsWith("B/0 at 0,0 - sure, 100% of the art around it is the same; the same box as A/0\nNOT GIVEN: C (frames 0) shows some of the same boxes; add --mirrored to include it", all);
    }

    // A drawing for each pose

    /// <summary>Two 4x4 frames next to each other, chains that show them to the right and to the left, and a cape with a layer for each.</summary>
    static string Poses()
    {
        var folder = Roomy("");
        static string Json(string name, string more, params int[] left) => $"{{ \"name\": \"{name}\", \"frames\": [{string.Join(", ", left.Select(l => $"{{ \"textureName\": \"sheet.png\", \"leftCoordinate\": {l}, \"rightCoordinate\": {l + 4}, \"bottomCoordinate\": 4{more} }}"))}] }}";
        File.WriteAllText(In(folder, "a.achj"), $"{{ \"coordinateType\": \"Pixel\", \"animationChains\": [{Json("WalkRight", "", 0, 4)}, {Json("Stand", "", 0)}, {Json("WalkLeft", ", \"flipHorizontal\": true", 0, 4)}] }}");
        File.WriteAllText(In(folder, "cape.sprite"), "size 4,4\ncolors:\nW E0E0E0\nB 4060C0\nR FF0000\n\nlayer zero at 0,0\nW\nW\n\nlayer one at 1,0\nBB\n\nlayer clasp at 1,0\nR\n");
        return folder;
    }

    [Fact]
    public void EachPoseHasALayerAndAFrameSeveralDrawings()
    {
        var folder = Poses();
        File.Copy(WritePng(12, [.. Enumerable.Range(0, 48).Select(i => i % 12 is 1 or 2 or 6 ? K : Clear)]), In(folder, "sheet.png"), overwrite: true);
        // Below each other in the file: one behind the art, then another behind it that covers the first, and two in front.
        var frames = Frames(folder, "drawing cape.sprite#one behind on a.achj\n\nWalk*/1 at 0,0\nWalkRight/0 at -1,0\n\ndrawing cape.sprite#zero behind on a.achj\n\nWalkRight/0 at 0,0\n\n"
            + "drawing cape.sprite#one on a.achj\nWalkRight/1 at 0,2\n\ndrawing cape.sprite#clasp on a.achj\n\nWalkRight/1 at 0,2\n");
        var output = NewPath();
        Assert.Equal("frame corner at 0,0 of each box\nWalkRight/1 0,0,4,4\nWalkLeft/1 4,0,4,4\nWalkRight/0 8,0,4,4", Cli.Run("draw", frames, output, "--cells", "--columns", "3"));
        var pixels = PixelsOf(output);
        Assert.Equal([Clear, B, K, Clear], pixels[..4]);
        Assert.Equal([Clear, Red, B, Clear], pixels[24..28]);
        Assert.Equal([Clear, B, K, Clear], pixels[4..8]);
        Assert.Equal([W, K, K, Clear], pixels[8..12]);
        // The preview shows the same, in one picture for a frame.
        var (shown, byHand) = (NewPath(), NewPath());
        Cli.Run("preview", shown, "--frames", frames, "--zoom", "4", "--columns", "2");
        Cli.Run("preview", byHand, "--view", $"WalkRight/1 before={In(folder, "a.achj")}#WalkRight/1", "--view", $"after, 3 drawings={output}:0,0,4,4",
            "--view", $"WalkLeft/1 before, mirrored={Mirrored(In(folder, "a.achj#WalkLeft/1"))}", "--view", $"after, at 0,0={Mirrored(output + ":4,0,4,4")}", "--view", $"WalkRight/0 before={In(folder, "a.achj")}#WalkRight/0", "--view", $"after, 2 drawings={output}:8,0,4,4", "--zoom", "4", "--columns", "2");
        Assert.Equal("{\"different\":0,\"bounds\":null}", Cli.Run("diff", shown, byHand));
        Refusal.Contains("line 4: WalkLeft/1 already is on line 3 with this drawing", "draw", Frames(folder, "drawing cape.sprite#one on a.achj\n\nWalk*/1 at 0,0\nWalkLeft/1 at 1,0"), output, "--cells");
    }

    [Fact]
    public void OnionShowsTheFrameBeforeOfTheSameChain()
    {
        var folder = Poses();
        // The first frame has a pixel that the second one doesn't.
        File.Copy(WritePng(12, [.. Enumerable.Range(0, 48).Select(i => i == 0 ? K : i == 6 ? Red : Clear)]), In(folder, "sheet.png"), overwrite: true);
        uint[] Show(params string[] options)
        {
            var output = NewPath();
            Cli.Run(["preview", output, "--zoom", "60", .. options]);
            return PixelsOf(output);
        }
        // The top-left pixel of each picture, 240 wide with 16 between them, below the gap and the title.
        uint[] Corners(uint[] pixels, int columns) => [.. Enumerable.Range(0, columns).Select(i => pixels[37 * (16 + columns * 256) + 17 + i * 256])];
        string[] frames = ["--frames", In(folder, "a.achj#WalkRight"), "--frames", In(folder, "a.achj#Stand"), "--columns", "3"];
        var (plain, onion) = (Corners(Show(frames), 3), Corners(Show([.. frames, "--onion"]), 3));
        Assert.Equal([K, plain[1], K], plain);
        Assert.NotEqual(plain[1], onion[1]);
        // Another chain starts without one: its picture is as before.
        var chains = new[] { "--frames", In(folder, "a.achj#WalkRight/1"), "--frames", In(folder, "a.achj#Stand/0"), "--columns", "2" };
        Refusal.Contains("needs two views or two frames of one animation chain", ["preview", NewPath(), .. chains, "--onion"]);

        // Before and after a drawing: only the pictures with the drawing get it.
        var list = Frames(folder, "drawing cape.sprite#clasp on a.achj\n\nWalkRight/0 at 0,3\nWalkRight/1 at 0,3\n");
        (plain, onion) = (Corners(Show("--frames", list, "--columns", "4"), 4), Corners(Show("--frames", list, "--columns", "4", "--onion"), 4));
        Assert.Equal(plain[..3], onion[..3]);
        Assert.NotEqual(plain[3], onion[3]);
    }

    [Fact]
    public void FramesWithTheSameBoxCanHaveDifferentDrawings()
    {
        var folder = Poses();
        var (report, _, sheet) = IntoSheet(folder, "drawing cape.sprite#zero on a.achj\nWalkRight/0 at 0,0\n\ndrawing cape.sprite#one on a.achj\nStand/0 at 0,0\n\ndrawing cape.sprite#clasp on a.achj\nStand/0 at 0,1\n");
        Assert.StartsWith("WalkRight/0 0,0,4,4 -> 16,0,4,4, offset 0,0\nStand/0 0,0,4,4 -> 32,0,4,4, offset 0,0\n", report);
        Assert.Equal([W, Red], [PixelsOf(sheet)[16], PixelsOf(sheet)[64 + 33]]);
        Assert.Contains("WalkLeft (frames 0) shows the same boxes as WalkRight", report);
    }

    [Fact]
    public void MirroredAddsTheChainsWithTheSameBoxesInTheSameOrder()
    {
        var folder = Poses();
        string Follow(string layer, params string[] options) => Cli.Run(["follow", In(folder, "c.frames"), In(folder, $"cape.sprite#{layer}"), In(folder, "a.achj#WalkRight/0"), .. options]);
        Assert.EndsWith("\nNOT GIVEN: Stand (frames 0) shows some of the same boxes\nNOT GIVEN: WalkLeft (frames 0) shows some of the same boxes; add --mirrored to include it", Follow("zero"));
        Assert.Equal("WalkLeft/0 at 0,0 - sure, 100% of the art around it is the same; the same box as WalkRight/0\nNOT GIVEN: Stand (frames 0) shows some of the same boxes",
            Follow("zero", "--mirrored"));
        // Another drawing on the same frame gets lines of its own.
        Assert.StartsWith("WalkRight/0 at 0,1 - the frame it was drawn on", Follow("clasp", "--at", "0,1"));
        Assert.Equal("drawing cape.sprite#zero on a.achj\n\nWalkRight/0 at 0,0\nWalkLeft/0 at 0,0\n\ndrawing cape.sprite#clasp on a.achj\n\nWalkRight/0 at 0,1\n", File.ReadAllText(In(folder, "c.frames")));
    }

    // Contact sheet

    [Fact]
    public void ALineCanCarryANameAndAFlippedFrameSaysSo()
    {
        var folder = Roomy($"{Chain("A")}, {Chain("M", more: ", \"flipHorizontal\": true")}");
        var frames = Frames(folder, "drawing hat.sprite on a.achj\nA/0 at 1,0  looking up\nM/0 at 1,0\n");
        Assert.Contains("\nlooking up 0,0,4,4\nM/0 4,0,4,4", Cli.Run("draw", frames, NewPath(), "--cells", "--columns", "2"));
        var (shown, byHand, cells) = (NewPath(), NewPath(), NewPath());
        Cli.Run("preview", shown, "--frames", frames);
        Cli.Run("draw", frames, cells, "--cells", "--columns", "2");
        var (frame, hat) = (In(folder, "a.achj#A/0"), In(folder, "hat.sprite") + "@1,0");
        Cli.Run("preview", byHand, "--view", $"looking up before={frame}", "--view", $"after, at 1,0={frame} + {hat}", "--view", $"M/0 before, mirrored={Mirrored(frame)}", "--view", $"after, at 1,0={Mirrored(cells + ":4,0,4,4")}", "--columns", "2");
        Assert.Equal("{\"different\":0,\"bounds\":null}", Cli.Run("diff", shown, byHand));
    }

    [Fact]
    public void WholeSpritesAreFramesWithTheirFileName()
    {
        var folder = Roomy(Chain("A"));
        foreach (var name in new[] { "walk0", "walk1" }) Cli.Run("sprite", In(folder, "sheet.png"), In(folder, name + ".sprite"), "--box", "0,0,4,4");
        Assert.Contains("walk0 at 1,-1 - the frame it was drawn on\nwalk1 at 1,-1 - sure", Cli.Run("follow", In(folder, "h.frames"), In(folder, "hat.sprite"), In(folder, "walk0.sprite"), In(folder, "walk1.sprite"), "--at", "1,-1"));
        Assert.Contains("\nwalk0 0,0,4,5\nwalk1 ", Cli.Run("draw", In(folder, "h.frames"), NewPath(), "--cells"));
    }

    [Fact]
    public void TheContactSheetHasEachFrameBeforeAndAfter()
    {
        var folder = Folder();
        var frames = Frames(folder, "drawing head.sprite#hat on anim/hero.achj\nWalk/0 at 0,-3\nWalk/1 at 0,-1");
        var output = NewPath();
        // The same as views written by hand, which PreviewTests checks.
        var byHand = NewPath();
        string[] views = [.. new[] { ("0", -3), ("1", -1) }.SelectMany(f => new[]
        {
            "--view", $"Walk/{f.Item1} before={In(folder, $"anim/hero.achj#Walk/{f.Item1}")}",
            "--view", $"after, at 0,{f.Item2}={In(folder, $"anim/hero.achj#Walk/{f.Item1}")} + {In(folder, "head.sprite#hat")}:1,2,6,2@1,{2 + f.Item2}",
        })];
        Assert.Equal(Cli.Run(["preview", byHand, .. views, "--zoom", "25"]), Cli.Run("preview", output, "--frames", frames, "--zoom", "25"));
        Assert.Equal(PixelsOf(byHand), PixelsOf(output));
        // Small views with long titles would go below each other, but a frame and its after stay side by side.
        Assert.StartsWith("{\"width\":332,", Cli.Run("preview", output, "--frames", frames, "--zoom", "2"));
    }

    [Fact]
    public void AFrameAndItsAfterStayInOneRow()
    {
        Assert.Equal(3, Sheet.Arrange(6, 10, 12, 0).Columns);
        Assert.Equal(2, Sheet.Arrange(6, 10, 12, 0, group: 2).Columns);
    }

    [Fact]
    public void PlainFramesAreShownWithTheirNumbers()
    {
        var folder = Folder();
        var (output, byHand) = (NewPath(), NewPath());
        Cli.Run("preview", output, "--frames", In(folder, "anim/hero.achj#Walk"));
        Cli.Run(["preview", byHand, .. Enumerable.Range(0, 3).SelectMany(i => new[] { "--view", $"Walk/{i}={In(folder, $"sheet.png:{i * 8},0,8,8")}" })]);
        Assert.Equal(PixelsOf(byHand), PixelsOf(output));
    }

    [Fact]
    public void ViewsAndFramesTogetherAreRefused() => Refusal.Contains("give --view or --frames, not both", "preview", NewPath(), "--view", $"A={WritePng(1, Red)}", "--frames", In(Folder(), "anim/hero.achj"));

    // place and diff

    [Fact]
    public void SeveralImagesArePlacedInOneCall()
    {
        var (output, folder) = (NewPath(), Folder());
        Assert.Equal("{\"rect\":\"0,0,2,1\",\"covered\":1}\n{\"rect\":\"3,1,1,1\",\"covered\":0}",
            Cli.Run("place", WritePng(4, B, Clear, Clear, Clear, Clear, Clear, Clear, Clear), WritePng(2, Red, Red), $"{In(folder, "head.sprite#hat")}:3,2,1,1", output, "--at", "0,0", "--at", "3,1"));
        Assert.Equal([Red, Red, Clear, Clear, Clear, Clear, Clear, Red], PixelsOf(output));
    }

    [Fact]
    public void EachImageGetsAFreeSpotOfItsOwn()
    {
        // The first one is empty, and its spot is still taken.
        var output = NewPath();
        Assert.Equal("{\"rect\":\"0,0,1,1\",\"covered\":0}\n{\"rect\":\"16,0,1,1\",\"covered\":0}",
            Cli.Run("place", WritePng(17, new uint[17]), WritePng(1, Clear), WritePng(1, Red), "--out", output));
        Assert.Equal(Red, PixelsOf(output)[16]);
    }

    [Theory]
    [InlineData("2 image(s) and 1 --at", "0,0")]
    [InlineData("image 2 at 0,0,1,1 would cover image 1 at 0,0,1,1", "0,0", "0,0")]
    public void PositionsThatDoNotFitTheImagesAreRefused(string message, params string[] positions)
    {
        var output = NewPath();
        Refusal.Contains(message, ["place", WritePng(2, Clear, Clear), WritePng(1, Red), WritePng(1, Red), output, .. positions.SelectMany(p => new[] { "--at", p })]);
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void IgnoredBoxesAreNotCounted()
    {
        var (a, b, output) = (WritePng(4, Red, Red, Red, Red), WritePng(4, B, B, Red, B), NewPath());
        Assert.Equal("{\"different\":1,\"bounds\":\"3,0,1,1\",\"ignored\":2}", Cli.Run("diff", a, b, "--ignore", "0,0,1,1", "--ignore", "1,0,2,1", "--out", output));
        Assert.Equal([0xFF00003F, 0xFF00003F, 0xFF00003F, 0xFF00FFFF], PixelsOf(output));
        // Positions are in the whole image, not in the compared box.
        Assert.Equal("{\"different\":1,\"bounds\":\"1,0,1,1\",\"ignored\":1}", Cli.Run("diff", $"{a}:1,0,3,1", $"{b}:1,0,3,1", "--ignore", "3,0,1,1"));
        Refusal.Contains("box 4,0,1,1 is outside the 4x1 image", "diff", a, b, "--ignore", "4,0,1,1");
    }

    [Fact]
    public void FramesOfAnAnimationCanBeIgnored()
    {
        var folder = Folder();
        var output = NewPath();
        Cli.Run("place", In(folder, "sheet.png"), WritePng(1, Red), WritePng(1, Red), output, "--at", "9,3", "--at", "25,3");
        Assert.Equal("{\"different\":1,\"bounds\":\"25,3,1,1\",\"ignored\":1}", Cli.Run("diff", In(folder, "sheet.png"), output, "--ignore", In(folder, "anim/hero.achj#Walk")));
    }
}
