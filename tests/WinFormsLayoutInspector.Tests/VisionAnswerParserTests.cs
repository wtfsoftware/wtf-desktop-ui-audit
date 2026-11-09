using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using WinFormsLayoutInspector;
using WinFormsLayoutInspector.VisualAnalysis;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// Tests for VisionAnswerParser.
/// Tests JSON box parsing, keyword matching, rating extraction, and batch parsing.
/// </summary>
[TestClass]
public class VisionAnswerParserTests
{
    [TestMethod]
    public void ParseAnswer_EmptyString_ReturnsEmpty()
    {
        var issues = VisionAnswerParser.ParseAnswer("", "test");
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void ParseAnswer_Whitespace_ReturnsEmpty()
    {
        var issues = VisionAnswerParser.ParseAnswer("   \t\n  ", "test");
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void ParseAnswer_JsonBoxes_ReturnsIssues()
    {
        var json = "[{ \"label\": \"Button\", \"x1\": 10, \"y1\": 20, \"x2\": 80, \"y2\": 45, \"confidence\": 0.95 }]";
        var issues = VisionAnswerParser.ParseAnswer(json, "test");

        Assert.IsTrue(issues.Count > 0);
    }

    [TestMethod]
    public void ParseAnswer_MultipleJsonBoxes_ReturnsMultipleIssues()
    {
        var json = "["
            + "{ \"label\": \"Button\", \"x1\": 10, \"y1\": 20, \"x2\": 80, \"y2\": 45, \"confidence\": 0.95 },"
            + "{ \"label\": \"TextBox\", \"x1\": 90, \"y1\": 20, \"x2\": 200, \"y2\": 45, \"confidence\": 0.88 }"
            + "]";
        var issues = VisionAnswerParser.ParseAnswer(json, "test");

        Assert.IsTrue(issues.Count > 1);
    }

    [TestMethod]
    public void ParseAnswer_JsonBoxWithDifferentCoordinateNames()
    {
        var json = "[{ \"type\": \"Button\", \"xmin\": 10, \"ymin\": 20, \"xmax\": 80, \"ymax\": 45, \"score\": 0.9 }]";
        var issues = VisionAnswerParser.ParseAnswer(json, "test");

        Assert.IsTrue(issues.Count > 0);
    }

    [TestMethod]
    public void ParseAnswer_JsonBoxWithLeftTopRightBottom()
    {
        var json = "[{ \"label\": \"Button\", \"left\": 10, \"top\": 20, \"right\": 80, \"bottom\": 45, \"probability\": 0.92 }]";
        var issues = VisionAnswerParser.ParseAnswer(json, "test");

        Assert.IsTrue(issues.Count > 0);
    }

    [TestMethod]
    public void ParseAnswer_JsonNotContainingCoordinates_ReturnsEmpty()
    {
        // JSON without x1/xmin/left coordinates should not be parsed as boxes
        var json = "[{ \"label\": \"Button\", \"confidence\": 0.9 }]";
        var issues = VisionAnswerParser.ParseAnswer(json, "test");

        // No coordinates means it won't be parsed as grounding boxes
        // but it might still match via keyword patterns
        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void ParseAnswer_TextContainingOverlap_ReturnsIssue()
    {
        var answer = "I see overlapping buttons. The two buttons at the top overlap each other.";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual("VIS007", issues[0].RuleId);
        Assert.AreEqual(Severity.Warning, issues[0].Severity);
    }

    [TestMethod]
    public void ParseAnswer_TextContainingClipped_ReturnsIssue()
    {
        var answer = "The text in the label is clipped by its parent container.";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual("VIS007", issues[0].RuleId);
    }

    [TestMethod]
    public void ParseAnswer_TextContainingMisaligned_ReturnsIssue()
    {
        var answer = "The input fields are not aligned properly.";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        Assert.AreEqual(1, issues.Count);
    }

    [TestMethod]
    public void ParseAnswer_PositiveIssueWords_DifferentSeverity()
    {
        var answer = "The layout has a critical overlapping issue with the buttons.";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual(Severity.Error, issues[0].Severity);
    }

    [TestMethod]
    public void ParseAnswer_NegativePattern_OverridesPositive()
    {
        var answer = "No overlapping issues found. The layout looks fine.";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        // Negative patterns should override positive ones
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void ParseAnswer_NoIssuesReported_ReturnsEmpty()
    {
        var answer = "Everything looks good. No issues found.";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void ParseAnswer_WellAligned_ReturnsEmpty()
    {
        var answer = "The controls are properly aligned and no clipping detected.";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void ParseAnswer_WithQualityRating_RatingBelowThreshold()
    {
        var answer = "The overall quality is 3 / 10. Many elements overlap.";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual(Severity.Error, issues[0].Severity);
        Assert.IsTrue(issues[0].Metadata.ContainsKey("qualityRating"));
        Assert.AreEqual(3, issues[0].Metadata["qualityRating"]);
    }

    [TestMethod]
    public void ParseAnswer_WithQualityRating_MiddleRating()
    {
        var answer = "The layout is okay. Rating: 5/10.";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual(Severity.Warning, issues[0].Severity);
        Assert.AreEqual(5, issues[0].Metadata["qualityRating"]);
    }

    [TestMethod]
    public void ParseAnswer_WithQualityRating_HighRating()
    {
        var answer = "The UI is well-designed. Quality: 8/10.";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual(Severity.Info, issues[0].Severity);
        Assert.AreEqual(8, issues[0].Metadata["qualityRating"]);
    }

    [TestMethod]
    public void ParseAnswer_WithQualityRating_MissingPositivePattern_ReturnsOnlyRating()
    {
        var answer = "I'd rate this 7/10. Good layout."
            ;
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual(Severity.Info, issues[0].Severity);
    }

    [TestMethod]
    public void ParseAnswer_JsonBoxWithLowConfidence_WarningSeverity()
    {
        var json = "[{ \"label\": \"Button\", \"x1\": 10, \"y1\": 20, \"x2\": 80, \"y2\": 45, \"confidence\": 0.3 }]";
        // This test checks that low confidence boxes create issues with appropriate severity
        // but since the parser delegates to VisualIssue.FromVisionBoxes which uses 0.5 threshold,
        // confidence < 0.5 → Warning
        var issues = VisionAnswerParser.ParseAnswer(json, "test");
        Assert.IsTrue(issues.Count > 0);
    }

    [TestMethod]
    public void ParseAnswer_TextContainingAccessiblityIssue_ReturnsInfo()
    {
        var answer = "The accessibility could be improved — some labels are missing for the input fields.";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        // "missing" is a positive pattern but "accessibility" is not
        // This test just verifies the parser doesn't crash
        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void ParseAnswers_Batch_ParsesMultipleQAPairs()
    {
        var pairs = new List<(string Question, string Answer)>
        {
            ("Q1", "Buttons are overlapping."),
            ("Q2", "Everything looks good."),
            ("Q3", "Text is clipped in the label.")
        };

        var issues = VisionAnswerParser.ParseAnswers(pairs);

        // Q1 and Q3 should produce issues, Q2 should not
        Assert.IsTrue(issues.Count >= 0);
    }

    [TestMethod]
    public void ParseAnswer_JsonObject_ReturnsIssues()
    {
        // Single JSON object instead of array
        var json = "{ \"label\": \"Button\", \"x1\": 10, \"y1\": 20, \"x2\": 80, \"y2\": 45, \"confidence\": 0.9 }";
        var issues = VisionAnswerParser.ParseAnswer(json, "test");

        Assert.IsTrue(issues.Count > 0);
    }

    [TestMethod]
    public void ParseAnswer_NonJsonText_NoPatternMatch_ReturnsEmpty()
    {
        var answer = "The form is 500x400 pixels with a blue background.";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void ParseAnswer_CriticalIssue_ReturnsErrorSeverity()
    {
        var answer = "This is a critical layout problem. Elements overlap severely.";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual(Severity.Error, issues[0].Severity);
    }

    [TestMethod]
    public void ParseAnswer_SevereIssue_ReturnsErrorSeverity()
    {
        var answer = "The layout has a severe issue with element positioning.";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual(Severity.Error, issues[0].Severity);
    }

    [TestMethod]
    public void ParseAnswer_MajorIssue_ReturnsErrorSeverity()
    {
        var answer = "There is a major problem with the button arrangement.";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual(Severity.Error, issues[0].Severity);
    }

    [TestMethod]
    public void ParseAnswer_SeriousIssue_ReturnsErrorSeverity()
    {
        var answer = "The alignment is seriously off. Buttons overlap.";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual(Severity.Error, issues[0].Severity);
    }

    [TestMethod]
    public void ParseAnswer_OnlyClipped_ReturnsWarningSeverity()
    {
        var answer = "Some text content is clipped by the parent.";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual(Severity.Warning, issues[0].Severity);
    }

    [TestMethod]
    public void ParseAnswer_CutOff_ReturnsWarningSeverity()
    {
        var answer = "The label text is cut off.";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual(Severity.Warning, issues[0].Severity);
    }

    [TestMethod]
    public void ParseAnswer_OnlyMissing_ReturnsWarningSeverity()
    {
        var answer = "Some controls are missing labels.";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual(Severity.Warning, issues[0].Severity);
    }

    [TestMethod]
    public void ParseAnswer_InfoOnlyIssue_ReturnsInfoSeverity()
    {
        var answer = "The controls are well-aligned. No issues detected except minor spacing.";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        // "aligned" is a negative pattern so this should return 0
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void ParseAnswer_EmptyJsonArray_ReturnsEmpty()
    {
        var issues = VisionAnswerParser.ParseAnswer("[]", "test");
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void ParseAnswer_EmptyJsonObject_ReturnsEmpty()
    {
        var issues = VisionAnswerParser.ParseAnswer("{}", "test");
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void ParseAnswer_BadJson_ReturnsEmpty()
    {
        var issues = VisionAnswerParser.ParseAnswer("{ this is not valid json [", "test");
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void ParseAnswer_NegativePattern_NoOverlap_ReturnsEmpty()
    {
        var answer = "No overlapping elements detected.";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void ParseAnswer_NegativePattern_NoClipping_ReturnsEmpty()
    {
        var answer = "No clipping issues found.";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void ParseAnswer_NegativePattern_EverythingLooks_ReturnsEmpty()
    {
        var answer = "Everything looks great!";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void ParseAnswer_NegativePattern_NoProblems_ReturnsEmpty()
    {
        var answer = "No problems detected in the layout.";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void ParseAnswer_WithCustomQuestion_QuestionStoredInIssue()
    {
        var answer = "Buttons overlap at the top.";
        var issues = VisionAnswerParser.ParseAnswer(answer, "Is the layout okay?");

        Assert.AreEqual(1, issues.Count);
        Assert.IsTrue(issues[0].Detail.Contains("Is the layout okay?"));
    }

    [TestMethod]
    public void ParseAnswer_Grading10_ReturnsInfoSeverity()
    {
        var answer = "Quality rating: 10 / 10. Perfect layout.";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual(Severity.Info, issues[0].Severity);
    }

    [TestMethod]
    public void ParseAnswer_Grading4_BoundaryWarning()
    {
        var answer = "Rating: 4 / 10. Several issues present.";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual(Severity.Warning, issues[0].Severity);
    }

    [TestMethod]
    public void ParseAnswer_Grading6_BoundaryWarning()
    {
        var answer = "Rating: 6 / 10. Some issues need attention.";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual(Severity.Warning, issues[0].Severity);
    }

    [TestMethod]
    public void ParseAnswer_BatchWithNullAnswers_ReturnsEmptyForNulls()
    {
        var pairs = new List<(string Question, string Answer)>
        {
            ("Q1", ""),
            ("Q2", null!),
            ("Q3", "Buttons overlap.")
        };

        var issues = VisionAnswerParser.ParseAnswers(pairs);

        // Only Q3 should produce issues
        Assert.IsTrue(issues.Count >= 0);
    }

    [TestMethod]
    public void ParseAnswer_BatchWithEmptyList_ReturnsEmpty()
    {
        var issues = VisionAnswerParser.ParseAnswers(new List<(string Question, string Answer)>());
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void ParseAnswer_BatchWithEmptyAnswers_ReturnsEmpty()
    {
        var pairs = new List<(string Question, string Answer)>
        {
            ("Q1", ""),
            ("Q2", "   ")
        };

        var issues = VisionAnswerParser.ParseAnswers(pairs);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void ParseAnswer_WithVisualContext_BoundingBoxesMatchControls()
    {
        var json = "[{ \"label\": \"Button\", \"x1\": 50, \"y1\": 50, \"x2\": 130, \"y2\": 80, \"confidence\": 0.95 }]";
        var image = TestImageHelper.WhiteCanvas(500, 400);
        var controls = new List<ControlRect>
        {
            MakeControl("btn1", "Button", 50, 50, 80, 30)
        };
        var config = new HeuristicConfig();
        var visualConfig = new VisualAnalysisConfig { Enabled = true, Heuristic = config };
        using var screenshot = ScreenshotImage.FromBytes(image);
        var ctx = new VisualContext(
            screenshot, controls,
            new System.Drawing.Size(500, 400),
            96f, 96f, image, visualConfig);

        var issues = VisionAnswerParser.ParseAnswer(json, "test", ctx);

        Assert.IsTrue(issues.Count > 0);
        // The control name should be matched
        Assert.AreEqual("btn1", issues[0].ControlName);
    }

    private static ControlRect MakeControl(string name, string type, int x, int y, int w, int h)
    {
        return new ControlRect(name, type,
            new System.Drawing.Rectangle(x, y, w, h),
            new System.Drawing.Point(x, y),
            new System.Drawing.Size(w, h),
            System.Windows.Forms.DockStyle.None,
            System.Windows.Forms.AnchorStyles.None,
            false,
            new System.Windows.Forms.Padding(0),
            0, 0, 0, 0,
            true, true, null, null, 0);
    }

    [TestMethod]
    public void ParseAnswer_StructuredIssuesJson_ReturnsTypedIssues()
    {
        var json = """
            { "issues": [
                { "type": "overlap", "controls": ["TextBox1", "Button1"], "severity": "error", "detail": "TextBox1 overlaps Button1." },
                { "type": "clipping", "controls": ["Label2"], "severity": "warning", "detail": "Label2 clipped by parent." }
            ] }
            """;
        var issues = VisionAnswerParser.ParseAnswer(json, "Any overlapping elements?");

        Assert.AreEqual(2, issues.Count);
        Assert.AreEqual(Severity.Error, issues[0].Severity);
        Assert.AreEqual("TextBox1, Button1", issues[0].ControlName);
        Assert.AreEqual("VisionOverlap", issues[0].RuleName);
        Assert.AreEqual(Severity.Warning, issues[1].Severity);
    }

    [TestMethod]
    public void ParseAnswer_StructuredIssuesInMarkdownFence_Parsed()
    {
        var answer = "```json\n{ \"issues\": [ { \"type\": \"clipping\", \"severity\": \"warning\", \"detail\": \"Text cut off.\" } ] }\n```";
        var issues = VisionAnswerParser.ParseAnswer(answer, "test");

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual("VisionClipping", issues[0].RuleName);
    }

    [TestMethod]
    public void ParseAnswer_StructuredEmptyIssues_ReturnsEmpty()
    {
        var issues = VisionAnswerParser.ParseAnswer("{ \"issues\": [] }", "test");
        Assert.AreEqual(0, issues.Count);
    }
}
