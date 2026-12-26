using Xunit;
using static PngCli.Tests.TestFiles;

namespace PngCli.Tests;

/// <summary>Sheets laid out for people: a solid background, cells of another color, and things that are no sprites.</summary>
public class SheetLayoutTests
{
    // One letter for a color, so that a whole sheet can be read in the test.
    static readonly Dictionary<char, uint> Colors = new()
    {
        ['.'] = 0x00000000, ['g'] = 0x207040FF, ['c'] = 0x30A0B0FF, ['k'] = 0x101010FF, ['r'] = 0xC03020FF, ['b'] = 0x3040C0FF, ['w'] = 0xF0F0F0FF, ['m'] = 0xFF00FFFF, ['o'] = 0xE09020FF,
    };

    static string Png(params string[] rows) => WritePng(rows[0].Length, [.. rows.SelectMany(r => r).Select(c => Colors[c])]);
    static string Boxes(string sheet, params string[] options) => Cli.Run(["boxes", sheet, .. options]);
    static string NewSheet() => Path.Combine(Directory.CreateDirectory(NewPath("")).FullName, "all.sheet");

    /// <summary>A sheet of one color to put things on.</summary>
    static char[][] Ground(int width, int height, char color = 'g') => [.. Enumerable.Range(0, height).Select(_ => new string(color, width).ToCharArray())];

    static void Put(char[][] sheet, int x, int y, params string[] rows)
    {
        for (var i = 0; i < rows.Length; i++) rows[i].CopyTo(0, sheet[y + i], x, rows[i].Length);
    }

    static string Png(char[][] sheet) => Png([.. sheet.Select(r => new string(r))]);

    static readonly string[] Cell = ["cccccccc", "cccccccc", "cckkkccc", "cckrkccc", "cckkkccc", "cccccccc", "cccccccc", "cccccccc"];
    static string[] BlankCell => [.. Enumerable.Repeat("cccccccc", 8)];

    static char[][] ThreeCells()
    {
        var sheet = Ground(40, 30);
        for (var i = 0; i < 3; i++) Put(sheet, 2 + 10 * i, 2, Cell);
        return sheet;
    }

    [Fact]
    public void SpritesOnASolidBackgroundAreFound() => Assert.Equal("empty 207040\nsprite1 1,1,2,2\nsprite2 5,1,1,2", Boxes(Png(
        "gggggggg",
        "gkrggkgg",
        "grkggrgg",
        "gggggggg")));

    [Fact]
    public void TheCellsHaveTheirOwnBackgroundAndKeepTheirSize() =>
        Assert.Equal("empty 207040 30A0B0\nsprite1 2,2,8,8\nsprite2 12,2,8,8\nsprite3 22,2,8,8", Boxes(Png(ThreeCells())));

    [Fact]
    public void ABlockWithAThinOutlineIsNotACell()
    {
        var sheet = Ground(40, 12);
        for (var i = 0; i < 3; i++) Put(sheet, 2 + 10 * i, 2, "kkkkkk", "krrrrk", "krwwrk", "krwwrk", "krrrrk", "kkkkkk");
        Assert.Equal("empty 207040\nsprite1 2,2,6,6\nsprite2 12,2,6,6\nsprite3 22,2,6,6", Boxes(Png(sheet)));
    }

    [Fact]
    public void AColorThatIsAlsoInsideArtIsOnlyMentioned()
    {
        var sheet = ThreeCells();
        // A quarter of the color is where the background can't reach it.
        Put(sheet, 2, 14, "kkkkkkkkkkk", "kccccccccck", "kccccccccck", "kccccccccck", "kccccccccck", "kccccccccck", "kkkkkkkkkkk");
        var found = Boxes(Png(sheet));
        Assert.StartsWith("empty 207040\n", found);
        Assert.Contains("note: sprites may have cells with a background of 30A0B0; look, and if so add --empty 207040,30A0B0", found);
    }

    [Fact]
    public void MagentaIsABackgroundEvenInsideArt()
    {
        var sheet = ThreeCells();
        foreach (var row in sheet) for (var x = 0; x < row.Length; x++) if (row[x] == 'c') row[x] = 'm';
        Put(sheet, 2, 14, "kkkkkkkkkkk", "kmmmmmmmmmk", "kmmmmmmmmmk", "kmmmmmmmmmk", "kmmmmmmmmmk", "kmmmmmmmmmk", "kkkkkkkkkkk");
        Assert.StartsWith("empty 207040 FF00FF\n", Boxes(Png(sheet)));
    }

