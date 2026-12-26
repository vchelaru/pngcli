using Xunit;
using static PngCli.Tests.TestFiles;

namespace PngCli.Tests;

public class RelationTests
{
    /// <summary>A PNG from rows of characters: "." is transparent, and any other is a color.</summary>
    static string Draw(params string[] rows) => WritePng(rows[0].Length, [.. rows.SelectMany(r => r).Select(c => c == '.' ? 0 : (uint)c * 0x01030700 | 0xFF)]);

    static string[] LeftRight(string[] rows) => [.. rows.Select(r => string.Concat(r.Reverse()))];

    /// <summary>What is printed for the pictures after the first.</summary>
    static string Relation(params string[] args) => Cli.Run(["diff", .. args, "--relation"]).Split('\n', 2)[1];

    static string Compare(string[] a, string[] b)
    {
        var other = Draw(b);
        var printed = Relation(Draw(a), other);
        Assert.StartsWith(Path.GetFileName(other) + ": ", printed);
        return printed[(Path.GetFileName(other).Length + 2)..];
    }

    // No row or column is like another one, and nothing is symmetric.
    static readonly string[] Figure = ["......", ".ab...", ".cda..", ".efg..", ".h....", "......"];

    [Fact]
    public void TheSameWhateverColorTransparentPixelsHold() =>
        Assert.EndsWith(": the same", Relation(WritePng(2, 0xFF0000FF, 0, 0x00FF00FF, 0x0000FFFF), WritePng(2, 0xFF0000FF, 0x12345600, 0x00FF00FF, 0x0000FFFF)));

    [Fact]
    public void MirroredAroundTheMiddle()
    {
        Assert.Equal("mirrored left-right around the middle (between columns 2 and 3)", Compare(Figure, LeftRight(Figure)));
        Assert.Equal("mirrored up-down around the middle (between rows 2 and 3)", Compare(Figure, [.. Figure.Reverse()]));
        Assert.Equal("mirrored left-right around the middle (between columns 2 and 3) and up-down around the middle (between rows 2 and 3)", Compare(Figure, LeftRight([.. Figure.Reverse()])));
        Assert.Equal("mirrored left-right around the middle (column 1)", Compare(["abc", "cde"], ["cba", "edc"]));
    }

    [Fact]
    public void MirroredAroundAnotherLineAndMoved()
    {
        Assert.Equal("mirrored left-right around column 2", Compare(Figure, ["......", "..ba..", ".adc..", ".gfe..", "...h..", "......"]));
        Assert.Equal("mirrored left-right around the line between columns 1 and 2", Compare(Figure, [.. LeftRight(Figure).Select(r => r[2..] + "..")]));
        Assert.Equal("mirrored left-right around column 2 and moved 0,1", Compare(Figure, ["......", "......", "..ba..", ".adc..", ".gfe..", "...h.."]));
    }

    [Fact]
    public void Moved() => Assert.Equal("moved 2,-1", Compare(Figure, ["...ab.", "...cda", "...efg", "...h..", "......", "......"]));

    [Fact]
    public void AMoveThatTakesPixelsOutOfThePicture()
    {
        string[] wide = ["abcd", "bcad", "cabd", "aacd"];
        Assert.Equal("moved 1,0, and 4 pixels of the first one are outside", Compare(wide, [".abc", ".bca", ".cab", ".aac"]));
        Assert.Equal("moved 0,2, and 1 pixel of the first one is outside", Compare(Figure, ["......", "......", "......", ".ab...", ".cda..", ".efg.."]));
    }

    [Fact]
    public void ASymmetricPictureFitsSeveralRelationsAndAllAreSaid() =>
        Assert.Equal("fits 2 relations: the same; mirrored left-right around the middle (column 1)", Compare(["aba", "c.c"], ["aba", "c.c"]));

    [Fact]
    public void TwoEmptyPictures() => Assert.Equal("both are empty, so every relation fits", Compare(["..", ".."], ["..", ".."]));

    [Fact]
    public void OneEmptyPicture() => Assert.Equal("no relation fits all of it\n  pixels that differ: the same 2", Compare(["ab", ".."], ["..", ".."]));

