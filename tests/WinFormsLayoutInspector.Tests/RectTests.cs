using Microsoft.VisualStudio.TestTools.UnitTesting;
using WinFormsLayoutInspector;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// Unit tests for Rect struct (bounding rectangle operations).
/// Pure value type — no UI dependencies.
/// </summary>
[TestClass]
public class RectTests
{
    [TestMethod]
    public void Rect_Constructor_SetsValues()
    {
        var rect = new Rect(10, 20, 100, 200);
        Assert.AreEqual(10, rect.X);
        Assert.AreEqual(20, rect.Y);
        Assert.AreEqual(100, rect.Width);
        Assert.AreEqual(200, rect.Height);
    }

    [TestMethod]
    public void Rect_IsEmpty_WidthZero_ReturnsTrue()
    {
        var rect = new Rect(0, 0, 0, 100);
        Assert.IsTrue(rect.IsEmpty);
    }

    [TestMethod]
    public void Rect_IsEmpty_HeightZero_ReturnsTrue()
    {
        var rect = new Rect(0, 0, 100, 0);
        Assert.IsTrue(rect.IsEmpty);
    }

    [TestMethod]
    public void Rect_IsEmpty_WidthNegative_ReturnsTrue()
    {
        var rect = new Rect(0, 0, -10, 100);
        Assert.IsTrue(rect.IsEmpty);
    }

    [TestMethod]
    public void Rect_IsEmpty_HeightNegative_ReturnsTrue()
    {
        var rect = new Rect(0, 0, 100, -10);
        Assert.IsTrue(rect.IsEmpty);
    }

    [TestMethod]
    public void Rect_IsEmpty_NormalRect_ReturnsFalse()
    {
        var rect = new Rect(0, 0, 100, 100);
        Assert.IsFalse(rect.IsEmpty);
    }

    [TestMethod]
    public void Rect_GetArea_ReturnsExpected()
    {
        var rect = new Rect(0, 0, 10, 20);
        Assert.AreEqual(200, rect.GetArea());
    }

    [TestMethod]
    public void Rect_GetArea_ZeroWidth_ReturnsZero()
    {
        var rect = new Rect(0, 0, 0, 100);
        Assert.AreEqual(0, rect.GetArea());
    }

    [TestMethod]
    public void Rect_Contains_PointInside_ReturnsTrue()
    {
        var rect = new Rect(10, 20, 100, 100);
        Assert.IsTrue(rect.Contains(50, 60));
    }

    [TestMethod]
    public void Rect_Contains_PointOnLeftEdge_ReturnsTrue()
    {
        var rect = new Rect(10, 20, 100, 100);
        Assert.IsTrue(rect.Contains(10, 60));
    }

    [TestMethod]
    public void Rect_Contains_PointOnTopEdge_ReturnsTrue()
    {
        var rect = new Rect(10, 20, 100, 100);
        Assert.IsTrue(rect.Contains(50, 20));
    }

    [TestMethod]
    public void Rect_Contains_PointOnRightEdge_ReturnsFalse()
    {
        // Right edge is exclusive: x < X + Width
        var rect = new Rect(10, 20, 100, 100);
        Assert.IsFalse(rect.Contains(110, 60));
    }

    [TestMethod]
    public void Rect_Contains_PointOnBottomEdge_ReturnsFalse()
    {
        // Bottom edge is exclusive: y < Y + Height
        var rect = new Rect(10, 20, 100, 100);
        Assert.IsFalse(rect.Contains(50, 120));
    }

    [TestMethod]
    public void Rect_Contains_PointOutside_ReturnsFalse()
    {
        var rect = new Rect(10, 20, 100, 100);
        Assert.IsFalse(rect.Contains(5, 5));
        Assert.IsFalse(rect.Contains(200, 200));
        Assert.IsFalse(rect.Contains(-10, -10));
    }

    [TestMethod]
    public void Rect_Overlaps_Yes_ReturnsTrue()
    {
        var a = new Rect(0, 0, 100, 100);
        var b = new Rect(50, 50, 100, 100);
        Assert.IsTrue(a.Overlaps(b));
    }

    [TestMethod]
    public void Rect_Overlaps_AdiacentButNotOverlapping_ReturnsFalse()
    {
        var a = new Rect(0, 0, 100, 100);
        var b = new Rect(100, 0, 100, 100);
        Assert.IsFalse(a.Overlaps(b));
    }

    [TestMethod]
    public void Rect_Overlaps_AdiacentVertically_ReturnsFalse()
    {
        var a = new Rect(0, 0, 100, 100);
        var b = new Rect(0, 100, 100, 100);
        Assert.IsFalse(a.Overlaps(b));
    }

    [TestMethod]
    public void Rect_Overlaps_Contained_ReturnsTrue()
    {
        var a = new Rect(0, 0, 200, 200);
        var b = new Rect(50, 50, 50, 50);
        Assert.IsTrue(a.Overlaps(b));
    }