    [Fact]
    public void GivenColorsReplaceTheOnesFound()
    {
        var sheet = Png(ThreeCells());
        Assert.StartsWith("empty 207040\nsprite1 2,2,8,8\n", Boxes(sheet, "--empty", "207040"));
        Assert.Equal("sprite1 0,0,40,30", Boxes(sheet, "--empty", "none"));
    }

    [Fact]
    public void ATransparentSheetHasNoOtherBackground() => Assert.Equal("sprite1 0,0,4,2\nsprite2 5,0,1,2", Boxes(Png("gggg.g", "gkkg.g")));

    [Fact]
    public void APictureOfOneColorIsNotAllBackground() => Assert.Equal("sprite1 0,0,3,2", Boxes(Png("rrr", "rrr")));

    [Fact]
    public void TheCellColorOfATransparentSheetIsOnlyMentioned()
    {
        var sheet = ThreeCells();
        foreach (var row in sheet) for (var x = 0; x < row.Length; x++) if (row[x] == 'g') row[x] = '.';
        var found = Boxes(Png(sheet));
        Assert.StartsWith("sprite1 2,2,8,8\n", found);
        Assert.EndsWith("a background of 30A0B0; look, and if so add --empty 30A0B0", found);
    }

    // What is no sprite

    [Fact]
    public void ALabelIsListedAsText()
    {
        var sheet = ThreeCells();
        for (var i = 0; i < 6; i++) Put(sheet, 2 + 4 * i, 14, "www", "gwg", "gwg", "gwg", "www");
        Assert.EndsWith("sprite3 22,2,8,8\nnote: text 2,14,23,5", Boxes(Png(sheet)));
    }

    [Fact]
    public void AStripOfPlainBlocksIsAPalette()
    {
        var sheet = ThreeCells();
        Put(sheet, 2, 14, [.. Enumerable.Repeat("wwwkkkrrrbbb", 3)]);
        Assert.EndsWith("sprite3 22,2,8,8\nnote: palette 2,14,12,3", Boxes(Png(sheet)));
    }

    [Fact]
    public void ABannerAcrossTheSheetIsAFrame()
    {
        var sheet = ThreeCells();
        Put(sheet, 0, 14, new string('k', 40), new string('b', 40), new string('k', 40));
        Assert.EndsWith("sprite3 22,2,8,8\nnote: frame 0,14,40,3", Boxes(Png(sheet)));
    }

    [Fact]
    public void ACellWithNothingInItIsListed()
    {
        var sheet = ThreeCells();
        Put(sheet, 2, 14, BlankCell);
        Assert.EndsWith("sprite3 22,2,8,8\nnote: empty-cell 2,14,8,8", Boxes(Png(sheet)));
    }

    // Cells that touch

    static string TouchingCells()
    {
        var sheet = ThreeCells();
        Put(sheet, 2, 14, Cell);
        Put(sheet, 10, 14, BlankCell);
        Put(sheet, 18, 14, Cell);
        return Png(sheet);
    }

    [Fact]
    public void CellsThatTouchAreSuspected()
    {
        var found = Boxes(TouchingCells());
        Assert.Contains("\nsprite4 2,14,24,8\n", found);
        Assert.EndsWith("note: 1 cells are as big as several 8x8 ones in a row: sprite4. If they hold several sprites, add --grid 8,8", found);
    }

    [Fact]
    public void AGridSplitsThemAndLeavesOutTheOnesWithoutArt() => Assert.EndsWith("\nsprite3 22,2,8,8\nsprite4 2,14,8,8\nsprite5 18,14,8,8", Boxes(TouchingCells(), "--grid", "8,8"));

    [Fact]
    public void AGridOnASheetWithoutCells() => Assert.Equal("sprite1 0,0,2,2\nsprite2 4,0,2,2", Boxes(Png("rr..b.", "rr...b"), "--grid", "2,2"));

    [Theory]
    [InlineData("8"), InlineData("0,8"), InlineData("8,-1")]
    public void AWrongGrid(string size) => Refusal.Contains("--grid needs the width and height of a cell", "boxes", Png("r"), "--grid", size);

