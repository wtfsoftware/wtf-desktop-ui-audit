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
}