    [TestMethod]
    public void Rect_Overlaps_SameRect_ReturnsTrue()
    {
        var rect = new Rect(10, 20, 100, 100);
        Assert.IsTrue(rect.Overlaps(rect));
    }

    [TestMethod]
    public void Rect_Intersection_Overlapping_ReturnsOverlap()
    {
        var a = new Rect(0, 0, 100, 100);
        var b = new Rect(50, 50, 100, 100);
        var intersection = a.Intersection(b);
        Assert.AreEqual(50, intersection.X);
        Assert.AreEqual(50, intersection.Y);
        Assert.AreEqual(50, intersection.Width);
        Assert.AreEqual(50, intersection.Height);
    }

    [TestMethod]
    public void Rect_Intersection_NoOverlap_ReturnsEmpty()
    {
        var a = new Rect(0, 0, 100, 100);
        var b = new Rect(100, 0, 100, 100);
        var intersection = a.Intersection(b);
        Assert.IsTrue(intersection.IsEmpty);
    }

    [TestMethod]
    public void Rect_Intersection_FullContainment_ReturnsSmaller()
    {
        var a = new Rect(0, 0, 200, 200);
        var b = new Rect(50, 50, 100, 100);
        var intersection = a.Intersection(b);
        Assert.AreEqual(50, intersection.X);
        Assert.AreEqual(50, intersection.Y);
        Assert.AreEqual(100, intersection.Width);
        Assert.AreEqual(100, intersection.Height);
    }

    [TestMethod]
    public void Rect_Union_Touching_ReturnsCombined()
    {
        var a = new Rect(0, 0, 100, 100);
        var b = new Rect(100, 0, 100, 100);
        var union = a.Union(b);
        Assert.AreEqual(0, union.X);
        Assert.AreEqual(0, union.Y);
        Assert.AreEqual(200, union.Width);
        Assert.AreEqual(100, union.Height);
    }

    [TestMethod]
    public void Rect_Union_Overlapping_ReturnsBoundedRect()
    {
        var a = new Rect(0, 0, 100, 100);
        var b = new Rect(50, 50, 100, 100);
        var union = a.Union(b);
        Assert.AreEqual(0, union.X);
        Assert.AreEqual(0, union.Y);
        Assert.AreEqual(150, union.Width);
        Assert.AreEqual(150, union.Height);
    }

    [TestMethod]
    public void Rect_Union_Contained_ReturnsLarger()
    {
        var a = new Rect(0, 0, 200, 200);
        var b = new Rect(50, 50, 100, 100);
        var union = a.Union(b);
        Assert.AreEqual(0, union.X);
        Assert.AreEqual(0, union.Y);
        Assert.AreEqual(200, union.Width);
        Assert.AreEqual(200, union.Height);
    }

    [TestMethod]
    public void Rect_Union_SameRect_ReturnsSame()
    {
        var rect = new Rect(10, 20, 100, 100);
        var union = rect.Union(rect);
        Assert.AreEqual(rect, union);
    }

    [TestMethod]
    public void Rect_ToString_ReturnsExpectedFormat()
    {
        var rect = new Rect(10, 20, 100, 200);
        var str = rect.ToString();
        Assert.AreEqual("Rect(10,20,100x200)", str);
    }

    [TestMethod]
    public void Rect_ToString_ZeroDimensions()
    {
        var rect = new Rect(0, 0, 0, 0);
        var str = rect.ToString();
        Assert.AreEqual("Rect(0,0,0x0)", str);
    }

    [TestMethod]
    public void Rect_Equality_SameValues()
    {
        var a = new Rect(10, 20, 100, 200);
        var b = new Rect(10, 20, 100, 200);
        Assert.AreEqual(a, b);
    }

    [TestMethod]
    public void Rect_DifferentValues()
    {
        var a = new Rect(10, 20, 100, 200);
        var b = new Rect(10, 20, 100, 199);
        Assert.AreNotEqual(a, b);
    }

    [TestMethod]
    public void Rect_NegativeCoordinates()
    {
        var rect = new Rect(-10, -20, 100, 100);
        Assert.AreEqual(-10, rect.X);
        Assert.AreEqual(-20, rect.Y);
        Assert.IsFalse(rect.IsEmpty);
    }

    [TestMethod]
    public void Rect_Contains_AllCorners()
    {
        var rect = new Rect(10, 10, 100, 100);
        // Top-left (inclusive)
        Assert.IsTrue(rect.Contains(10, 10));
        // Top-right (exclusive on right)
        Assert.IsFalse(rect.Contains(110, 10));
        // Bottom-left (exclusive on bottom)
        Assert.IsFalse(rect.Contains(10, 110));
        // Bottom-right (exclusive on both)
        Assert.IsFalse(rect.Contains(110, 110));
    }

    [TestMethod]
    public void Rect_GetArea_LargeDimensions()
    {
        var rect = new Rect(0, 0, 1000, 1000);
        Assert.AreEqual(1_000_000, rect.GetArea());
    }
}