    [Fact]
    public void ThePictureShowsWhatWasFoundAndWhatWasLeftOut()
    {
        var sheet = ThreeCells();
        Put(sheet, 2, 14, [.. Enumerable.Repeat("wwwkkkrrrbbb", 3)]);
        var look = NewPath();
        Boxes(Png(sheet), "--out", look);
        var pixels = PixelsOf(look);
        // 4 times as big, with the lines just outside the boxes.
        Assert.Equal(160 * 120, pixels.Length);
        Assert.Equal(0x005AFFFFu, pixels[7 * 160 + 20]);
        Assert.Equal(0xFF0000FFu, pixels[55 * 160 + 20]);
    }

    // Taking it apart

    [Fact]
    public void TheListCutsASheetThatIsTheSameInsideTheBoxes()
    {
        var drawn = ThreeCells();
        for (var i = 0; i < 6; i++) Put(drawn, 2 + 4 * i, 14, "www", "gwg", "gwg", "gwg", "www");
        var (sheet, all, again) = (Png(drawn), NewSheet(), NewPath());
        Assert.Contains("\"placed\":3,\"sprites\":3,\"pngs\":0,\"outsidePixels\":54,", Cli.Run("cut", sheet, WriteText(Boxes(sheet)), all));
        Cli.Run("draw", all, again);
        Assert.Contains("\"different\":0,", Cli.Run("diff", sheet, again, "--empty", "207040,30A0B0", "--ignore", "2,14,23,5"));
        Assert.Contains("\"different\":54,", Cli.Run("diff", sheet, again, "--empty", "207040,30A0B0"));
    }

    [Fact]
    public void EnclosedBackgroundIsReported()
    {
        var sheet = Png(
            "ggggggg",
            "gkkkkgg",
            "gkggkgg",
            "gkkkkgg",
            "ggggggg");
        Assert.Contains("\"enclosedPixels\":2,\"enclosed\":[\"hero 2 pixels: 1,1,2,1\"]", Cli.Run("cut", sheet, WriteText("hero 1,1,4,3"), NewSheet(), "--empty", "207040"));
        Assert.Contains("\"enclosedPixels\":2,\"enclosed\":[\"2 pixels: 1,1,2,1\"]", Cli.Run("sprite", sheet, NewPath(".sprite"), "--box", "1,1,4,3", "--empty", "207040"));
        Assert.DoesNotContain("enclosed", Cli.Run("sprite", sheet, NewPath(".sprite"), "--box", "1,1,4,3"));
    }

    [Fact]
    public void ColorsInTheListAndInTheOptionAreRefused() => Refusal.Contains("has an \"empty\" line", "cut", Png("gr"), WriteText("empty 207040\na 1,0,1,1"), NewSheet(), "--empty", "207040");

    [Fact]
    public void ASpriteCanBeNamedEmpty() => Assert.Contains("\"placed\":1,", Cli.Run("cut", Png("gr"), WriteText("empty 1,0,1,1"), NewSheet()));

    [Fact]
    public void AWrongColor() => Refusal.Contains("expected the background colors as RRGGBB", "boxes", Png("gr"), "--empty", "green");

    // Palettes

    [Fact]
    public void ThePaletteOfAnImage() => Assert.Equal("2 colors\nC03020 3 brightness 35\n101010 2 brightness 6", Cli.Run("palette", Png("rrk", "rk.")));

    [Fact]
    public void ThePaletteOfABoxWithoutItsBackground() => Assert.Equal("1 colors\nC03020 2 brightness 35", Cli.Run("palette", Png("grrk") + ":0,0,3,1", "--empty", "207040"));

    [Fact]
    public void ColorsOutsideAPaletteAreNamedWithTheirPixels()
    {
        var art = Png("rkb", "b.r");
        Assert.Equal("1 of 3 colors are not in the palette of 2:\n3040C0 2 at 2,0 0,1", Cli.Run("palette", art, "--only", Png("krk")));
        Assert.Equal("1 of 3 colors are not in the palette of 2:\n101010 1 at 1,0", Cli.Run("palette", art, "--only", "C03020,3040C0"));
        Assert.Equal("all 3 colors are in the palette of 4", Cli.Run("palette", art, "--only", "C03020,3040C0,101010,FFFFFF"));
    }

