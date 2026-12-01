using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Wtf.DesktopUiAudit.Tests;

[TestClass]
public class UnifiedDiffTests
{
    [TestMethod]
    public void Text_Identical_ReturnsEmpty()
        => Assert.AreEqual("", UnifiedDiff.Text("a.cs", "one\ntwo\nthree", "one\ntwo\nthree"));

    [TestMethod]
    public void Text_SingleLineReplace_PinsExactOutput()
    {
        var diff = UnifiedDiff.Text("f.cs", "a\nb\nc\nd\ne", "a\nb\nX\nd\ne");
        Assert.AreEqual("--- a/f.cs\n+++ b/f.cs\n@@ -1,5 +1,5 @@\n a\n b\n-c\n+X\n d\n e\n", diff);
    }

    [TestMethod]
    public void Text_PureInsertion_CountsZeroDeleted()
    {
        var before = "a\nb\nc";
        var after = "a\nNEW\nb\nc";
        var diff = UnifiedDiff.Text("f.cs", before, after);
        StringAssert.Contains(diff, "@@ -1,3 +1,4 @@");
        StringAssert.Contains(diff, "+NEW");
        Assert.IsFalse(diff.Contains("\n-"), "no deletion lines");
    }

    [TestMethod]
    public void Text_DistantEdges_SplitIntoTwoHunks()
    {
        var before = string.Join("\n", Enumerable.Range(1, 20).Select(i => $"l{i}"));
        var after = before.Replace("\nl2\n", "\nL2\n").Replace("\nl19\n", "\nL19\n");
        var diff = UnifiedDiff.Text("f.cs", before, after);
        // one "\n@@ " before the first hunk and one before the second: 2 hunks -> 3 pieces
        Assert.AreEqual(2, diff.Split("\n@@ ").Length - 1, "changes 17 lines apart must not merge into one hunk");
    }

    [TestMethod]
    public void Text_CrlfInput_DiffsWithLfContent()
    {
        var diff = UnifiedDiff.Text("f.cs", "a\r\nb\r\nc", "a\r\nX\r\nc");
        StringAssert.Contains(diff, "-b\n");
        StringAssert.Contains(diff, "+X\n");
    }

    [TestMethod]
    public void Text_InsertAtEnd_AppendsHunk()
    {
        var diff = UnifiedDiff.Text("f.cs", "a\nb", "a\nb\nc");
        StringAssert.Contains(diff, "@@ -1,2 +1,3 @@");
        StringAssert.Contains(diff, "+c\n");
    }

    // ---- mutation killers: LCS tie order, side counters, hunk merge boundary, trim, cell cap ----

    [TestMethod]
    public void Text_LcsTie_PinsDeleteFirstOrder()
    {
        // dp[x+1,y] == dp[x,y+1] here: the walk must consume the a-side (delete "-1" first).
        Assert.AreEqual("--- a/f.cs\n+++ b/f.cs\n@@ -1,2 +1,2 @@\n-1\n 2\n+1\n",
            UnifiedDiff.Text("f.cs", "1\n2", "2\n1"));
    }

    [TestMethod]
    public void Text_PureDeletion_BCounterStandsStill()
    {
        var diff = UnifiedDiff.Text("f.cs", "a\nb\nc\nd\ne", "a\nc\nd\ne");
        StringAssert.StartsWith(diff.Split('\n')[2], "@@ -1,5 +1,4 @@", "a deletion advances only the a-side counter");
    }

    [TestMethod]
    public void Text_DeleteFirstLine_ClampsHunkStart()
    {
        Assert.AreEqual("--- a/f.cs\n+++ b/f.cs\n@@ -1,4 +1,3 @@\n-a\n b\n c\n d\n",
            UnifiedDiff.Text("f.cs", "a\nb\nc\nd", "b\nc\nd"));
    }

    [TestMethod]
    public void Text_InsertFirstLine_ClampsHunkStart()
    {
        Assert.AreEqual("--- a/f.cs\n+++ b/f.cs\n@@ -1,3 +1,4 @@\n+a\n b\n c\n d\n",
            UnifiedDiff.Text("f.cs", "b\nc\nd", "a\nb\nc\nd"));
    }

    [TestMethod]
    public void Text_ChangeDistance_SevenApartMerges_EightApartSplits()
    {
        var before = string.Join("\n", Enumerable.Range(0, 16).Select(i => $"l{i}"));
        var seven = UnifiedDiff.Text("f.cs", before, before.Replace("\nl1\n", "\nL1\n").Replace("\nl8\n", "\nL8\n"));
        Assert.AreEqual(1, seven.Split("\n@@ ").Length - 1, "context windows touching (gap 7) must merge into one hunk");
        var eight = UnifiedDiff.Text("f.cs", before, before.Replace("\nl1\n", "\nL1\n").Replace("\nl9\n", "\nL9\n"));
        Assert.AreEqual(2, eight.Split("\n@@ ").Length - 1, "one line past the windows (gap 8) must split the hunk");
    }