    [Fact]
    public void RowsThatDiffer()
    {
        string[] first = ["abcd", "bcda", "cdab", "dabb"];
        Assert.Equal("no relation fits all of it\n  rows 0..1 the same; rows 2..3 mirrored left-right around the middle (between columns 1 and 2)", Compare(first, [.. first[..2], .. LeftRight(first[2..])]));
    }

    [Fact]
    public void ColumnsThatDiffer()
    {
        string[] first = ["abcd", "bcda", "cdab", "dabb"];
        string[] second = [.. first.Select((r, y) => r[..2] + first[3 - y][2..])];
        Assert.Equal("no relation fits all of it\n  columns 0..1 the same; columns 2..3 mirrored up-down around the middle (between rows 1 and 2)", Compare(first, second));
    }

    [Fact]
    public void AMovedPartAboveOneThatFitsNothing()
    {
        string[] first = ["......", ".ab...", ".cda..", ".efg..", ".h.h..", ".i.i.."], second = ["......", "..ab..", "..cda.", "..efg.", ".zy...", ".xw..."];
        var printed = Compare(first, second).Split('\n');
        Assert.Equal("  rows 0..3 moved 1,0; rows 4..5 fit nothing", printed[1]);
        Assert.StartsWith("  pixels that differ: the same 17; ", printed[^1]);
    }

    [Fact]
    public void APartThatFitsSeveralRelationsHasAll() =>
        Assert.Equal("no relation fits all of it\n  row 0 the same or mirrored left-right around the middle (column 1); row 1 fits nothing", Compare(["aba", "cde"], ["aba", "fgh"]).Split("\n  pixels")[0]);

    [Fact]
    public void WhenNothingFitsThePixelsOfEachRelationAreCounted()
    {
        // Moving takes nothing out here, because both boxes start in the corner.
        Assert.Equal("no relation fits all of it\n  pixels that differ: the same 2; mirrored left-right around the middle 2; mirrored up-down around the middle 2; "
            + "mirrored left-right around the middle and up-down around the middle 2", Compare(["ab"], ["cd"]));
    }

    [Fact]
    public void ManyPicturesEachAgainstTheFirst()
    {
        var (first, same, again, mirrored) = (Draw(Figure), Draw(Figure), Draw(Figure), Draw(LeftRight(Figure)));
        Assert.Equal($"{Path.GetFileName(same)}, {Path.GetFileName(again)}: the same\n{Path.GetFileName(mirrored)}: mirrored left-right around the middle (between columns 2 and 3)", Relation(first, same, mirrored, again));
    }

    [Fact]
    public void FramesOfAnAnimation()
    {
        var sheet = Draw("ab.bac", "cd.dcc");
        var animation = WriteText($$"""{"coordinateType":"Pixel","animationChains":[{"name":"Walk","frames":[{{string.Join(',', new[] { 0, 3 }.Select(x => $$"""{"textureName":"{{Path.GetFileName(sheet)}}","leftCoordinate":{{x}},"rightCoordinate":{{x + 2}},"bottomCoordinate":2}"""))}}]}]}""", ".achj");
        Assert.EndsWith("#Walk/1: mirrored left-right around the middle (between columns 0 and 1)", Relation($"{animation}#Walk"));
    }

    [Fact]
    public void BoxesOfDifferentSizes()
    {
        var sheet = Draw("ab.ab", "cd.cd", ".....");
        Assert.EndsWith(": 2x3, the same", Relation($"{sheet}:0,0,2,2", $"{sheet}:3,0,2,3"));
    }

    [Fact]
    public void ABackgroundCanBeTransparent()
    {
        var (a, b) = (Draw("ooooo", "oabco", "ocdao", "ooooo", "ooooo"), Draw("ooooo", "ooooo", "oabco", "ocdao", "ooooo"));
        var color = $"{'o' * 0x010307:X6}";
        Assert.EndsWith($"\nnote: {color} is at least half of the edge of these pictures; --empty {color} treats it as transparent", Relation(a, b));
        Assert.EndsWith(": moved 0,1", Relation(a, b, "--empty", color));
    }

    [Fact]
    public void WhatDoesNotGoWithIt()
    {
        Refusal.Contains("--out can't be used with --relation", "diff", "a.png", "b.png", "--relation", "--out", "c.png");
        Refusal.Contains("at least two pictures", "diff", Draw(Figure), "--relation");
    }
}