    [Fact]
    public void RecoloredCopiesAreGrouped()
    {
        var (red, blue, moved, other) = (Png("rk", "kr"), Png("bk", "kb"), Png("...", ".rk", ".kr"), Png("rk", "rr"));
        Assert.Equal($"{red} C03020 101010\n{blue} C03020>3040C0\n{moved} the same", Cli.Run("recolors", red, blue, other, moved));
    }

    [Fact]
    public void TwoColorsMadeOneIsAnotherDrawing() => Assert.Equal("no two of the 2 pictures are the same drawing", Cli.Run("recolors", Png("rkb"), Png("rkr")));

    [Fact]
    public void ASheetsSpritesAreComparedOnce()
    {
        var sheet = Png("rk.bk.rk");
        var all = NewSheet();
        Cli.Run("cut", sheet, WriteText("red 0,0,2,1\nblue 3,0,2,1\nred 6,0,2,1"), all);
        Assert.Equal("red.sprite C03020 101010\nblue.sprite C03020>3040C0", Cli.Run("recolors", all));
    }

    [Fact]
    public void OnePictureHasNothingToCompare() => Refusal.Contains("one picture has nothing to be compared with", "recolors", Png("r"));

    [Fact]
    public void FlippedCopiesSayWhichWay()
    {
        var (first, across, down, both) = (Png("rkb", "rrr"), Png("bkr", "rrr"), Png("rrr", "okb"), Png("rrr", "bkr"));
        Assert.Equal($"{first} C03020 101010 3040C0\n{across} flipped left-right\n{both} flipped left-right and top-bottom", Cli.Run("recolors", first, across, both));
        Assert.StartsWith("no two of the 2", Cli.Run("recolors", first, down));
    }

    [Fact]
    public void AFlippedCopyCanHaveOtherColorsToo()
    {
        var (first, other) = (Png("rkb", "rrr"), Png("ooo", "okw"));
        Assert.Equal($"{first} C03020 101010 3040C0\n{other} flipped top-bottom C03020>E09020 3040C0>F0F0F0", Cli.Run("recolors", first, other));
    }

    [Fact]
    public void ThePaletteOfSeveralImages()
    {
        var folder = Directory.CreateDirectory(NewPath("")).FullName;
        Directory.CreateDirectory(Path.Combine(folder, "in"));
        File.Copy(Png("rrk"), Path.Combine(folder, "a.png"));
        File.Copy(Png("rb"), Path.Combine(folder, "in", "b.png"));
        Assert.Equal("3 colors in 2 images\nC03020 3 brightness 35 in 2\n101010 1 brightness 6 in 1\n3040C0 1 brightness 29 in 1", Cli.Run("palette", folder));
        Assert.Equal($"{Path.Combine(folder, "in", "b.png")}: 1 of 2 colors are not in the palette of 2:\n3040C0 1 at 1,0\n1 of 2 images have only colors of the palette of 2", Cli.Run("palette", folder, "--only", "C03020,101010"));
        Assert.Equal("all 2 colors are in the palette of 3", Cli.Run("palette", Png("bk"), "--only", folder));
        Assert.StartsWith("2 colors in 2 images\n", Cli.Run("palette", Png("r"), Png("rk")));
        Refusal.Contains("no .sprite or .png files in", "palette", Directory.CreateDirectory(NewPath("")).FullName);
    }

    // Swatches

    [Fact]
    public void PlainBlocksBesideEachOtherAreAPaletteButOneAloneIsASprite()
    {
        var sheet = Ground(40, 20);
        foreach (var (x, color) in new[] { (2, 'r'), (8, 'b'), (14, 'k'), (30, 'o') }) Put(sheet, x, 2, [.. Enumerable.Repeat(new string(color, 4), 4)]);
        Assert.Equal("empty 207040\nsprite1 30,2,4,4\nnote: palette 2,2,16,4", Boxes(Png(sheet)));
    }

    // Suggested grids

    // Tiles whose ground goes on in some places and changes in others, as in most tile sets.
    static char[][] Tiles()
    {
        var sheet = Ground(48, 48, '.');
        var random = new Random(3);
        for (var y = 0; y < 48; y += 8)
            for (var x = 0; x < 48; x += 8)
            {
                var color = "rbkow"[random.Next(5)];
                Put(sheet, x, y, [.. Enumerable.Repeat(new string(color, 8), 8)]);
                sheet[y + 3][x + 4] = 'w';
                sheet[y + 4][x + 5] = 'k';
            }
        return sheet;
    }

