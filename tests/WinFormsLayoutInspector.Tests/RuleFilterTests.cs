using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.IO;
using System.Linq;
using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// Unit tests for RuleFilter — glob patterns, exact match optimization, include/exclude combos.
/// </summary>
[TestClass]
public class RuleFilterTests
{
    #region No Filter

    [TestMethod]
    public void IsIncluded_NoFilter_AllPass()
    {
        var filter = new RuleFilter();
        Assert.IsTrue(filter.IsIncluded("L001"));
        Assert.IsTrue(filter.IsIncluded("A11y001"));
        Assert.IsTrue(filter.IsIncluded("PERF001"));
        Assert.IsTrue(filter.IsIncluded("VIS001"));
    }

    [TestMethod]
    public void IsIncluded_NullBothPatterns_AllPass()
    {
        var filter = new RuleFilter(includePattern: null, excludePattern: null);
        Assert.IsTrue(filter.IsIncluded("anything"));
    }

    #endregion

    #region Exact Include

    [TestMethod]
    public void IsIncluded_ExactInclude_SingleMatch()
    {
        var filter = new RuleFilter("L001");
        Assert.IsTrue(filter.IsIncluded("L001"));
        Assert.IsFalse(filter.IsIncluded("L002"));
        Assert.IsFalse(filter.IsIncluded("A11y001"));
    }

    [TestMethod]
    public void IsIncluded_ExactInclude_MultipleIds()
    {
        var filter = new RuleFilter(new[] { "L001", "L002", "A11y001" });
        Assert.IsTrue(filter.IsIncluded("L001"));
        Assert.IsTrue(filter.IsIncluded("L002"));
        Assert.IsTrue(filter.IsIncluded("A11y001"));
        Assert.IsFalse(filter.IsIncluded("L003"));
        Assert.IsFalse(filter.IsIncluded("PERF001"));
    }

    [TestMethod]
    public void IsIncluded_ExactInclude_IsCaseInsensitive()
    {
        var filter = new RuleFilter(new[] { "L001" });
        Assert.IsTrue(filter.IsIncluded("l001"));
        Assert.IsTrue(filter.IsIncluded("L001"));
        Assert.IsTrue(filter.IsIncluded("L001"));
    }

    #endregion

    #region Glob Include

    [TestMethod]
    public void IsIncluded_GlobInclude_Asterisk_MatchesPrefix()
    {
        var filter = new RuleFilter(includePattern: "L*");
        Assert.IsTrue(filter.IsIncluded("L001"));
        Assert.IsTrue(filter.IsIncluded("L002"));
        Assert.IsTrue(filter.IsIncluded("L999"));
        Assert.IsFalse(filter.IsIncluded("A11y001"));
        Assert.IsFalse(filter.IsIncluded("PERF001"));
    }

    [TestMethod]
    public void IsIncluded_GlobInclude_Asterisk_MatchesSuffix()
    {
        var filter = new RuleFilter(includePattern: "*Form");
        Assert.IsFalse(filter.IsIncluded("L001"));
        Assert.IsTrue(filter.IsIncluded("MyForm"));
    }

    [TestMethod]
    public void IsIncluded_GlobInclude_Asterisk_MatchesMiddle()
    {
        var filter = new RuleFilter(includePattern: "A11y00*");
        Assert.IsTrue(filter.IsIncluded("A11y001"));
        Assert.IsTrue(filter.IsIncluded("A11y002"));
        Assert.IsFalse(filter.IsIncluded("L001"));
    }

    [TestMethod]
    public void IsIncluded_GlobInclude_Asterisk_MatchesEverything()
    {
        var filter = new RuleFilter(includePattern: "*");
        Assert.IsTrue(filter.IsIncluded("L001"));
        Assert.IsTrue(filter.IsIncluded("A11y001"));
        Assert.IsTrue(filter.IsIncluded("PERF001"));
        Assert.IsTrue(filter.IsIncluded("VIS001"));
    }

    [TestMethod]
    public void IsIncluded_GlobInclude_QuestionWildcard_SingleChar()
    {
        var filter = new RuleFilter(includePattern: "A11y?");
        Assert.IsTrue(filter.IsIncluded("A11y0"));
        Assert.IsTrue(filter.IsIncluded("A11y1"));
        Assert.IsTrue(filter.IsIncluded("A11y9"));
        Assert.IsFalse(filter.IsIncluded("A11y00"));
        Assert.IsFalse(filter.IsIncluded("A11y001"));
        Assert.IsFalse(filter.IsIncluded("A11y"));
    }

