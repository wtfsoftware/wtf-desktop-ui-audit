using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Linq;
using WinFormsLayoutInspector.Snapshot;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// SnapshotTester: Tests for capturing, comparing, and updating visual baselines.
/// </summary>
[TestClass]
public class SnapshotTesterTests
{
    private static string _testDir = string.Empty;

    [ClassInitialize]
    public static void ClassInitialize(TestContext context)
    {
        _testDir = Path.Combine(Path.GetTempPath(), $"SnapTest_{Guid.NewGuid():N}");
    }

    [ClassCleanup]
    public static void ClassCleanup()
    {
        if (Directory.Exists(_testDir))
            Directory.Delete(_testDir, true);
    }

    private string GetTempSubdir(string name)
    {
        var dir = Path.Combine(_testDir, name);
        Directory.CreateDirectory(dir);
        return dir;
    }

    [TestMethod]
    public void CaptureBaseline_CreatesDirectoryAndFile()
    {
        var imageBytes = TestImageHelper.WhiteCanvas(100, 100);
        var dir = GetTempSubdir("baseline_root");

        var (baselinePath, returnedBytes) = SnapshotTester.CaptureBaseline(imageBytes, "MyForm", dir);

        Assert.IsTrue(File.Exists(baselinePath));
        Assert.IsTrue(baselinePath.EndsWith("MyForm.png"));
        Assert.AreEqual(imageBytes.Length, returnedBytes.Length);
        CollectionAssert.AreEqual(imageBytes, returnedBytes);

        var expectedDir = Path.Combine(dir, ".winformslint", "baselines");
        Assert.IsTrue(Directory.Exists(expectedDir));
    }

    [TestMethod]
    public void CaptureBaseline_SanitizesFormName()
    {
        var imageBytes = TestImageHelper.WhiteCanvas(50, 50);
        var dir = GetTempSubdir("sanitize_root");

        var (baselinePath, _) = SnapshotTester.CaptureBaseline(imageBytes, "Form With Spaces & Special!", dir);

        Assert.IsTrue(baselinePath.Contains("FormWithSpacesSpecial"));
        Assert.IsTrue(baselinePath.EndsWith(".png"));
    }

    [TestMethod]
    public void Compare_IdenticalImages_Passes()
    {
        var imageBytes = TestImageHelper.WhiteCanvas(50, 50);

        var comparison = SnapshotTester.Compare("Form1", imageBytes, imageBytes);

        Assert.IsTrue(comparison.Passed);
        Assert.AreEqual("Form1", comparison.FormName);
        Assert.IsNull(comparison.MismatchReason);
    }

    [TestMethod]
    public void Compare_SlightlyDifferentImages_Fails()
    {
        var whiteImage = TestImageHelper.WhiteCanvas(50, 50);
        var slightlyDiff = TestImageHelper.SlightlyDifferentWhite(50, 50, 5);

        var comparison = SnapshotTester.Compare("Form1", whiteImage, slightlyDiff);

        Assert.IsFalse(comparison.Passed);
        Assert.IsTrue(comparison.MismatchReason!.Contains("Pixel diff"));
        Assert.IsNotNull(comparison.DiffBytes);
        Assert.IsTrue(comparison.DiffBytes!.Length > 0);
        Assert.IsNotNull(comparison.DiffPath);
        Assert.IsTrue(File.Exists(comparison.DiffPath));
    }

    [TestMethod]
    public void Compare_SizeMismatch_ReturnsSizeMismatch()
    {
        var small = TestImageHelper.WhiteCanvas(50, 50);
        var large = TestImageHelper.WhiteCanvas(100, 100);

        var comparison = SnapshotTester.Compare("Form1", small, large);

        Assert.IsFalse(comparison.Passed);
        Assert.AreEqual("Size mismatch", comparison.MismatchReason);
        Assert.IsNotNull(comparison.BaselineSize);
        Assert.IsNotNull(comparison.CurrentSize);
        Assert.IsTrue(comparison.BaselineSize!.Contains("50x50"));
        Assert.IsTrue(comparison.CurrentSize!.Contains("100x100"));
    }

    [TestMethod]
    public void Compare_DifferentImages_FailsCorrectly()
    {
        var white = TestImageHelper.WhiteCanvas(100, 100);
        var black = TestImageHelper.BlackCanvas(100, 100);

        var comparison = SnapshotTester.Compare("Form1", white, black);

        Assert.IsFalse(comparison.Passed);
        Assert.IsTrue(comparison.MismatchReason!.Contains("Pixel diff"));
        Assert.IsTrue(comparison.MismatchReason.Contains("10000/10000"));
        Assert.IsNotNull(comparison.DiffBytes);
    }

    [TestMethod]
    public void Compare_ToleranceZero_MostlySame_Fails()
    {
        var baseImage = TestImageHelper.WhiteCanvas(100, 100);
        var almostSame = TestImageHelper.SlightlyDifferentWhite(100, 100, 1);

        var comparison = SnapshotTester.Compare("Form1", baseImage, almostSame, tolerance: 0.0);

        Assert.IsFalse(comparison.Passed);
    }

    [TestMethod]
    public void Compare_MinorDifferenceWithinTolerance_Passes()
    {
        var white = TestImageHelper.WhiteCanvas(100, 100);
        var almostSame = TestImageHelper.SlightlyDifferentWhite(100, 100, 2);

        var comparison = SnapshotTester.Compare("Form1", white, almostSame, tolerance: 0.1);

        Assert.IsTrue(comparison.Passed);
    }