    [Fact]
    public void TilesAreSuggestedAsAGridWithTheCommandThatSplitsThem()
    {
        var sheet = Png(Tiles());
        var found = Boxes(sheet);
        Assert.StartsWith("sprite1 0,0,48,48\n", found);
        Assert.Contains("note: sprite1: 0,0,48,48 looks like 8x8 cells\n", found);
        Assert.Contains(" --grid 8,8:0,0,48,48", found);
        var split = Boxes(sheet, "--grid", "8,8:0,0,48,48");
        Assert.Contains("\nsprite36 40,40,8,8", split);
        Assert.DoesNotContain("looks like", split);
    }

    static readonly string[] Head = ["..kkkk..", ".krrrrk.", "krwrrwrk", "krrrrrrk", ".krrrrk.", ".krrrrk.", "..kkkk.."];

    [Fact]
    public void SpritesInARowThatTouchAreSuggestedAsAGrid()
    {
        var sheet = Ground(40, 12, '.');
        for (var i = 0; i < 4; i++) Put(sheet, 8 * i, 2, Head);
        Assert.Contains("sprite1: 0,2,32,7 looks like 8x7 cells", Boxes(Png(sheet)));
    }

    [Fact]
    public void OneDrawingIsNoGrid()
    {
        var sheet = Ground(20, 12, '.');
        Put(sheet, 2, 2, Head);
        Assert.DoesNotContain("looks like", Boxes(Png(sheet)));
        // The hole makes both halves alike, but it is one ring.
        Put(sheet, 2, 2, "kkkkkkkkkkkkkkkk", "kk............kk", "kk............kk", "kk............kk", "kk............kk", "kk............kk", "kkkkkkkkkkkkkkkk");
        Assert.DoesNotContain("looks like", Boxes(Png(sheet)));
    }

    [Fact]
    public void AFrameWithAPatternIsNoGrid()
    {
        var sheet = Ground(66, 66, '.');
        for (var y = 1; y < 65; y++)
            for (var x = 1; x < 65; x++)
                if (x < 5 || y < 5 || x >= 61 || y >= 61) sheet[y][x] = ((x - 1) / 8 + (y - 1) / 8) % 2 == 0 ? 'r' : 'k';
        Assert.Equal("sprite1 1,1,64,64", Boxes(Png(sheet)));
    }

    [Fact]
    public void AGridForAPartLeavesTheRestAsItIs()
    {
        var sheet = Ground(30, 20, '.');
        Put(sheet, 0, 0, Head);
        Put(sheet, 8, 0, Head);
        // Reaches into the part from below, and touches nothing.
        Put(sheet, 18, 5, "rr", "rr", "rr", "rr", "rr");
        Assert.Equal("sprite1 0,0,8,8\nsprite2 8,0,8,8\nsprite3 18,5,2,5", Boxes(Png(sheet), "--grid", "8,8:0,0,24,8"));
    }

    [Theory]
    [InlineData("overlap; a pixel can be in one cell only", "2,2:0,0,4,2", "2,2:2,0,2,2")]
    [InlineData("only one --grid can be for the whole picture", "2,2", "1,1")]
    [InlineData("is outside the 4x2 image", "2,2:0,0,6,2", "2,2")]
    public void WrongGridsForParts(string message, string first, string second) => Refusal.Contains(message, "boxes", Png("rrrr", "rrrr"), "--grid", first, "--grid", second);

    // Sprites that fell apart

    [Fact]
    public void TwoPartsAsHighAsTheirNeighborsAreMaybeOne()
    {
        string[] whole = ["rrrr", "rrrr", "rrrr", "rrrr", "rrrr", "rrrr", "rrrr", "rrrr"];
        var sheet = Ground(40, 12, '.');
        foreach (var x in new[] { 8, 15 }) Put(sheet, x, 1, whole);
        Assert.DoesNotContain("may be one", Boxes(Png(sheet)));
        Put(sheet, 15, 5, "....");
        var found = Boxes(Png(sheet));
        Assert.DoesNotContain("may be one", found);
        Put(sheet, 22, 1, whole);
        found = Boxes(Png(sheet));
        Assert.Equal("sprite1 8,1,4,8\nsprite2 15,1,4,4\nsprite3 15,6,4,3\nsprite4 22,1,4,8\nnote: sprite2 and sprite3 may be one sprite, which would be as high as others beside it. --gap 1 joins them", found);
        Assert.Equal("sprite1 8,1,4,8\nsprite2 15,1,4,8\nsprite3 22,1,4,8", Boxes(Png(sheet), "--gap", "1"));
    }

