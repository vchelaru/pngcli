using Xunit;
using static PngCli.Tests.TestFiles;

namespace PngCli.Tests;

/// <summary>A second character from the frames of an animation, and pictures that compare them.</summary>
public class VariantTests
{
    const uint Clear = 0, Red = 0xFF0000FF, Dark = 0x800000FF, Blue = 0x0000FFFF, Navy = 0x000080FF, Green = 0x00FF00FF;
    const string Same = "{\"different\":0,\"bounds\":null}";

    static string Json(int left, string image = "art.png", string more = "", int width = 2, int height = 2, int top = 0) =>
        $"{{ \"textureName\": \"{image}\", \"leftCoordinate\": {left}, \"rightCoordinate\": {left + width}, \"topCoordinate\": {top}, \"bottomCoordinate\": {top + height}{more} }}";

    static string Xml(int left, string image = "art.png") =>
        $"<Frame><TextureName>{image}</TextureName><LeftCoordinate>{left}</LeftCoordinate><RightCoordinate>{left + 2}</RightCoordinate><TopCoordinate>0</TopCoordinate><BottomCoordinate>2</BottomCoordinate></Frame>";

    static string Chains(params (string Name, string[] Frames)[] chains) =>
        $"{{ \"coordinateType\": \"Pixel\", \"animationChains\": [\n{string.Join(",\n", chains.Select(c => $"  {{ \"name\": \"{c.Name}\", \"frames\": [{string.Join(", ", c.Frames)}] }}"))}\n] }}\n";

    /// <summary>
    /// A new folder with a.achj and a.achx: Walk has the 2x2 boxes at 0 and 2 of an 8x2 sheet, Turn the first of them mirrored, and Stand the one at 4. Nothing shows the last.
    /// </summary>
    static string Folder()
    {
        var folder = Directory.CreateDirectory(NewPath("")).FullName;
        File.Copy(WritePng(8,
            Red, Dark, Red, Red, Red, Dark, Red, Red,
            Dark, Clear, Dark, Blue, Dark, Dark, Red, Red), In(folder, "art.png"));
        File.WriteAllText(In(folder, "a.achj"), Chains(("Walk", [Json(0), Json(2)]), ("Turn", [Json(0, more: ", \"flipHorizontal\": true")]), ("Stand", [Json(4)])));
        File.WriteAllText(In(folder, "a.achx"), $"<?xml version=\"1.0\"?>\r\n<!-- art.png -->\r\n<AnimationChainArraySave>\r\n  <CoordinateType>Pixel</CoordinateType>\r\n  <AnimationChain><Name>Walk</Name>{Xml(0)}{Xml(2)}</AnimationChain>\r\n"
            + $"  <AnimationChain><Name>Turn</Name>{Xml(0).Replace("</Frame>", "<FlipHorizontal>true</FlipHorizontal></Frame>")}</AnimationChain>\r\n  <AnimationChain><Name>Stand</Name>{Xml(4)}</AnimationChain>\r\n</AnimationChainArraySave>", new System.Text.UTF8Encoding(true));
        return folder;
    }

    static string In(string folder, string name) => $"{folder}/{name}";

    // recolor

    [Theory]
    [InlineData(".achj"), InlineData(".achx")]
    public void FramesGetOtherColorsOnANewSheetInANewAnimation(string type)
    {
        var folder = Folder();
        var (file, output) = (In(folder, "a" + type), In(folder, "b.png"));
        var (animation, sheet) = (File.ReadAllText(file), File.ReadAllBytes(In(folder, "art.png")));
        // Two colors are swapped, in a box that two frames share.
        Assert.Equal($"{output}: 2 box(es) of 3 frame(s) recolored\n{In(folder, "b" + type)}: these frames show it, and the rest is as in {file}\nNOT GIVEN, so these still have the old colors: Stand (1)\n"
            + "LIGHT TO DARK ORDER CHANGED in --map 1: with their brightness, FF0000 (30) became 800000 (15), 800000 (15) became FF0000 (30)",
            Cli.Run("recolor", file + "#Walk", file + "#T*", file + "#Walk/0", "--map", "FF0000=800000,800000=FF0000", "--out", output));
        Assert.Equal([
            Dark, Red, Dark, Dark, Red, Dark, Red, Red,
            Red, Clear, Red, Blue, Dark, Dark, Red, Red], PixelsOf(output));
        // The line of Stand and the comment still have the old sheet.
        var expected = string.Join('\n', animation.Split('\n').Select(l => l.Contains("Walk") || l.Contains("Turn") ? l.Replace("art.png", "b.png") : l));
        Assert.Equal(expected, File.ReadAllText(In(folder, "b" + type)));
        Assert.Equal(File.ReadAllBytes(file)[..3], File.ReadAllBytes(In(folder, "b" + type))[..3]);
        Assert.Equal(animation, File.ReadAllText(file));
        Assert.Equal(sheet, File.ReadAllBytes(In(folder, "art.png")));
    }

    [Theory]
    [InlineData(".achj"), InlineData(".achx")]
    public void InAnotherFolderTheOtherFramesStillFindTheirSheet(string type)
    {
        var folder = Folder();
        Directory.CreateDirectory(In(folder, "new"));
        var made = In(folder, "new/b" + type);
        Assert.Contains("light to dark order kept", Cli.Run("recolor", In(folder, $"a{type}#Walk"), "--map", "FF0000=00FF00", "--out", In(folder, "new/b.png")));
        Assert.Equal(Same, Cli.Run("diff", In(folder, $"a{type}#Stand/0"), made + "#Stand/0"));
        Assert.Contains("\"different\":2,", Cli.Run("diff", In(folder, $"a{type}#Walk/1"), made + "#Walk/1"));
    }

    [Fact]
    public void ANameWithEscapesAndOtherTextWithTheNameStay()
    {
        var folder = Folder();
        // The same texture in two spellings, and texts that look like it. A color hidden in an empty pixel stays too.
        File.Copy(WritePng(4, Red, Dark, Red, 0x12345600, Dark, Clear, Dark, Blue), In(folder, "art.png"), overwrite: true);
        var text = File.ReadAllText(In(folder, "a.achj")).Replace("\"name\": \"Turn\"", "\"note\": \"art.png\", \"old\": [{ \"textureName\": \"art.png\" }], \"name\": \"Turn\"")
            .Replace("\"name\": \"Walk\"", "\"old\": [{ \"textureName\": \"art.png\" }], \"name\": \"Walk\"").Replace("\"textureName\": \"art.png\", \"leftCoordinate\": 2", "\"textureName\": \"\\u0061rt.png\", \"leftCoordinate\": 2");
        File.WriteAllText(In(folder, "a.achj"), text);
        Cli.Run("recolor", In(folder, "a.achj#Walk/1"), "--map", "FF0000=00FF00", "--out", In(folder, "b.png"));
        Assert.Equal(text.Replace("\\u0061rt.png", "b.png"), File.ReadAllText(In(folder, "b.achj")));
        Assert.Equal(0x12345600u, PixelsOf(In(folder, "b.png"))[3]);
    }

    [Fact]
    public void ABoxBehindAMapIsCountedFromEachFrame()
    {
        var folder = Folder();
        var output = In(folder, "b.png");
        // The box is wider than the frame. The first map that has the color wins, and the second one gets the rest.
        Cli.Run("recolor", In(folder, "a.achj"), "--map", "800000=0000FF:0,1,9,1", "--map", "FF0000=00FF00,800000=000080", "--out", output);
        Assert.Equal([
            Green, Navy, Green, Green, Green, Navy, Red, Red,
            Blue, Clear, Blue, Blue, Blue, Blue, Red, Red], PixelsOf(output));
    }

    [Fact]
    public void FramesThatOverlapOnlyWithTheSameResult()
    {
        var folder = Folder();
        File.WriteAllText(In(folder, "o.achj"), Chains(("A", [Json(0), Json(1)])));
        string[] Args(string map) => ["recolor", In(folder, "o.achj"), "--map", map, "--out", In(folder, "b.png")];
        Refusal.Contains("A/0 and A/1 both show pixel 1,0 of the sheet, and the box in --map gives it 800000 in one and 00FF00 in the other", Args("800000=00FF00:0,0,1,1"));
        Assert.False(File.Exists(In(folder, "b.png")) || File.Exists(In(folder, "b.achj")));
        Assert.Contains("2 box(es)", Cli.Run(Args("800000=00FF00")));
        // What both show is swapped once.
        Cli.Run(Args("800000=FF0000,FF0000=800000"));
        Assert.Equal([Dark, Red, Dark, Red], PixelsOf(In(folder, "b.png"))[..4]);
    }

    [Theory]
    [InlineData("--out <new.png> is needed", "a.achj", "--map", "FF0000=00FF00")]
    [InlineData("are recolored with --map", "a.achj#Walk", "--from", "FF0000", "--to", "00FF00")]
    [InlineData("write the box in the --map it is for", "a.achj", "--map", "FF0000=00FF00", "--box", "0,0,1,1", "--out", "b.png")]
    [InlineData("ABCDEF of --map 2 is in none of the frames, or an earlier --map has it, so nothing was written", "a.achj", "--map", "FF0000=00FF00", "--map", "ABCDEF=00FF00", "--out", "b.png")]
    [InlineData("0000FF of --map 1 is in none of the frames in box 0,0,1,1", "a.achj", "--map", "0000FF=00FF00:0,0,1,1", "--out", "b.png")]
    [InlineData("the frames are of one animation file", "a.achj", "a.achx", "--map", "FF0000=00FF00", "--out", "b.png")]
    [InlineData("give frames of an animation or .sprite files, not both", "a.achj", "c.sprite", "--map", "FF0000=00FF00", "--out", "b.png")]
    [InlineData("Far/0 is on", "two.achj", "--map", "FF0000=00FF00", "--out", "b.png")]
    [InlineData("a.achj is the animation itself", "a.achj", "--map", "FF0000=00FF00", "--out", "a.png")]
    [InlineData("taken.achj already exists and has something else in it; add --replace", "a.achj", "--map", "FF0000=00FF00", "--out", "taken.png")]
    [InlineData("a box in --map is for frames of an animation", "c.sprite", "--map", "FF0000=00FF00:0,0,1,1")]
    [InlineData("--out and --replace are for frames of an animation", "c.sprite", "--map", "FF0000=00FF00", "--out", "b.png")]
    [InlineData("--out and --replace are for frames of an animation", "c.sprite#a", "--from", "FF0000", "--to", "00FF00", "--replace")]
    public void ARefusedRecolorWritesNothing(string message, params string[] args)
    {
        var folder = Folder();
        File.WriteAllText(In(folder, "c.sprite"), "size 1,1\ncolors:\nR FF0000\nlayer a at 0,0\nR\n");
        File.WriteAllText(In(folder, "taken.achj"), "mine");
        File.WriteAllText(In(folder, "two.achj"), Chains(("Near", [Json(0)]), ("Far", [Json(0, "art2.png")])));
        File.Copy(In(folder, "art.png"), In(folder, "art2.png"));
        var before = Contents(folder);
        Refusal.Contains(message, ["recolor", .. args.Select(a => a.Contains('.') ? In(folder, a) : a)]);
        Assert.Equal(before, Contents(folder));

        static string[] Contents(string folder) => [.. Directory.GetFiles(folder).Order().Select(f => f + Convert.ToBase64String(File.ReadAllBytes(f)))];
    }

    [Fact]
    public void RunningItAgainNeedsReplaceOnlyWhenTheAnimationChanged()
    {
        var folder = Folder();
        string[] args = ["recolor", In(folder, "a.achj"), "--map", "FF0000=00FF00", "--out", In(folder, "b.png")];
        Cli.Run(args);
        Cli.Run(args);
        var made = File.ReadAllText(In(folder, "b.achj"));
        File.AppendAllText(In(folder, "b.achj"), " ");
        Refusal.Contains("add --replace", args);
        Cli.Run([.. args, "--replace"]);
        Assert.Equal(made, File.ReadAllText(In(folder, "b.achj")));
    }

    // The light to dark warning

    [Fact]
    public void ShadesAreComparedWithinAMap()
    {
        // FF0000 and 800000 are one part, 0000FF and 000080 another. All four keep their order within their part, and not across.
        var path = WriteText("size 4,1\ncolors:\nA FF0000\nB 800000\nC 0000FF\nD 000080\n\nlayer a at 0,0\nABCD\n", ".sprite");
        var text = File.ReadAllText(path);
        const string first = "FF0000=404040,800000=202020", second = "0000FF=F0F0F0,000080=C0C0C0";
        Assert.EndsWith("\nlight to dark order kept", Cli.Run("recolor", path, "--map", first, "--map", second));
        File.WriteAllText(path, text);
        Assert.Contains("ORDER CHANGED", Cli.Run("recolor", path, "--map", first + "," + second));
        // A mistake in one part is found, and only its colors are named.
        File.WriteAllText(path, text);
        var printed = Cli.Run("recolor", path, "--map", first, "--map", "0000FF=C0C0C0,000080=F0F0F0");
        Assert.Contains($"ORDER CHANGED in {path}#a: with their brightness, 0000FF", printed);
        Assert.DoesNotContain("404040", printed.Split('\n')[^1]);
    }

    [Fact]
    public void ShadesAreComparedWithinALayer()
    {
        // The two colors are never together, so their order means nothing.
        var apart = WriteText("size 2,1\ncolors:\nA FF0000\nB 800000\n\nlayer a at 0,0\nA\n\nlayer b at 1,0\nB\n", ".sprite");
        Assert.EndsWith("\nlight to dark order kept", Cli.Run("recolor", apart, "--map", "FF0000=202020,800000=F0F0F0"));
        var together = WriteText("size 2,1\ncolors:\nA FF0000\nB 800000\n\nlayer a at 0,0\nA\n\nlayer b at 0,0\nAB\n\nlayer c at 0,0\nBA\n", ".sprite");
        Assert.Contains($"ORDER CHANGED in {together}#b and 1 more: ", Cli.Run("recolor", together, "--map", "FF0000=202020,800000=F0F0F0"));
    }

    // Frames as the game shows them

    /// <summary>A 3x2 picture that is different however it is turned, as rows of letters.</summary>
    static readonly string[] Art = ["RGB", "D.."];

    static uint[] Colors(params string[] rows) => [.. rows.SelectMany(r => r).Select(c => c switch { 'R' => Red, 'G' => Green, 'B' => Blue, 'D' => Dark, _ => Clear })];

    static string Turned(string more)
    {
        var folder = Directory.CreateDirectory(NewPath("")).FullName;
        File.Copy(WritePng(3, Colors(Art)), In(folder, "art.png"));
        File.WriteAllText(In(folder, "a.achj"), Chains(("A", [Json(0, more: more, width: 3)])));
        return folder;
    }

    [Theory]
    [InlineData("", "", "RGB", "D..")]
    [InlineData("H", ", mirrored", "BGR", "..D")]
    [InlineData("V", ", upside down", "D..", "RGB")]
    [InlineData("HV", ", mirrored, upside down", "..D", "BGR")]
    [InlineData("D", ", turned", "RD", "G.", "B.")]
    [InlineData("DH", ", turned", "DR", ".G", ".B")]
    [InlineData("DV", ", turned", "B.", "G.", "RD")]
    [InlineData("DHV", ", turned", ".B", ".G", "DR")]
    public void AFrameIsShownAsInTheGame(string flips, string title, params string[] rows)
    {
        var folder = Turned(string.Concat(flips.Select(f => $", \"flip{f switch { 'H' => "Horizontal", 'V' => "Vertical", _ => "Diagonal" }}\": true")));
        var (shown, byHand) = (NewPath(), NewPath());
        Cli.Run("preview", shown, "--frames", In(folder, "a.achj#A"));
        Cli.Run("preview", byHand, "--view", $"A/0{title}={WritePng(rows[0].Length, Colors(rows))}");
        Assert.Equal(Same, Cli.Run("diff", shown, byHand));
        // A drawing is turned along: over the D, and one pixel below it.
        File.WriteAllText(In(folder, "dot.sprite"), "size 1,2\ncolors:\nG 00FF00\nlayer a at 0,0\nG\nG\n");
        File.WriteAllText(In(folder, "a.frames"), "drawing dot.sprite on a.achj\nA/0 at 0,1\n");
        Cli.Run("preview", shown, "--frames", In(folder, "a.frames"), "--columns", "2");
        var drawn = Drawn(rows);
        // The frame is lined up at its own bottom, so it needs the row that the drawing adds below or above it.
        Cli.Run("preview", byHand, "--columns", "2", "--view", $"A/0 before{title}={WritePng(rows[0].Length, Colors(rows))}@{drawn.At}", "--view", $"after, at 0,1={WritePng(drawn.Rows[0].Length, Colors(drawn.Rows))}@0,0");
        Assert.Equal(Same, Cli.Run("diff", shown, byHand));

        (string At, string[] Rows) Drawn(string[] rows) => flips switch
        {
            "" => ("0,0", ["RGB", "G..", "G.."]),
            "H" => ("0,0", ["BGR", "..G", "..G"]),
            "V" => ("0,1", ["G..", "G..", "RGB"]),
            "HV" => ("0,1", ["..G", "..G", "BGR"]),
            "D" => ("0,0", ["RGG", "G..", "B.."]),
            "DH" => ("1,0", ["GGR", "..G", "..B"]),
            "DV" => ("0,0", ["B..", "G..", "RGG"]),
            _ => ("1,0", ["..B", "..G", "GGR"]),
        };
    }

    [Fact]
    public void AViewOfAFrameStaysAsOnTheSheet()
    {
        var folder = Turned(", \"flipHorizontal\": true");
        var (shown, byHand) = (NewPath(), NewPath());
        Cli.Run("preview", shown, "--view", $"A={In(folder, "a.achj#A/0")}");
        Cli.Run("preview", byHand, "--view", $"A={WritePng(3, Colors(Art))}");
        Assert.Equal(Same, Cli.Run("diff", shown, byHand));
    }

    [Fact]
    public void RoomThatIsEmptyInEveryFrameIsLeftOut()
    {
        var folder = Directory.CreateDirectory(NewPath("")).FullName;
        // Two 8x8 frames with a pixel at 3,4 and at 5,4: the crop is the same for both, so the pixel still moves.
        File.Copy(WritePng(16, [.. Enumerable.Range(0, 128).Select(i => i is 4 * 16 + 3 or 4 * 16 + 13 ? Red : Clear)]), In(folder, "art.png"));
        File.WriteAllText(In(folder, "a.achj"), Chains(("A", [Json(0, width: 8, height: 8), Json(8, width: 8, height: 8)])));
        Assert.EndsWith("\"area\":\"2,3,5,3\"}", Cli.Run("preview", NewPath(), "--frames", In(folder, "a.achj")));
        // Nothing to see at all is no reason to fail, and a --view is shown whole.
        File.Copy(WritePng(16, new uint[128]), In(folder, "art.png"), overwrite: true);
        Assert.EndsWith("\"area\":\"0,0,8,8\"}", Cli.Run("preview", NewPath(), "--frames", In(folder, "a.achj")));
        Assert.EndsWith("\"area\":\"0,0,8,8\"}", Cli.Run("preview", NewPath(), "--view", $"A={In(folder, "a.achj#A/0")}"));
    }

    // Several files as columns

    /// <summary>The 20x20 picture of a 2x2 view in a column and row of a table, as PNG.</summary>
    /// <param name="titles">The letters of the longest row title.</param>
    /// <param name="letters">The letters of the longest title of a column or cell.</param>
    static string Cell(string table, int column, int row, int titles, int letters) =>
        $"{table}:{16 + titles * 12 - 2 + 8 + column * (letters * 12 - 2 + 8)},{36 + row * 28},20,20";

    static void ShowsBox(string cell, string folder, int left)
    {
        var alone = NewPath();
        Cli.Run("preview", alone, "--view", $"A={In(folder, "art.png")}:{left},0,2,2");
        Assert.Equal(Same, Cli.Run("diff", cell, $"{alone}:16,36,20,20"));
    }

    [Fact]
    public void EachFileIsAColumnAndEachFrameARow()
    {
        var folder = Folder();
        File.WriteAllText(In(folder, "b.achj"), Chains(("Stand", [Json(6)]), ("Walk", [Json(4), Json(6)]), ("New", [Json(6)])));
        var shown = NewPath();
        // Titles are there once: 7 letters for "Stand/0" at the left, and 8 above a column for "no frame" in its cells.
        Assert.Contains("\"width\":318,\"height\":156,\"zoom\":10", Cli.Run("preview", shown, "--columns", "2", "--frames", In(folder, "a.achj#Walk"), "--frames", In(folder, "a.achj#Stand"), "--frames", In(folder, "b.achj#Walk/1"), "--frames", In(folder, "b.achj#New")));
        foreach (var (column, row, left) in new[] { (0, 0, 0), (0, 1, 2), (1, 1, 6), (0, 2, 4), (1, 3, 6) }) ShowsBox(Cell(shown, column, row, 7, 8), folder, left);
        // A frame that is missing in a file is said to be, without the squares of an empty picture.
        foreach (var (column, row) in new[] { (1, 0), (1, 2), (0, 3) })
        {
            var cell = Cli.Run("pixels", Cell(shown, column, row, 7, 8));
            Assert.Contains("FFFFFF", cell);
            Assert.DoesNotContain("CCCCCC", cell);
        }
        Refusal.Contains("--columns must be a multiple of 2", "preview", shown, "--frames", In(folder, "a.achj"), "--frames", In(folder, "b.achj"), "--columns", "3");
        // One file given twice stays one list.
        Assert.Contains("\"width\":102,", Cli.Run("preview", shown, "--frames", In(folder, "a.achj#Walk/0"), "--frames", In(folder, "a.achj#Walk/1"), "--columns", "1"));
    }

    [Fact]
    public void ALongTableGoesOnBesideItselfWithItsTitlesWhenThatShowsMore()
    {
        var folder = Folder();
        File.WriteAllText(In(folder, "a.achj"), Chains(("A", [.. Enumerable.Range(0, 75).Select(i => Json(i % 4 * 2))])));
        File.Copy(In(folder, "a.achj"), In(folder, "b.achj"));
        var shown = NewPath();
        string[] args = ["preview", shown, "--frames", In(folder, "a.achj"), "--frames", In(folder, "b.achj")];
        // 75 rows of 28 are more than 2000, so there are 38 and then 37 more. A part is 46 for "A/74" and two cells of 20.
        var (width, height) = (2 * 16 + 2 * (46 + 2 * 28) + 32, 2 * 16 + 20 + 38 * 28 - 8);
        Assert.Contains($"\"width\":{width},\"height\":{height},\"zoom\":10", Cli.Run(args));
        ShowsBox($"{shown}:{16 + 46 + 8},36,20,20", folder, 0);
        ShowsBox($"{shown}:{16 + 134 + 46 + 8 + 28},{36 + 28},20,20", folder, 39 % 4 * 2);
        // The titles of the columns are above both parts.
        Assert.Equal(Same, Cli.Run("diff", $"{shown}:{16 + 54},16,48,18", $"{shown}:{16 + 134 + 54},16,48,18"));
        // Asked for one part, it gets smaller. The number of columns says how many parts there are.
        Refusal.Contains("what fits: --columns 4 --zoom 10", [.. args, "--columns", "2"]);
        Assert.Contains($"\"width\":{2 * 16 + 3 * 102 + 2 * 32},", Cli.Run([.. args, "--columns", "6"]));
        // What the message says to use does fit.
        var message = Assert.Throws<CliError>(() => Cli.Run([.. args, "--zoom", "200"])).Message;
        foreach (var fitting in message[(message.IndexOf("fits: ") + 6)..].Split(", or ")) Assert.StartsWith("{\"width\":", Cli.Run([.. args, .. fitting.Split(' ')]));
    }

    [Fact]
    public void AColumnCanHaveAName()
    {
        var folder = Folder();
        File.WriteAllText(In(folder, "b.achj"), Chains(("Walk", [Json(4), Json(6)]), ("Stand", [Json(6)])));
        var (a, b) = (In(folder, "a.achj"), In(folder, "b.achj"));
        var (named, other, plain) = (NewPath(), NewPath(), NewPath());
        // The second selection from a file with a name goes in the same column, also without the name. "Before" is 6 letters.
        Assert.Contains($"\"width\":{32 + 82 + 8 + 70 + 8 + 70},", Cli.Run("preview", named, "--frames", $"Before={a}#Walk", "--frames", $"After={b}#Walk", "--frames", $"{a}#Stand", "--frames", $"After={b}#Stand"));
        ShowsBox(Cell(named, 0, 2, 7, 6), folder, 4);
        ShowsBox(Cell(named, 1, 2, 7, 6), folder, 6);
        // The name is what is written there.
        Cli.Run("preview", plain, "--view", $"Before={In(folder, "art.png")}:0,0,2,2");
        Assert.Equal(Same, Cli.Run("diff", $"{named}:106,16,70,18", $"{plain}:16,16,70,18"));
        // One name for frames of two files is one column, and one column with a name is a table too.
        Assert.Contains($"\"width\":{32 + 82 + 8 + 34},", Cli.Run("preview", other, "--frames", $"All={a}#Walk", "--frames", $"All={b}#Stand"));
        ShowsBox($"{other}:106,{36 + 2 * 28},20,20", folder, 6);

        Refusal.Contains("column \"All\" has Walk/0 from", "preview", other, "--frames", $"All={a}#Walk", "--frames", $"All={b}#Walk");
        Refusal.Contains("use --view", "preview", other, "--frames", $"A={In(folder, "art.png")}:0,0,2,2");
        Refusal.Contains("expected --frames", "preview", other, "--frames", $"={a}#Walk");
        // A file with the sign in its name still works.
        File.Copy(a, In(folder, "x=y.achj"));
        Assert.Contains("\"width\":", Cli.Run("preview", other, "--frames", In(folder, "x=y.achj#Walk")));
    }

    [Fact]
    public void TheRowSaysHowTheGameTurnsTheFrame()
    {
        var folder = Folder();
        File.WriteAllText(In(folder, "b.achj"), Chains(("Turn", [Json(0)])));
        File.Copy(In(folder, "a.achj"), In(folder, "c.achj"));
        // "mirrored" goes below "Turn/0," when it is so in each column, and otherwise there is the name of the column too.
        Assert.Contains($"\"width\":{32 + 94 + 2 * (8 + 20)},", Cli.Run("preview", NewPath(), "--frames", In(folder, "a.achj#Turn"), "--frames", In(folder, "c.achj#Turn")));
        Assert.Contains($"\"height\":{32 + 20 + 40},", Cli.Run("preview", NewPath(), "--frames", In(folder, "a.achj#Turn"), "--frames", In(folder, "c.achj#Turn")));
        Assert.Contains($"\"width\":{32 + 130 + 2 * (8 + 20)},", Cli.Run("preview", NewPath(), "--frames", In(folder, "a.achj#Turn"), "--frames", In(folder, "b.achj#Turn")));
    }

    [Fact]
    public void ABiggerBoxIsLinedUpByItsOffset()
    {
        var folder = Folder();
        // The box at 0 of b has 2 pixels more on the left, so its middle is 1 to the left in the game.
        File.WriteAllText(In(folder, "a.achj"), Chains(("A", [Json(4)])));
        File.WriteAllText(In(folder, "b.achj"), Chains(("A", [Json(2, width: 4, more: ", \"relativeX\": -1")])));
        Assert.EndsWith("\"area\":\"-2,0,4,2\"}", Cli.Run("preview", NewPath(), "--frames", In(folder, "a.achj"), "--frames", In(folder, "b.achj")));
    }

    [Fact]
    public void OnionShowsTheFrameBeforeOfTheSameFile()
    {
        var folder = Folder();
        File.Copy(In(folder, "a.achj"), In(folder, "b.achj"));
        string[] args = ["--frames", In(folder, "a.achj#Walk"), "--frames", In(folder, "b.achj#Walk")];
        var (plain, onion) = (NewPath(), NewPath());
        // Walk/1 has no hole to see Walk/0 through.
        Cli.Run(["preview", plain, .. args]);
        Cli.Run(["preview", onion, .. args, "--onion"]);
        Assert.Equal(Same, Cli.Run("diff", plain, onion));
        // With a hole in the second frame, both columns show the first one through it, and the first row nothing.
        File.WriteAllText(In(folder, "a.achj"), Chains(("Walk", [Json(2), Json(0)])));
        File.Copy(In(folder, "a.achj"), In(folder, "b.achj"), overwrite: true);
        Cli.Run(["preview", plain, .. args]);
        Cli.Run(["preview", onion, .. args, "--onion"]);
        Assert.Contains("\"different\":200,", Cli.Run("diff", plain, onion));
    }

    // Titles and size

    [Fact]
    public void LongTitlesGoOnInTheNextLine()
    {
        var image = WritePng(1, Red);
        // 12 letters fit above a small view, and a word that is longer is cut.
        Assert.Contains("\"width\":174,\"height\":73,", Cli.Run("preview", NewPath(), "--view", $"twelve signs and more={image}", "--zoom", "1"));
        Assert.Contains("\"height\":93,", Cli.Run("preview", NewPath(), "--view", $"abcdefghijklmnopqrstuvwxyz={image}", "--zoom", "1"));
        // Broken at a space, so these two look the same.
        var (one, other) = (NewPath(), NewPath());
        Cli.Run("preview", one, "--view", $"aaaa bbbbbbbbbb={image}", "--zoom", "1");
        Cli.Run("preview", other, "--view", $"aaaa        bbbbbbbbbb={image}", "--zoom", "1");
        Assert.Equal(Same, Cli.Run("diff", one, other));
        // A long title doesn't make the picture too large, as it did when it was one line.
        Assert.Contains("\"width\":174,", Cli.Run("preview", NewPath(), "--view", $"{new string('x', 300)}={image}", "--zoom", "1"));
    }

    [Theory]
    [InlineData("--zoom", "40", "--columns", "5")]
    [InlineData("--zoom", "40")]
    [InlineData("--columns", "40")]
    public void ATooLargePictureSaysWhatFits(params string[] options)
    {
        var image = WritePng(10, new uint[200].Select(_ => Red).ToArray());
        string[] views = [.. Enumerable.Range(0, 40).SelectMany(i => new[] { "--view", $"View {i}={image}" })];
        var message = Assert.Throws<CliError>(() => Cli.Run(["preview", NewPath(), .. views, .. options])).Message;
        Assert.Contains("; what fits: --columns ", message);
        foreach (var fitting in message[(message.IndexOf("fits: ") + 6)..].Split(", or "))
            Assert.StartsWith("{\"width\":", Cli.Run(["preview", NewPath(), .. views, .. fitting.Split(' ')]));
    }

    // Frame lists

    [Theory]
    [InlineData("Walk/*", 0, 1, 2, 3), InlineData("Walk/1-2", 1, 2), InlineData("Walk/0,3", 0, 3), InlineData("Walk/0,2-3", 0, 2, 3), InlineData("W*/3", 3), InlineData("Walk", 0, 1, 2, 3)]
    public void SeveralFramesInOneLine(string selector, params int[] frames)
    {
        var folder = Folder();
        File.WriteAllText(In(folder, "a.achj"), Chains(("Walk", [Json(0), Json(2), Json(4), Json(6)])));
        string[] names = [.. frames.Select(f => $"Walk/{f}")];
        Assert.Equal(names, Cli.Run("boxes", In(folder, "a.achj#" + selector)).Split('\n').Select(l => l.Split(' ')[0]));
        if (!selector.Contains('/')) return;
        File.WriteAllText(In(folder, "dot.sprite"), "size 1,1\ncolors:\nG 00FF00\nlayer a at 0,0\nG\n");
        File.WriteAllText(In(folder, "a.frames"), $"drawing dot.sprite on a.achj\n{selector} at 0,0\n");
        Assert.Equal(names, Cli.Run("draw", In(folder, "a.frames"), NewPath(), "--cells").Split('\n')[1..].Select(l => l.Split(' ')[0]));
    }

    [Theory]
    [InlineData("Walk/0-4", "Walk has 4 frame(s), counted from 0, so there is no Walk/0-4")]
    [InlineData("Walk/0,9", "so there is no Walk/0,9")]
    [InlineData("Walk/2-1", "frames are written as Walk/0, Walk/0-2, Walk/0,3 or Walk/*")]
    [InlineData("Walk/x", "frames are written as Walk/0, Walk/0-2, Walk/0,3 or Walk/*")]
    [InlineData("Walk/0,", "frames are written as Walk/0, Walk/0-2, Walk/0,3 or Walk/*")]
    public void AFrameListThatIsWrongIsRefused(string selector, string message)
    {
        var folder = Folder();
        File.WriteAllText(In(folder, "a.achj"), Chains(("Walk", [Json(0), Json(2), Json(4), Json(6)])));
        Refusal.Contains(message, "boxes", In(folder, "a.achj#" + selector));
    }

    // Layers that start left of the sprite or above it

    /// <summary>A 2x2 frame at 4,4 of an 8x8 sheet, and a scarf with an end that reaches out of it by 2 to the left and 1 up.</summary>
    static string Scarf()
    {
        var folder = Directory.CreateDirectory(NewPath("")).FullName;
        File.Copy(WritePng(8, [.. Enumerable.Range(0, 64).Select(i => i / 8 is 4 or 5 && i % 8 is 4 or 5 ? Red : Clear)]), In(folder, "art.png"));
        File.WriteAllText(In(folder, "a.achj"), Chains(("A", [Json(4, top: 4)])));
        File.WriteAllText(In(folder, "scarf.sprite"), "size 2,2\ncolors:\nB 0000FF\nG 00FF00\nlayer end at -2,-1\nBG.\n..B\n");
        File.WriteAllText(In(folder, "a.frames"), "drawing scarf.sprite#end on a.achj\nA/0 at 0,0\n");
        return folder;
    }

    [Fact]
    public void ALayerCanStartOutsideAndIsDrawnThereOnAFrame()
    {
        var folder = Scarf();
        var (cells, sheet) = (NewPath(), In(folder, "new.png"));
        Assert.Equal("frame corner at 2,1 of each box\nA/0 0,0,4,3", Cli.Run("draw", In(folder, "a.frames"), cells, "--cells"));
        Assert.Equal([Blue, Green, Clear, Clear, Clear, Clear, Blue, Red, Clear, Clear, Red, Red], PixelsOf(cells));
        Assert.EndsWith("\"area\":\"-2,-1,4,3\"}", Cli.Run("preview", NewPath(), "--view", $"A={In(folder, "a.achj#A/0")} + {In(folder, "scarf.sprite#end")}"));
        Cli.Run("draw", In(folder, "a.frames"), sheet, "--ops", In(folder, "ops.json"));
        // The box gets 1 row more at the bottom, to keep the offset a whole number.
        var region = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(In(folder, "ops.json")), "\"region\":\"(\\d+),(\\d+),(\\d+),(\\d+)\"").Groups;
        Assert.Equal("4,4", $"{region[3]},{region[4]}");
        Assert.Equal(Same, Cli.Run("diff", $"{sheet}:{region[1]},{region[2]},4,3", cells));
    }

    [Fact]
    public void APictureOfTheSpriteAloneSaysHowToMakeRoom()
    {
        var file = In(Scarf(), "scarf.sprite");
        Refusal.Contains("\"end\" starts at -2,-1", "draw", file, NewPath());
        Refusal.Contains("--left 2 --top 1", "draw", file, NewPath());
        // Less room is no mistake, and the layer still starts outside.
        Cli.Run("resize", file, "--left", "1");
        Refusal.Contains("\"end\" starts at -1,-1", "draw", file, NewPath());
        Cli.Run("resize", file, "--left", "1", "--top", "1");
        var output = NewPath();
        Cli.Run("draw", file, output);
        Assert.Equal([Blue, Green, Clear, Clear, Clear, Clear, Blue, Clear, Clear, Clear, Clear, Clear], PixelsOf(output));
    }

    [Fact]
    public void PixelsNumbersTheRoomOutsideAndLayerReadsItBack()
    {
        var folder = Scarf();
        var file = In(folder, "scarf.sprite");
        var before = File.ReadAllText(file);
        var grid = Cli.Run("pixels", file + "#end", "--over", In(folder, "a.achj#A/0"), "--box", "-3,-1,5,3");
        Assert.StartsWith("box -3,-1,5,3\n", grid);
        Assert.Contains("\n-1 .BG..\n", grid);
        Assert.Contains("layer", Cli.Run("layer", file, WriteText(grid), "end", "--replace"));
        Assert.Equal(before, File.ReadAllText(file));
    }

    [Fact]
    public void LayersOutsideCanBeEdited()
    {
        var file = In(Scarf(), "scarf.sprite");
        var before = File.ReadAllText(file);
        Cli.Run("flip", file + "#end", "left-right");
        Assert.Equal(before.Replace("BG.\n..B", ".GB\nB.."), File.ReadAllText(file));
        Cli.Run("recolor", file + "#end:-2,-1,3,1", "--map", "0000FF=FFFFFF");
        Assert.Equal(before.Replace("BG.\n..B", ".GA\nB..").Replace("G 00FF00\n", "G 00FF00\nA FFFFFF\n"), File.ReadAllText(file));
    }

    // What to do after draw --ops

    [Fact]
    public void TheNextStepKeepsTheAnimationFile()
    {
        var folder = Scarf();
        string Next(string output) => string.Join('\n', Cli.Run("draw", In(folder, "a.frames"), In(folder, output), "--ops", In(folder, "ops.json")).Split('\n')[^3..]).Replace("\"", "").Replace(folder.Replace('\\', '/'), "F");
        Assert.Equal("Next, with F/a.achj kept as it is:\n  cp F/a.achj F/b.achj\n  aecli edit F/b.achj --ops F/ops.json", Next("b.png"));
        // A sheet with the name of the animation.
        Assert.Contains("\n  cp F/a.achj F/a-new.achj\n  aecli edit F/a-new.achj ", Next("a.png"));
        File.Copy(In(folder, "a.achj"), In(folder, "b.achj"));
        Assert.Contains("cp F/a.achj F/b.achj   (it is there already; leave this out to keep other changes in it)\n", Next("b.png"));
    }
}