    [TestMethod]
    public void UpdateBaseline_DelegatesToCaptureBaseline()
    {
        var imageBytes = TestImageHelper.WhiteCanvas(50, 50);
        var dir = GetTempSubdir("update_root");

        var path = SnapshotTester.UpdateBaseline(imageBytes, "MyForm", dir);

        Assert.IsTrue(File.Exists(path));
        Assert.IsTrue(path.EndsWith("MyForm.png"));
    }

    [TestMethod]
    public void HasBaseline_Found_ReturnsTrue()
    {
        var dir = GetTempSubdir("has_baseline_root");
        var imageBytes = TestImageHelper.WhiteCanvas(50, 50);
        SnapshotTester.CaptureBaseline(imageBytes, "ExistingForm", dir);

        Assert.IsTrue(SnapshotTester.HasBaseline("ExistingForm", dir));
    }

    [TestMethod]
    public void HasBaseline_NotFound_ReturnsFalse()
    {
        var dir = GetTempSubdir("has_baseline_root2");
        SnapshotTester.CaptureBaseline(TestImageHelper.WhiteCanvas(50, 50), "ExistingForm", dir);

        Assert.IsFalse(SnapshotTester.HasBaseline("MissingForm", dir));
    }

    [TestMethod]
    public void HasBaseline_NoBaselinesDirectory_ReturnsFalse()
    {
        var dir = GetTempSubdir("has_baseline_root3");

        Assert.IsFalse(SnapshotTester.HasBaseline("AnyForm", dir));
    }

    [TestMethod]
    public void ListBaselines_NoBaselines_ReturnsEmpty()
    {
        var dir = GetTempSubdir("list_root");

        var baselines = SnapshotTester.ListBaselines(dir);

        CollectionAssert.AreEqual(Array.Empty<string>(), baselines);
    }

    [TestMethod]
    public void ListBaselines_WithBaselines_ReturnsNames()
    {
        var dir = GetTempSubdir("list_root2");
        var imageBytes = TestImageHelper.WhiteCanvas(50, 50);
        SnapshotTester.CaptureBaseline(imageBytes, "FormA", dir);
        SnapshotTester.CaptureBaseline(imageBytes, "FormB", dir);

        var baselines = SnapshotTester.ListBaselines(dir);

        Assert.AreEqual(2, baselines.Count);
        Assert.IsTrue(baselines.Contains("FormA"));
        Assert.IsTrue(baselines.Contains("FormB"));
    }

    [TestMethod]
    public void ListBaselines_SkipsNonPngFiles()
    {
        var dir = GetTempSubdir("list_root3");
        var baselinesDir = Path.Combine(dir, ".winformslint", "baselines");
        Directory.CreateDirectory(baselinesDir);

        File.WriteAllText(Path.Combine(baselinesDir, "FormA.png"), "png");
        File.WriteAllText(Path.Combine(baselinesDir, "FormB.txt"), "txt");

        var baselines = SnapshotTester.ListBaselines(dir);

        Assert.AreEqual(1, baselines.Count);
        Assert.AreEqual("FormA", baselines[0]);
    }

    [TestMethod]
    public void Compare_WithCustomTolerance_HighTolerance_AllowsDifference()
    {
        var white = TestImageHelper.WhiteCanvas(100, 100);
        var noisy = TestImageHelper.NoisyWhite(100, 100, 30);

        var comparison = SnapshotTester.Compare("Form1", white, noisy, tolerance: 0.5);

        Assert.IsTrue(comparison.Passed);
    }

    [TestMethod]
    public void Compare_DiffFileSavedInDiffsDirectory()
    {
        var white = TestImageHelper.WhiteCanvas(100, 100);
        var black = TestImageHelper.BlackCanvas(100, 100);

        var comparison = SnapshotTester.Compare("Form1", white, black, tolerance: 0.0);

        Assert.IsFalse(comparison.Passed);
        Assert.IsNotNull(comparison.DiffPath);
        Assert.IsTrue(comparison.DiffPath.Contains("diffs"));
        Assert.IsTrue(comparison.DiffPath.EndsWith(".png"));
        Assert.IsTrue(File.Exists(comparison.DiffPath));
    }

    [TestMethod]
    public void SnapshotComparison_DefaultValues()
    {
        var whiteImage = TestImageHelper.WhiteCanvas(50, 50);

        var comparison = SnapshotTester.Compare("TestForm", whiteImage, whiteImage);

        Assert.AreEqual("TestForm", comparison.FormName);
        Assert.IsTrue(comparison.Passed);
        Assert.IsNull(comparison.MismatchReason);
        Assert.IsNull(comparison.BaselineSize);
        Assert.IsNull(comparison.CurrentSize);
        Assert.IsNull(comparison.DiffPath);
        Assert.IsNull(comparison.DiffBytes);
    }

    [TestMethod]
    public void CaptureBaseline_DoesNotThrowWithLargeImage()
    {
        var imageBytes = TestImageHelper.WhiteCanvas(500, 500);
        var dir = GetTempSubdir("large_root");

        var (baselinePath, _) = SnapshotTester.CaptureBaseline(imageBytes, "LargeForm", dir);

        Assert.IsTrue(File.Exists(baselinePath));
        Assert.IsTrue(File.Exists(baselinePath));
    }

    [TestMethod]
    public void Compare_PassResultHasNoMismatchReason()
    {
        var imageBytes = TestImageHelper.WhiteCanvas(50, 50);

        var comparison = SnapshotTester.Compare("Form1", imageBytes, imageBytes);

        Assert.IsTrue(comparison.Passed);
        Assert.IsNull(comparison.MismatchReason);
    }
}
