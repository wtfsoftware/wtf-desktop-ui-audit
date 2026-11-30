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
}