    [Fact]
    public void ManySinglePixelsAreMentionedOnce() => Assert.EndsWith("note: 5 sprites are a single pixel. If they are parts of bigger drawings, such as sparks, a --grid with the cells of those keeps them together", Boxes(Png("r.r.r.r.r")));

    // Names

    [Fact]
    public void NamesStayWithTheirSpriteWhenTheListChanges()
    {
        var sheet = Png("r.r...b", "......." , "k......");
        var old = WriteText("left 0,0,1,1\nright 2,0,1,1\nfoot 0,2,1,1\ngone 4,1,1,1\n");
        Assert.Equal("left 0,0,1,1\nright 2,0,1,1\nsprite1 6,0,1,1\nfoot 0,2,1,1\nnote: without an old name: sprite1\nnote: old names that found no box: gone 4,1,1,1", Boxes(sheet, "--names", old));
        Assert.Equal("left 0,0,3,3\nsprite1 6,0,1,1\nnote: left now has in it: right, foot, gone".Replace(", gone", ""), Boxes(sheet, "--names", old, "--gap", "1").Split("\nnote: without")[0]);
    }

    [Fact]
    public void ANewNumberIsNeverAnOldName() => Assert.StartsWith("sprite2 0,0,1,1\nsprite1 2,0,1,1\n", Boxes(Png("r.r"), "--names", WriteText("sprite1 2,0,1,1")));

    [Fact]
    public void SomethingLeftOutKeepsTheNameItWasGiven()
    {
        var sheet = ThreeCells();
        Put(sheet, 2, 14, [.. Enumerable.Repeat("wwwkkkrrrbbb", 3)]);
        var found = Boxes(Png(sheet), "--names", WriteText("bar 2,14,12,3"));
        Assert.Contains("\nbar 2,14,12,3", found);
        Assert.DoesNotContain("note: palette", found);
    }

    [Fact]
    public void AListWithoutNamesIsRefused() => Refusal.Contains("write the new list to another file", "boxes", Png("r"), "--names", WriteText(""));

    // Proof

    [Fact]
    public void TheListIsEnoughToCompareTheRebuiltSheet()
    {
        var drawn = ThreeCells();
        for (var i = 0; i < 6; i++) Put(drawn, 2 + 4 * i, 14, "www", "gwg", "gwg", "gwg", "www");
        var (sheet, all, again) = (Png(drawn), Path.Combine(NewPath(""), "not", "there", "all.sheet"), NewPath());
        var list = WriteText(Boxes(sheet));
        Cli.Run("cut", sheet, list, all);
        Cli.Run("draw", all, again);
        Assert.Equal("{\"different\":0,\"bounds\":null,\"ignored\":54}", Cli.Run("diff", sheet, again, "--ignore", list));
    }

    [Fact]
    public void EnclosedAreasCanBeMarkedInAPicture()
    {
        var drawn = Ground(24, 24);
        Put(drawn, 2, 2, [.. Enumerable.Repeat(new string('k', 20), 20)]);
        Put(drawn, 16, 16, "gg");
        var (sheet, folder) = (Png(drawn), NewPath(""));
        var look = Path.Combine(folder, "look.png");
        Cli.Run("cut", sheet, WriteText("hero 2,2,20,20"), Path.Combine(folder, "all.sheet"), "--empty", "207040", "--marked", look);
        // 4 times as big.
        Assert.Equal(2 * 16, PixelsOf(look).Count(p => p == 0xFFE600FF));
    }

    [Fact]
    public void ALongListOfAreasIsShortenedForEachSpriteOnItsOwn()
    {
        var sheet = Png("kkkkkkkkkkkkk", "kgkgkgkgkgkgk", "kkkkkkkkkkkkk");
        Assert.Contains("[\"6 pixels: 1,1,1,1 3,1,1,1 5,1,1,1 7,1,1,1 9,1,1,1 and 1 smaller\"]", Cli.Run("sprite", sheet, NewPath(".sprite"), "--empty", "207040"));
    }
}