    [TestMethod]
    public void IsIncluded_GlobInclude_QuestionWildcard_MultiChar()
    {
        var filter = new RuleFilter(includePattern: "L00?");
        Assert.IsTrue(filter.IsIncluded("L001"));
        Assert.IsTrue(filter.IsIncluded("L009"));
        Assert.IsFalse(filter.IsIncluded("L0012"));
        Assert.IsFalse(filter.IsIncluded("L01"));
    }

    #endregion

    #region Glob Exclude

    [TestMethod]
    public void IsIncluded_GlobExclude_ExcludesMatched()
    {
        var filter = new RuleFilter(includePattern: "L*", excludePattern: "L006");
        Assert.IsTrue(filter.IsIncluded("L001"));
        Assert.IsTrue(filter.IsIncluded("L002"));
        Assert.IsFalse(filter.IsIncluded("L006"));
        Assert.IsTrue(filter.IsIncluded("L007"));
    }

    [TestMethod]
    public void IsIncluded_GlobExclude_CharClass()
    {
        var filter = new RuleFilter(includePattern: "L*", excludePattern: "L00[67]");
        // Glob patterns treat [ and ] as literal characters, not regex char classes
        Assert.IsTrue(filter.IsIncluded("L001"));
        Assert.IsTrue(filter.IsIncluded("L005"));
        Assert.IsTrue(filter.IsIncluded("L006"));
        Assert.IsTrue(filter.IsIncluded("L007"));
        Assert.IsFalse(filter.IsIncluded("L00[67]"));
        Assert.IsTrue(filter.IsIncluded("L008"));
    }

    [TestMethod]
    public void IsIncluded_GlobExclude_Asterisk()
    {
        var filter = new RuleFilter(includePattern: "L*", excludePattern: "L00*");
        Assert.IsFalse(filter.IsIncluded("L001"));
        Assert.IsFalse(filter.IsIncluded("L0001"));
        Assert.IsTrue(filter.IsIncluded("L01"));
    }

    #endregion

    #region Include + Exclude Combined

    [TestMethod]
    public void IsIncluded_IncludeAndExclude_ExactExcludeWinsOverGlobInclude()
    {
        var filter = new RuleFilter(includePattern: "L*", excludePattern: "L001");
        Assert.IsFalse(filter.IsIncluded("L001"));
        Assert.IsTrue(filter.IsIncluded("L002"));
    }

    [TestMethod]
    public void IsIncluded_IncludeAndExclude_NoInclude_AllExceptExcluded()
    {
        var filter = new RuleFilter(excludePattern: "L006");
        Assert.IsTrue(filter.IsIncluded("L001"));
        Assert.IsTrue(filter.IsIncluded("A11y001"));
        Assert.IsFalse(filter.IsIncluded("L006"));
        Assert.IsTrue(filter.IsIncluded("PERF001"));
    }

    [TestMethod]
    public void IsIncluded_GlobIncludeWithCharWildcardAndExclude()
    {
        var filter = new RuleFilter(includePattern: "A11y0?", excludePattern: "A11y03");
        Assert.IsTrue(filter.IsIncluded("A11y01"));
        Assert.IsTrue(filter.IsIncluded("A11y09"));
        Assert.IsFalse(filter.IsIncluded("A11y03"));
        Assert.IsFalse(filter.IsIncluded("A11y003"));
    }

    #endregion

    #region Case Insensitivity

    [TestMethod]
    public void IsIncluded_GlobPattern_IsCaseInsensitive()
    {
        var filter = new RuleFilter(includePattern: "l*");
        Assert.IsTrue(filter.IsIncluded("L001"));
        Assert.IsTrue(filter.IsIncluded("l001"));
    }

    [TestMethod]
    public void IsIncluded_GlobExclude_IsCaseInsensitive()
    {
        var filter = new RuleFilter(excludePattern: "l006");
        Assert.IsFalse(filter.IsIncluded("L006"));
        Assert.IsFalse(filter.IsIncluded("l006"));
    }

    #endregion

    #region Edge Cases

    [TestMethod]
    public void IsIncluded_EmptyStringRuleId_ExactIncludeNoMatch()
    {
        var filter = new RuleFilter("L001");
        Assert.IsFalse(filter.IsIncluded(""));
    }

    [TestMethod]
    public void IsIncluded_SpecialCharacters_InRuleId()
    {
        var filter = new RuleFilter("L*");
        Assert.IsTrue(filter.IsIncluded("L-001"));
        Assert.IsTrue(filter.IsIncluded("L_001"));
    }

    [TestMethod]
    public void IsIncluded_VeryLongRuleId()
    {
        var filter = new RuleFilter("PERF*");
        Assert.IsTrue(filter.IsIncluded("PERF001"));
        Assert.IsTrue(filter.IsIncluded("PERF999"));
        Assert.IsTrue(filter.IsIncluded("PERFORMANCE001"));
    }

    #endregion
}
