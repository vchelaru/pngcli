using Xunit;
using static PngCli.Tests.TestFiles;

namespace PngCli.Tests;

/// <summary>Working on a frame the way the game shows it, and points that drawings go to.</summary>
public class GameViewTests
{
    const string Same = "{\"different\":0,\"bounds\":null}";
    const uint A = 0xFF0000FF, B = 0x00FF00FF, C = 0x0000FFFF, D = 0xFFFF00FF, Clear = 0;

    static string In(string folder, string name) => $"{folder}/{name}";

    static string Json(string flips, int left = 0) =>
        $"{{ \"textureName\": \"art.png\", \"leftCoordinate\": {left}, \"rightCoordinate\": {left + 3}, \"topCoordinate\": 0, \"bottomCoordinate\": 2{string.Concat(flips.Select(f => $", \"flip{Name(f)}\": true"))} }}";

    static string Xml(string flips) =>
        $"<Frame><TextureName>art.png</TextureName><LeftCoordinate>0</LeftCoordinate><RightCoordinate>3</RightCoordinate><TopCoordinate>0</TopCoordinate><BottomCoordinate>2</BottomCoordinate>{string.Concat(flips.Select(f => $"<Flip{Name(f)}>true</Flip{Name(f)}>"))}</Frame>";

    static string Name(char flip) => flip switch { 'H' => "Horizontal", 'V' => "Vertical", _ => "Diagonal" };

    /// <summary>A new folder with a sheet that has a 3x2 frame with six different pixels, and an animation with one frame on it that has the flips.</summary>
    static string Folder(string flips, string type = ".achj")
    {
        var folder = Directory.CreateDirectory(NewPath("")).FullName;
        File.Copy(WritePng(16, [.. new[] { A, B, C }, .. new uint[13], .. new[] { D, Clear, A }, .. new uint[13], .. new uint[14 * 16]]), In(folder, "art.png"));
        File.WriteAllText(In(folder, "a" + type), type == ".achj" ? $"{{ \"coordinateType\": \"Pixel\", \"animationChains\": [{{ \"name\": \"F\", \"frames\": [{Json(flips)}] }}] }}"
            : $"<AnimationChainArraySave><CoordinateType>Pixel</CoordinateType><AnimationChain><Name>F</Name>{Xml(flips)}</AnimationChain></AnimationChainArraySave>");
        // An arrow that isn't the same any way it is turned.
        File.WriteAllText(In(folder, "arrow.sprite"), "size 2,1\ncolors:\nX 101010\nY F0F0F0\nlayer arrow at 0,0\nXY\n");
        return folder;
    }

    static string[] Rows(string grid) => [.. grid.Split('\n').TakeWhile(l => l != "colors:").Select(l => l.Trim().Split(' ')).Where(w => w.Length == 2 && int.TryParse(w[0], out _)).Select(w => w[1])];

    /// <summary>The colors of a grid row by row, with a dash for nothing.</summary>
    static string Colors(string grid)
    {
        var lines = grid.Split('\n');
        var colors = lines.SkipWhile(l => l != "colors:").Skip(1).TakeWhile(l => !l.StartsWith("note")).ToDictionary(l => l[0], l => l.Split(' ').First(w => w.Length == 6 && w != "under"));
        return string.Join('/', Rows(grid).Select(r => string.Concat(r.Select(c => c == '.' ? "-" : colors[c] switch { "FF0000" => "a", "00FF00" => "b", "0000FF" => "c", "FFFF00" => "d", "101010" => "x", "F0F0F0" => "y", _ => "?" }))));
    }

    // What the game shows of "abc" over "d-a", with rows and columns swapped before the other flips.
    public static TheoryData<string, string, string> Flips() => new()
    {
        { "", "abc/d-a", "the same as on the sheet" }, { "H", "cba/a-d", "mirrored" }, { "V", "d-a/abc", "upside down" }, { "HV", "a-d/cba", "mirrored, upside down" },
        { "D", "ad/b-/ca", "turned" }, { "HD", "da/-b/ac", "turned" }, { "VD", "ca/b-/ad", "turned" }, { "HVD", "ac/-b/da", "turned" },
    };

    // Reading

    [Theory]
    [MemberData(nameof(Flips))]
    public void AFrameIsPrintedTheWayTheGameShowsIt(string flips, string shown, string says)
    {
        foreach (var type in new[] { ".achj", ".achx" })
        {
            var frame = In(Folder(flips, type), $"a{type}#F/0");
            var grid = Cli.Run("pixels", frame, "--in-game");
            Assert.Equal(shown, Colors(grid));
            Assert.Equal($"box 0,0,{(flips.Contains('D') ? "2,3" : "3,2")} in-game, {says}", grid.Split('\n')[0]);
            // Without the option it is as on the sheet, and says so when that is not the same.
            var sheet = Cli.Run("pixels", frame);
            Assert.Equal("abc/d-a", Colors(sheet));
            Assert.Equal("box 0,0,3,2" + (flips == "" ? "" : $" on the sheet; the game shows it {says}, as --in-game does"), sheet.Split('\n')[0]);
        }
    }

    [Theory]
    [MemberData(nameof(Flips))]
    public void ALayerIsPrintedAndDrawnOverWhatTheGameShows(string flips, string shown, string says)
    {
        var folder = Folder(flips);
        var (frame, sprite, output) = (In(folder, "a.achj#F/0"), In(folder, "arrow.sprite"), In(folder, "new.png"));
        // The arrow points right, on the second row.
        var rows = shown.Split('/');
        rows[1] = "xy" + rows[1][2..];
        // The canvas is as big as the frame, and starts at its second row.
        File.WriteAllText(sprite, File.ReadAllText(sprite).Replace("size 2,1", $"size {rows[0].Length},{rows.Length}"));
        var over = Cli.Run("pixels", sprite + "#arrow", "--over", frame, "--at", "0,1", "--in-game");
        Assert.Equal($"box 0,0,{rows[0].Length},{rows.Length} in-game, {says}", over.Split('\n')[0]);
        Assert.Equal(string.Join('/', [.. rows[1..], new string('-', rows[0].Length)]), Colors(over));
        Assert.Contains("drawing " + sprite + "#arrow in-game on " + In(folder, "a.achj"), over);

        // What the .frames file does is the same, in the sheet and in the preview.
        File.WriteAllText(In(folder, "a.frames"), "drawing arrow.sprite#arrow in-game on a.achj\nF/0 at 0,1\n");
        Cli.Run("draw", In(folder, "a.frames"), output);
        File.Move(output, In(folder, "art.png"), overwrite: true);
        Assert.Equal(string.Join('/', rows), Colors(Cli.Run("pixels", frame, "--in-game")));
    }

    [Fact]
    public void WithoutTheWordAFileKeepsItsMeaning()
    {
        var folder = Folder("H");
        File.WriteAllText(In(folder, "a.frames"), "drawing arrow.sprite on a.achj\nF/0 at 0,1\n");
        var sheet = In(folder, "new.png");
        Cli.Run("draw", In(folder, "a.frames"), sheet);
        // Counted on the sheet, and mirrored along with the frame.
        Assert.Equal("abc/xya", Colors(Cli.Run("pixels", sheet + ":0,0,3,2")));
    }

    [Fact]
    public void ThePartBehindTheArtTurnsToo()
    {
        var folder = Folder("H");
        File.WriteAllText(In(folder, "a.frames"), "drawing arrow.sprite behind in-game on a.achj\nF/0 at 1,1\n");
        Cli.Run("draw", In(folder, "a.frames"), In(folder, "new.png"));
        // The game shows "a-d", so only the x in the middle is seen.
        Assert.Equal("abc/dxa", Colors(Cli.Run("pixels", In(folder, "new.png:0,0,3,2"))));
        File.WriteAllText(In(folder, "around.sprite"), "size 2,1\ncolors:\nX 101010\nY F0F0F0\nlayer back at 0,0\nXX\nlayer base at 0,0\nYY\nlayer front at 1,0\nY\n");
        File.WriteAllText(In(folder, "a.frames"), "drawing around.sprite around base in-game on a.achj\nF/0 at 1,1\n");
        Cli.Run("draw", In(folder, "a.frames"), In(folder, "new.png"));
        Assert.Equal("abc/yxa", Colors(Cli.Run("pixels", In(folder, "new.png:0,0,3,2"))));
    }

    [Fact]
    public void ABoxThatTwoDirectionsShareIsNotSharedByADrawingInGame()
    {
        var folder = Folder("");
        File.WriteAllText(In(folder, "a.achj"), $"{{ \"coordinateType\": \"Pixel\", \"animationChains\": [{{ \"name\": \"F\", \"frames\": [{Json("")}, {Json("H")}] }}] }}");
        File.WriteAllText(In(folder, "a.frames"), "drawing arrow.sprite in-game on a.achj\nF/* at 0,1\n");
        Cli.Run("draw", In(folder, "a.frames"), In(folder, "new.png"), "--ops", In(folder, "ops.json"));
        var regions = System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(In(folder, "ops.json")), "\"region\":\"([^\"]*)\"").Select(m => m.Groups[1].Value).ToArray();
        Assert.Equal(2, regions.Distinct().Count());
        Assert.Equal(["abc/xya", "abc/dyx"], regions.Select(r => Colors(Cli.Run("pixels", In(folder, "new.png:" + r)))));
    }

    [Fact]
    public void TwoDirectionsWithTheDrawingAtOnePlaceStillDiffer()
    {
        var folder = Folder("");
        File.WriteAllText(In(folder, "a.achj"), $"{{ \"coordinateType\": \"Pixel\", \"animationChains\": [{{ \"name\": \"F\", \"frames\": [{Json("")}, {Json("H")}] }}] }}");
        // As wide as the frame, so it is at 0,1 on the sheet in both.
        File.WriteAllText(In(folder, "arrow.sprite"), "size 3,1\ncolors:\nX 101010\nY F0F0F0\nlayer arrow at 0,0\nXXY\n");
        File.WriteAllText(In(folder, "a.frames"), "drawing arrow.sprite in-game on a.achj\nF/* at 0,1\n");
        Cli.Run("draw", In(folder, "a.frames"), In(folder, "new.png"), "--ops", In(folder, "ops.json"));
        var regions = System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(In(folder, "ops.json")), "\"region\":\"([^\"]*)\"").Select(m => m.Groups[1].Value);
        Assert.Equal(["abc/xxy", "abc/yxx"], regions.Select(r => Colors(Cli.Run("pixels", In(folder, "new.png:" + r)))));
    }

    [Fact]
    public void InGameNeedsAFrameOfAnAnimation()
    {
        var folder = Folder("");
        Refusal.Contains("--in-game is for a frame of an animation", "pixels", In(folder, "art.png"), "--in-game");
        Refusal.Contains("--in-game is for a frame of an animation", "pixels", In(folder, "arrow.sprite#arrow"), "--over", In(folder, "art.png:0,0,3,2"), "--at", "0,0", "--in-game");
    }

    [Fact]
    public void AGridWithTheWordsCanBeDrawn()
    {
        var folder = Folder("H");
        var (grid, output) = (In(folder, "grid.txt"), NewPath());
        File.WriteAllText(grid, Cli.Run("pixels", In(folder, "a.achj#F/0"), "--in-game"));
        Cli.Run("draw", grid, output);
        Assert.Equal([C, B, A, A, Clear, D], PixelsOf(output));
    }

    // follow

    /// <summary>An 8x8 body with a mark on its right side, in frames where it goes down and up, and then the same mirrored by the game.</summary>
    static string Body()
    {
        var folder = Directory.CreateDirectory(NewPath("")).FullName;
        string[] rows = [".rrrr...", "rrggrr..", "rgbbgrd.", "rrggrrd.", ".rrrr..."];
        uint[] body(int down) => [.. Enumerable.Repeat("........", 1 + down).Concat(rows).Concat(Enumerable.Repeat("........", 3)).Take(8).SelectMany(r => r).Select(c => c switch { 'r' => A, 'g' => B, 'b' => C, 'd' => D, _ => Clear })];
        uint[][] bodies = [body(0), body(1)];
        File.Copy(WritePng(16, [.. Enumerable.Range(0, 8).SelectMany(y => bodies.SelectMany(b => b.Skip(y * 8).Take(8)))]), In(folder, "body.png"));
        static string Frame(int left, string more) => $"{{ \"textureName\": \"body.png\", \"leftCoordinate\": {left}, \"rightCoordinate\": {left + 8}, \"topCoordinate\": 0, \"bottomCoordinate\": 8{more} }}";
        string Chain(string name, string more) => $"{{ \"name\": \"{name}\", \"frames\": [{Frame(0, more)}, {Frame(8, more)}] }}";
        File.WriteAllText(In(folder, "b.achj"), $"{{ \"coordinateType\": \"Pixel\", \"animationChains\": [{Chain("Right", "")}, {Chain("Left", ", \"flipHorizontal\": true")}] }}");
        File.WriteAllText(In(folder, "arrow.sprite"), "size 2,1\ncolors:\nX 101010\nY F0F0F0\nlayer arrow at 0,0\nXY\n");
        return folder;
    }

    [Fact]
    public void FollowCountsTheWayTheGameShowsIt()
    {
        var folder = Body();
        var (file, left) = (In(folder, "a.frames"), In(folder, "b.achj#Left"));
        // On the sheet the mark is at 6,3, so the game shows it at 1,3.
        Assert.StartsWith("Left/0 at 0,3 in-game - the frame it was drawn on\nLeft/1 at 0,4 in-game - ", Cli.Run("follow", file, In(folder, "arrow.sprite"), left, "--at", "0,3", "--in-game"));
        Assert.Equal("drawing arrow.sprite in-game on b.achj\n\nLeft/0 at 0,3\nLeft/1 at 0,4\n", File.ReadAllText(file));
        // The place it knows is the one in the file.
        Assert.StartsWith("Left/1 already is on line 4", Cli.Run("follow", file, In(folder, "arrow.sprite"), left, "--in-game"));
        Refusal.Contains("--mirrored is for a drawing that is mirrored along", "follow", file, In(folder, "arrow.sprite"), left, "--mirrored", "--in-game");
        Cli.Run("draw", file, In(folder, "new.png"));
        Assert.Equal([0xF0F0F0FF, 0x101010FF], PixelsOf(In(folder, "new.png"))[(3 * 16 + 6)..(3 * 16 + 8)]);
    }

    [Fact]
    public void ArtThatMovesRightOnTheSheetMovesLeftInAMirroredGameFrame()
    {
        var folder = Body();
        var pixels = PixelsOf(In(folder, "body.png"));
        for (var y = 0; y < 8; y++)
            for (var x = 0; x < 8; x++) pixels[y * 16 + 8 + x] = x == 0 ? Clear : PixelsOf(In(folder, "body.png"))[y * 16 + x - 1];
        File.Copy(WritePng(16, pixels), In(folder, "body.png"), overwrite: true);
        // The body reaches to 6, so nothing of it is lost.
        Assert.Contains("\nLeft/1 at 1,3 in-game - sure", Cli.Run("follow", In(folder, "a.frames"), In(folder, "arrow.sprite"), In(folder, "b.achj#Left"), "--at", "2,3", "--track", "0,0,8,8", "--in-game"));
        // The same from the place that a file has for the first one.
        File.WriteAllText(In(folder, "b.frames"), "drawing arrow.sprite in-game on b.achj\nLeft/0 at 2,3\n");
        Assert.StartsWith("Left/1 at 1,3 in-game - sure", Cli.Run("follow", In(folder, "b.frames"), In(folder, "arrow.sprite"), In(folder, "b.achj#Left"), "--track", "0,0,8,8", "--in-game"));
    }

    // Points

    const string Points = "point hand in-game on b.achj\n\nLeft/0 at 1,3\nLeft/1 at 1,4\nRight/0 at 6,3\nRight/1 at 6,4\n\n";

    static string Placed(string folder, string text)
    {
        File.WriteAllText(In(folder, "p.frames"), text);
        Cli.Run("draw", In(folder, "p.frames"), In(folder, "p.png"), "--ops", In(folder, "p.json"), "--new-boxes");
        return In(folder, "p.png");
    }

    [Theory]
    [InlineData("Left/* at hand", "Left/0 at 1,3\nLeft/1 at 1,4"), InlineData("Left/* at hand -1,-2", "Left/0 at 0,1\nLeft/1 at 0,2"), InlineData("Left/* at hand 1,0 a name", "Left/0 at 2,3\nLeft/1 at 2,4")]
    public void ADrawingGoesToAPoint(string line, string byHand)
    {
        var folder = Body();
        const string drawing = "drawing arrow.sprite in-game on b.achj\n\n";
        var expected = File.ReadAllBytes(Placed(folder, drawing + byHand + "\n"));
        Assert.Equal(expected, File.ReadAllBytes(Placed(folder, Points + drawing + line + "\n")));
        // A point can be further down, or in a file of its own.
        Assert.Equal(expected, File.ReadAllBytes(Placed(folder, drawing + line + "\n\n" + Points)));
        File.WriteAllText(In(folder, "points.frames"), Points);
        Assert.Equal(expected, File.ReadAllBytes(Placed(folder, "points from points.frames\n\n" + drawing + line + "\n")));
        // On the sheet the same pixels are 6,3 and 6,4 in every direction.
        var onSheet = "point hand on b.achj\nLeft/0 at 6,3\nLeft/1 at 6,4\n\n";
        Assert.Equal(expected, File.ReadAllBytes(Placed(folder, onSheet + drawing + line + "\n")));
    }

    [Fact]
    public void ADrawingAsOnTheSheetCanGoToAPointInGame()
    {
        var folder = Body();
        const string drawing = "drawing arrow.sprite on b.achj\n\n";
        Assert.Equal(File.ReadAllBytes(Placed(folder, drawing + "Left/0 at 5,3\n")), File.ReadAllBytes(Placed(folder, Points + drawing + "Left/0 at hand -1,0\n")));
    }

    [Fact]
    public void ASecondCharacterUsesThePointsOfTheFirst()
    {
        var folder = Body();
        // Its box has 2 more on the left and 1 more at the top, so the middle is at another place.
        File.WriteAllText(In(folder, "c.achj"), "{ \"coordinateType\": \"Pixel\", \"animationChains\": [{ \"name\": \"Right\", \"frames\": [{ \"textureName\": \"wide.png\", \"leftCoordinate\": 0, \"rightCoordinate\": 10, \"topCoordinate\": 0, \"bottomCoordinate\": 10, \"relativeX\": -1, \"relativeY\": 1 }] }] }");
        File.Copy(WritePng(10, new uint[100]), In(folder, "wide.png"));
        File.WriteAllText(In(folder, "points.frames"), Points);
        const string drawing = "drawing arrow.sprite in-game on c.achj\n\n";
        Assert.Equal(File.ReadAllBytes(Placed(folder, drawing + "Right/0 at 8,5\n")), File.ReadAllBytes(Placed(folder, "points from points.frames\n" + drawing + "Right/0 at hand\n")));
    }

    [Fact]
    public void FollowWritesPoints()
    {
        var folder = Body();
        var file = In(folder, "points.frames");
        Assert.StartsWith("Right/0 at 6,3 - the frame it was drawn on\nRight/1 at 6,4 - ", Cli.Run("follow", file, "point hand", In(folder, "b.achj#Right"), "--at", "6,3", "--track", "0,0,8,8"));
        Assert.Equal("point hand on b.achj\n\nRight/0 at 6,3\nRight/1 at 6,4\n", File.ReadAllText(file));
        // Later frames start from the place in the file.
        Cli.Run("follow", file, "point hand", In(folder, "b.achj#Left"), "--on", In(folder, "b.achj#Right/0"), "--track", "0,0,8,8");
        Assert.EndsWith("Left/0 at 6,3\nLeft/1 at 6,4\n", File.ReadAllText(file));
        Refusal.Contains("add --in-game", "follow", WriteText("point hand in-game on " + In(folder, "b.achj") + "\nRight/0 at 6,3\n", ".frames"), "point hand", In(folder, "b.achj#Right/1"), "--at", "6,3");
        Refusal.Contains("give --at x,y, where the point neck is", "follow", file, "point neck", In(folder, "b.achj#Right"));
        Refusal.Contains("a point is only a place", "follow", file, "point neck", In(folder, "b.achj#Right"), "--at", "1,1", "--behind");
        Refusal.Contains("the name of a point is one word", "follow", file, "point left hand", In(folder, "b.achj#Right"), "--at", "1,1");
    }

    [Fact]
    public void PointsAloneCanBeSeenButNotDrawn()
    {
        var folder = Body();
        var (file, shown) = (In(folder, "points.frames"), NewPath());
        File.WriteAllText(file, Points + "point neck on b.achj\nLeft/0 at 2,1\n");
        Assert.StartsWith("{\"width\":", Cli.Run("preview", shown, "--frames", file, "--zoom", "1"));
        // A dot for each of the five places, at zoom 1.
        Assert.Equal(5, PixelsOf(shown).Count(p => p == 0xFF00FFFF));
        Refusal.Contains("only points; add a line such as", "draw", file, NewPath());
        Refusal.Contains("only points; add a line such as", "draw", file, NewPath(), "--cells");
    }

    [Theory]
    [InlineData("drawing arrow.sprite on b.achj\nLeft/0 at hnad", "there is no point \"hnad\"; add \"point hnad on <animation>\"")]
    [InlineData("point hand on b.achj\nLeft/0 at 1,1\ndrawing arrow.sprite on b.achj\nLeft/* at hand", "point \"hand\" has no place in Left/1, only in Left/0")]
    [InlineData("point hand on b.achj\nLeft/0 at 1,1\npoint hand in-game on b.achj\nLeft/0 at 2,2", "Left/0 already is on line 2 with this point")]
    [InlineData("point hand on b.achj\nLeft/0 at neck", "a point has a place of its own")]
    [InlineData("point 5 on b.achj\nLeft/0 at 1,1", "the name of a point is one word")]
    [InlineData("points from p.frames\ndrawing arrow.sprite on b.achj\nLeft/0 at 1,1", "takes points from itself")]
    [InlineData("points from none.frames\ndrawing arrow.sprite on b.achj\nLeft/0 at 1,1", "file not found")]
    public void PointsThatAreWrongAreRefused(string text, string message)
    {
        var folder = Body();
        File.WriteAllText(In(folder, "p.frames"), text + "\n");
        Refusal.Contains(message, "draw", In(folder, "p.frames"), NewPath());
    }

    [Fact]
    public void APointThatIsNotFoundIsLeftOutOnce()
    {
        var folder = Body();
        var file = In(folder, "points.frames");
        File.Copy(WritePng(8, [.. Enumerable.Range(0, 64).Select(i => i % 3 == 0 ? 0x404040FF : 0x808080FFu)]), In(folder, "odd.png"));
        File.WriteAllText(In(folder, "o.achj"), "{ \"coordinateType\": \"Pixel\", \"animationChains\": [{ \"name\": \"Odd\", \"frames\": [{ \"textureName\": \"odd.png\", \"rightCoordinate\": 8, \"bottomCoordinate\": 8 }] }] }");
        string[] args = ["follow", file, "point hand", In(folder, "b.achj#Right"), In(folder, "o.achj"), "--track", "0,0,8,8"];
        Assert.Contains("NOT PLACED", Cli.Run([.. args, "--at", "6,3"]));
        var text = File.ReadAllText(file);
        Assert.Contains("point hand on o.achj\n\n# Odd/0 at ", text);
        // Its line is there once, and counts only without the "#".
        Cli.Run([.. args, "--on", In(folder, "b.achj#Right/0")]);
        Assert.Equal(text, File.ReadAllText(file));
    }
}