    [TestMethod]
    public void Text_MiddleChangeInHugeFile_TrimKeepsOnlyTheContextWindow()
    {
        var before = string.Join("\n", Enumerable.Range(1, 2500).Select(i => $"x{i}"));
        var lines = UnifiedDiff.Text("f.cs", before, before.Replace("\nx1251\n", "\nNEW\n")).Split('\n');
        Assert.AreEqual(11, lines.Length - 1, "2 file headers + hunk header + 3 context + change + 1 insert + 3 context");
        Assert.AreEqual("@@ -1248,7 +1248,7 @@", lines[2]);
        Assert.AreEqual(" x1250", lines[5]);
        Assert.AreEqual("-x1251", lines[6]);
        Assert.AreEqual("+NEW", lines[7]);
        Assert.AreEqual(" x1254", lines[10]);
    }

    [TestMethod]
    public void Text_ExactlyCapCells_RunsLcs_OneMoreCellFallsBackToReplaceBlock()
    {
        static string Text(string[] ls) => string.Join("\n", ls);
        var base2000 = Enumerable.Range(0, 2000).Select(i => $"x{i}").ToArray();
        // first and last lines changed: nothing trims, the middle is 2000x2000 = exactly MaxLcsCells.
        var at = UnifiedDiff.Text("f.cs", Text(base2000), Text(["y0", .. base2000[1..1999], "y1999"]));
        StringAssert.Contains(at, "\n x1\n", "exactly 4M cells is inside the cap: shared lines stay LCS context");
        Assert.AreEqual(3, at.Split('\n').Count(l => l.StartsWith("-")), "two deletes (first+last line) plus the --- file header");

        var base2001 = base2000.Append("z").ToArray();
        var over = UnifiedDiff.Text("f.cs", Text(base2001), Text(["y0", .. base2001[1..2000], "y2001"]));
        Assert.IsFalse(over.Contains("\n x1\n"), "one cell past the cap must emit one replace block, no LCS context");
        Assert.AreEqual(2002, over.Split('\n').Count(l => l.StartsWith("-")), "2001 deletes plus the --- file header");
    }

    // ---- mutation killers: prefix/suffix bound crashes, hunk window after an emit, LCS walk branches ----

    private static int CountPrefix(string diff, char prefix) =>
        diff.Split('\n').Count(l => l.StartsWith(prefix) && !l.StartsWith("---") && !l.StartsWith("+++"));

    [TestMethod]
    public void Text_PrefixRunsToShorterAfter_BoundsStopBeforeIndex()
        => Assert.AreEqual(
            "--- a/f\n+++ b/f\n@@ -1,3 +1,1 @@\n a\n-b\n-c\n",
            UnifiedDiff.Text("f", "a\nb\nc", "a"),
            "the prefix loop must stop at b's end (<= instead of < crashes there)");

    [TestMethod]
    public void Text_AllCommonIntoLongerAfter_PrefixCapNeverRunsPastA()
        => Assert.AreEqual(
            "--- a/f\n+++ b/f\n@@ -1,2 +1,5 @@\n A\n A\n+A\n+A\n+A\n",
            UnifiedDiff.Text("f", "A\nA", "A\nA\nA\nA\nA"),
            "a fully common prefix into a longer 'after' keeps the suffix bounds at zero (a.Length + prefix walks a[-1])");

    [TestMethod]
    public void Text_AllCommonIntoShorterAfter_SuffixCapNeverRunsPastB()
        => Assert.AreEqual(
            "--- a/f\n+++ b/f\n@@ -1,5 +1,2 @@\n A\n A\n-A\n-A\n-A\n",
            UnifiedDiff.Text("f", "A\nA\nA\nA\nA", "A\nA"),
            "the mirror case: b.Length + prefix would read b[-1]");

    [TestMethod]
    public void Text_CommonEdgesAroundOneChange_TrimmedMiddleStaysTiny()
    {
        var prefix2000 = Enumerable.Range(0, 2000).Select(i => $"P{i:D4}");
        var suffix2000 = Enumerable.Range(0, 2000).Select(i => $"S{i:D4}");
        var before = string.Join("\n", prefix2000.Append("X").Concat(suffix2000));
        var after = string.Join("\n", prefix2000.Append("Y").Concat(suffix2000));
        Assert.AreEqual(
            "--- a/f\n+++ b/f\n@@ -1998,7 +1998,7 @@\n P1997\n P1998\n P1999\n-X\n+Y\n S0000\n S0001\n S0002\n",
            UnifiedDiff.Text("f", before, after),
            "2000 identical lines on both sides must be trimmed; skipping the trim pushes the middle past the LCS cap into a replace block");
    }

    [TestMethod]
    public void Text_ReplaceBlockFallback_KeepsEveryDuplicateDeletedLine()
    {
        var am = new[] { "DUP", "DUP" }.Concat(Enumerable.Range(0, 1999).Select(i => $"E{i:D4}")).ToArray();
        var bm = Enumerable.Range(0, 2001).Select(i => $"F{i:D4}").ToArray();
        var diff = UnifiedDiff.Text("f", string.Join("\n", am), string.Join("\n", bm));
        Assert.AreEqual(2, diff.Split('\n').Count(l => l == "-DUP"), "Except instead of Concat would drop the duplicated -DUP row");
        Assert.AreEqual(2001, CountPrefix(diff, '-'));
        Assert.AreEqual(2001, CountPrefix(diff, '+'));
    }

    [TestMethod]
    public void Text_DeletionsNineAndSevenApart_MergesGapSevenIntoOneHunk()
    {
        var a = new[] { "P0", "P1", "P2", "P3", "P4", "X", "C0", "C1", "C2", "C3", "C4", "C5", "C6", "C7", "Y",
            "D0", "D1", "D2", "D3", "D4", "D5", "Z", "E0", "E1", "E2", "E3", "E4", "E5", "E6", "W",
            "T0", "T1", "T2", "T3", "T4", "T5", "T6", "T7", "T8", "T9" };
        var b = a.Where((_, i) => i != 5 && i != 14 && i != 21 && i != 29).ToArray();
        var diff = UnifiedDiff.Text("f", string.Join("\n", a), string.Join("\n", b));
        Assert.AreEqual(3, diff.Split('\n').Count(l => l.StartsWith("@@")),
            "gap 9 splits, gap 7 must merge: the window set after an emit reaches k+1+context, not less");
        Assert.AreEqual(4, CountPrefix(diff, '-'));
        Assert.AreEqual(0, CountPrefix(diff, '+'));
    }

    [TestMethod]
    public void Text_DeletionsNineAndEightApart_SplitsAndStopsContextAtThreeLines()
    {
        var a = new[] { "P0", "P1", "P2", "P3", "P4", "X", "C0", "C1", "C2", "C3", "C4", "C5", "C6", "C7", "Y",
            "D0", "D1", "D2", "D3", "D4", "D5", "D6", "Z", "T0", "T1", "T2", "T3", "T4", "T5", "T6", "T7", "T8", "T9" };
        var b = a.Where((_, i) => i != 5 && i != 14 && i != 22).ToArray();
        var diff = UnifiedDiff.Text("f", string.Join("\n", a), string.Join("\n", b));
        Assert.AreEqual(3, diff.Split('\n').Count(l => l.StartsWith("@@")),
            "gap 8 must split: Math.Max instead of Math.Min lets the window swallow everything to EOF");
        Assert.AreEqual(3, CountPrefix(diff, '-'));
        Assert.AreEqual(0, CountPrefix(diff, '+'));
    }

    [TestMethod]
    public void Text_SharedLineInMiddle_PinsInsertBeforeDeleteWalk()
        => Assert.AreEqual(
            "--- a/f\n+++ b/f\n@@ -1,2 +1,2 @@\n+Q\n A\n-X\n",
            UnifiedDiff.Text("f", "A\nX", "Q\nA"),
            "inserting the shared line requires dp[0][j]: skipping the i==0 dp row reads it as 0 and deletes instead");

    [TestMethod]
    public void Text_LcsValueIsMaxOfSuccessors_NotMin()
        => Assert.AreEqual(
            "--- a/f\n+++ b/f\n@@ -1,3 +1,4 @@\n+Z\n+W\n P\n Z\n-T1\n",
            UnifiedDiff.Text("f", "P\nZ\nT1", "Z\nW\nP\nZ"),
            "the walk trusts dp: with Min the anchor LCS=2 collapses to 1 and P is deleted before the insert");

    [TestMethod]
    public void Text_KeptMiddleLineAppearsAsContext_NotDropped()
        => Assert.AreEqual(
            "--- a/f\n+++ b/f\n@@ -1,3 +1,1 @@\n-X\n A\n-Y\n",
            UnifiedDiff.Text("f", "X\nA\nY", "A"),
            "the match branch must record the kept line (context ' A'), not only advance both cursors");
}
