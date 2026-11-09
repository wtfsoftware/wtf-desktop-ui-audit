using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WinFormsLayoutInspector.CodeFix.CodeFixers;
using WinFormsLayoutInspector.Rules;
using WinFormsLayoutInspector.VisualAnalysis;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// Direct unit tests for CodeFix providers (ICodeFixProvider implementations).
/// Covers both InitializerExpressionSyntax and standalone assignment paths.
/// </summary>
[TestClass]
public class CodeFixProviderTests
{
    private static Solution CreateSolutionWithSource(string source)
    {
        var workspace = new AdhocWorkspace();
        var projectId = ProjectId.CreateNewId();
        var documentId = DocumentId.CreateNewId(projectId);

        var solution = workspace.CurrentSolution
            .AddProject(projectId, "TestProject", "TestProject", LanguageNames.CSharp)
            .WithProjectCompilationOptions(projectId, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
            .AddDocument(documentId, "TestDocument.cs", Microsoft.CodeAnalysis.Text.SourceText.From(source));

        return solution;
    }

    [TestMethod]
    public async Task AutoSizeConflictCodeFix_InitializerExpression_RemovesAutoSize()
    {
        const string source = @"
using System.Windows.Forms;
public class Form1 { void Method() {
    var b = new Button { AutoSize = true, Text = ""Hello"" };
} }
";
        var solution = CreateSolutionWithSource(source);
        var fixer = new AutoSizeConflictCodeFix();

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNotNull(result);
        var newDoc = result.Projects.First().Documents.First();
        var newRoot = await newDoc.GetSyntaxRootAsync();
        Assert.IsFalse(newRoot!.ToString().Contains("AutoSize = true"), "AutoSize should be removed from initializer");
        Assert.IsTrue(newRoot.ToString().Contains("Text"), "Text should remain");
    }

    [TestMethod]
    public async Task AutoSizeConflictCodeFix_StandaloneAssignment_RemovesAutoSize()
    {
        const string source = @"
using System.Windows.Forms;
public class Form1 { void Method() {
    var b = new Button();
    b.AutoSize = true;
} }
";
        var solution = CreateSolutionWithSource(source);
        var fixer = new AutoSizeConflictCodeFix();

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNotNull(result);
        var newDoc = result.Projects.First().Documents.First();
        var newRoot = await newDoc.GetSyntaxRootAsync();
        Assert.IsFalse(newRoot!.ToString().Contains("AutoSize = true"), "AutoSize assignment should be removed");
    }

    [TestMethod]
    public async Task AutoSizeConflictCodeFix_NoAutoSize_ReturnsNull()
    {
        const string source = @"
using System.Windows.Forms;
public class Form1 { void Method() {
    var b = new Button { Text = ""Hello"" };
} }
";
        var solution = CreateSolutionWithSource(source);
        var fixer = new AutoSizeConflictCodeFix();

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNull(result, "Should return null when no AutoSize assignments found");
    }

    [TestMethod]
    public async Task AutoSizeConflictCodeFix_AliasFalse_NoChange()
    {
        const string source = @"
using System.Windows.Forms;
public class Form1 { void Method() {
    var b = new Button { AutoSize = false };
} }
";
        var solution = CreateSolutionWithSource(source);
        var fixer = new AutoSizeConflictCodeFix();

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNull(result, "Should not remove AutoSize = false");
    }

    [TestMethod]
    public async Task AutoSizeConflictCodeFix_EmptySolution_ReturnsNull()
    {
        var fixer = new AutoSizeConflictCodeFix();
        var workspace = new AdhocWorkspace();
        var solution = workspace.CurrentSolution;

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNull(result, "Should return null when no documents");
    }

    [TestMethod]
    public async Task DockConflictCodeFix_InitializerExpression_RemovesDockFill()
    {
        const string source = @"
using System.Windows.Forms;
public class Form1 { void Method() {
    var p = new Panel { Dock = DockStyle.Fill };
} }
";
        var solution = CreateSolutionWithSource(source);
        var fixer = new DockConflictCodeFix();

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNotNull(result);
        var newDoc = result.Projects.First().Documents.First();
        var newRoot = await newDoc.GetSyntaxRootAsync();
        Assert.IsFalse(newRoot!.ToString().Contains("Dock = DockStyle.Fill"), "Dock Fill should be removed");
    }

    [TestMethod]
    public async Task DockConflictCodeFix_StandaloneAssignment_RemovesDockFill()
    {
        const string source = @"
using System.Windows.Forms;
public class Form1 { void Method() {
    var p = new Panel();
    p.Dock = DockStyle.Fill;
} }
";
        var solution = CreateSolutionWithSource(source);
        var fixer = new DockConflictCodeFix();

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNotNull(result);
        var newDoc = result.Projects.First().Documents.First();
        var newRoot = await newDoc.GetSyntaxRootAsync();
        Assert.IsFalse(newRoot!.ToString().Contains("Dock = DockStyle.Fill"), "Dock Fill assignment should be removed");
    }

    [TestMethod]
    public async Task DockConflictCodeFix_NoDockFill_ReturnsNull()
    {
        const string source = @"
using System.Windows.Forms;
public class Form1 { void Method() {
    var p = new Panel { Dock = DockStyle.Top };
} }
";
        var solution = CreateSolutionWithSource(source);
        var fixer = new DockConflictCodeFix();

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNull(result, "Should return null when no Dock = Fill found");
    }

    [TestMethod]
    public async Task DockConflictCodeFix_MultipleDockFills_RemovesAll()
    {
        const string source = @"
using System.Windows.Forms;
public class Form1 { void Method() {
    var p1 = new Panel { Dock = DockStyle.Fill };
    var p2 = new Panel();
    p2.Dock = DockStyle.Fill;
} }
";
        var solution = CreateSolutionWithSource(source);
        var fixer = new DockConflictCodeFix();

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNotNull(result);
        var newDoc = result.Projects.First().Documents.First();
        var newRoot = await newDoc.GetSyntaxRootAsync();
        Assert.IsFalse(newRoot!.ToString().Contains("DockStyle.Fill"), "All Dock Fill should be removed");
    }

    [TestMethod]
    public async Task DockConflictCodeFix_EmptySolution_ReturnsNull()
    {
        var fixer = new DockConflictCodeFix();
        var workspace = new AdhocWorkspace();
        var solution = workspace.CurrentSolution;

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNull(result);
    }

    [TestMethod]
    public async Task FixedSizeInFlowCodeFix_InitializerExpression_RemovesWidth()
    {
        const string source = @"
using System.Windows.Forms;
public class Form1 { void Method() {
    var b = new Button { Width = 100 };
} }
";
        var solution = CreateSolutionWithSource(source);
        var fixer = new FixedSizeInFlowCodeFix();

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNotNull(result);
        var newDoc = result.Projects.First().Documents.First();
        var newRoot = await newDoc.GetSyntaxRootAsync();
        Assert.IsFalse(newRoot!.ToString().Contains("Width = 100"), "Width assignment should be removed");
    }

    [TestMethod]
    public async Task FixedSizeInFlowCodeFix_StandaloneAssignment_RemovesWidth()
    {
        const string source = @"
using System.Windows.Forms;
public class Form1 { void Method() {
    var b = new Button();
    b.Width = 100;
} }
";
        var solution = CreateSolutionWithSource(source);
        var fixer = new FixedSizeInFlowCodeFix();

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNotNull(result);
        var newDoc = result.Projects.First().Documents.First();
        var newRoot = await newDoc.GetSyntaxRootAsync();
        Assert.IsFalse(newRoot!.ToString().Contains("Width = 100"), "Width assignment should be removed");
    }

    [TestMethod]
    public async Task FixedSizeInFlowCodeFix_HeightAssignment_RemovesHeight()
    {
        const string source = @"
using System.Windows.Forms;
public class Form1 { void Method() {
    var b = new Button();
    b.Height = 50;
} }
";
        var solution = CreateSolutionWithSource(source);
        var fixer = new FixedSizeInFlowCodeFix();

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNotNull(result);
        var newDoc = result.Projects.First().Documents.First();
        var newRoot = await newDoc.GetSyntaxRootAsync();
        Assert.IsFalse(newRoot!.ToString().Contains("Height = 50"), "Height assignment should be removed");
    }

    [TestMethod]
    public async Task FixedSizeInFlowCodeFix_ParameterizedWidth_NoChange()
    {
        const string source = @"
using System.Windows.Forms;
public class Form1 { void Method() {
    var b = new Button();
    b.Width = panel1.Width - 10;
} }
";
        var solution = CreateSolutionWithSource(source);
        var fixer = new FixedSizeInFlowCodeFix();

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNull(result, "Should not remove Width with reference expression");
    }

    [TestMethod]
    public async Task FixedSizeInFlowCodeFix_NoSizeAssignment_ReturnsNull()
    {
        const string source = @"
using System.Windows.Forms;
public class Form1 { void Method() {
    var b = new Button { Text = ""Hello"" };
} }
";
        var solution = CreateSolutionWithSource(source);
        var fixer = new FixedSizeInFlowCodeFix();

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNull(result);
    }

    [TestMethod]
    public async Task FixedSizeInFlowCodeFix_EmptySolution_ReturnsNull()
    {
        var fixer = new FixedSizeInFlowCodeFix();
        var workspace = new AdhocWorkspace();
        var solution = workspace.CurrentSolution;

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNull(result);
    }

    [TestMethod]
    public async Task ManualLocationInFlowCodeFix_InitializerExpression_RemovesLocation()
    {
        const string source = @"
using System.Drawing;
using System.Windows.Forms;
public class Form1 { void Method() {
    var b = new Button { Location = new Point(10, 20) };
} }
";
        var solution = CreateSolutionWithSource(source);
        var fixer = new ManualLocationInFlowCodeFix();

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNotNull(result);
        var newDoc = result.Projects.First().Documents.First();
        var newRoot = await newDoc.GetSyntaxRootAsync();
        Assert.IsFalse(newRoot!.ToString().Contains("Location = new Point"), "Location assignment should be removed");
    }

    [TestMethod]
    public async Task ManualLocationInFlowCodeFix_StandaloneAssignment_RemovesLocation()
    {
        const string source = @"
using System.Drawing;
using System.Windows.Forms;
public class Form1 { void Method() {
    var b = new Button();
    b.Location = new Point(10, 20);
} }
";
        var solution = CreateSolutionWithSource(source);
        var fixer = new ManualLocationInFlowCodeFix();

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNotNull(result);
        var newDoc = result.Projects.First().Documents.First();
        var newRoot = await newDoc.GetSyntaxRootAsync();
        Assert.IsFalse(newRoot!.ToString().Contains("Location = new Point"), "Location assignment should be removed");
    }

    [TestMethod]
    public async Task ManualLocationInFlowCodeFix_LeftAssignment_RemovesLeft()
    {
        const string source = @"
using System.Windows.Forms;
public class Form1 { void Method() {
    var b = new Button();
    b.Left = 10;
} }
";
        var solution = CreateSolutionWithSource(source);
        var fixer = new ManualLocationInFlowCodeFix();

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNotNull(result);
        var newDoc = result.Projects.First().Documents.First();
        var newRoot = await newDoc.GetSyntaxRootAsync();
        Assert.IsFalse(newRoot!.ToString().Contains("b.Left = 10"), "Left assignment should be removed");
    }

    [TestMethod]
    public async Task ManualLocationInFlowCodeFix_TopAssignment_RemovesTop()
    {
        const string source = @"
using System.Windows.Forms;
public class Form1 { void Method() {
    var b = new Button();
    b.Top = 20;
} }
";
        var solution = CreateSolutionWithSource(source);
        var fixer = new ManualLocationInFlowCodeFix();

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNotNull(result);
        var newDoc = result.Projects.First().Documents.First();
        var newRoot = await newDoc.GetSyntaxRootAsync();
        Assert.IsFalse(newRoot!.ToString().Contains("b.Top = 20"), "Top assignment should be removed");
    }

    [TestMethod]
    public async Task ManualLocationInFlowCodeFix_NoLocation_ReturnsNull()
    {
        const string source = @"
using System.Windows.Forms;
public class Form1 { void Method() {
    var b = new Button { Text = ""Hello"" };
} }
";
        var solution = CreateSolutionWithSource(source);
        var fixer = new ManualLocationInFlowCodeFix();

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNull(result);
    }

    [TestMethod]
    public async Task ManualLocationInFlowCodeFix_EmptySolution_ReturnsNull()
    {
        var fixer = new ManualLocationInFlowCodeFix();
        var workspace = new AdhocWorkspace();
        var solution = workspace.CurrentSolution;

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNull(result);
    }

    [TestMethod]
    public async Task ManualLocationInFlowCodeFix_MultipleLocationAssignments_RemovesAll()
    {
        const string source = @"
using System.Drawing;
using System.Windows.Forms;
public class Form1 { void Method() {
    var b = new Button();
    b.Location = new Point(10, 20);
    b.Left = 30;
    b.Top = 40;
} }
";
        var solution = CreateSolutionWithSource(source);
        var fixer = new ManualLocationInFlowCodeFix();

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNotNull(result);
        var newDoc = result.Projects.First().Documents.First();
        var newRoot = await newDoc.GetSyntaxRootAsync();
        Assert.IsFalse(newRoot!.ToString().Contains("Location = new Point"), "Location should be removed");
        Assert.IsFalse(newRoot!.ToString().Contains("b.Left = 30"), "Left should be removed");
        Assert.IsFalse(newRoot!.ToString().Contains("b.Top = 40"), "Top should be removed");
    }

    [TestMethod]
    public async Task AutoSizeConflictCodeFix_ComplexInitializer_RemovesAutoSizeOnly()
    {
        const string source = @"
using System.Windows.Forms;
public class Form1 { void Method() {
    var b = new Button { AutoSize = true, Text = ""Hello"", Name = ""button1"", Enabled = true, Visible = true };
} }
";
        var solution = CreateSolutionWithSource(source);
        var fixer = new AutoSizeConflictCodeFix();

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNotNull(result);
        var newDoc = result.Projects.First().Documents.First();
        var newRoot = await newDoc.GetSyntaxRootAsync();
        var output = newRoot!.ToString();
        Assert.IsFalse(output.Contains("AutoSize = true"), "AutoSize should be removed");
        Assert.IsTrue(output.Contains("Text"), "Text should remain");
        Assert.IsTrue(output.Contains("Name"), "Name should remain");
        Assert.IsTrue(output.Contains("Enabled = true"), "Enabled should remain");
    }

    [TestMethod]
    public async Task DockConflictCodeFix_MultipleInInitializer_RemovesAll()
    {
        const string source = @"
using System.Windows.Forms;
public class Form1 { void Method() {
    var p1 = new Panel { Dock = DockStyle.Fill };
    var p2 = new Panel { Dock = DockStyle.Fill };
} }
";
        var solution = CreateSolutionWithSource(source);
        var fixer = new DockConflictCodeFix();

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNotNull(result);
        var newDoc = result.Projects.First().Documents.First();
        var newRoot = await newDoc.GetSyntaxRootAsync();
        Assert.IsFalse(newRoot!.ToString().Contains("DockStyle.Fill"), "All Dock Fill assignments should be removed");
    }

    [TestMethod]
    public async Task FixedSizeInFlowCodeFix_BothWidthAndHeight_RemovesBoth()
    {
        const string source = @"
using System.Windows.Forms;
public class Form1 { void Method() {
    var b = new Button();
    b.Width = 100;
    b.Height = 50;
} }
";
        var solution = CreateSolutionWithSource(source);
        var fixer = new FixedSizeInFlowCodeFix();

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNotNull(result);
        var newDoc = result.Projects.First().Documents.First();
        var newRoot = await newDoc.GetSyntaxRootAsync();
        Assert.IsFalse(newRoot!.ToString().Contains("Width = 100"), "Width should be removed");
        Assert.IsFalse(newRoot!.ToString().Contains("Height = 50"), "Height should be removed");
    }

    [TestMethod]
    public async Task UnparentedWidthCodeFix_InitializerExpression_ReplacesWithAnchor()
    {
        const string source = @"
using System.Windows.Forms;
public class Form1 { void Method() {
    var b = new Button { Width = parent.Width - 10 };
} }
";
        var solution = CreateSolutionWithSource(source);
        var fixer = new UnparentedWidthCodeFix();

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNotNull(result);
        var newDoc = result.Projects.First().Documents.First();
        var newRoot = await newDoc.GetSyntaxRootAsync();
        var output = newRoot!.ToString();
        Assert.IsFalse(output.Contains("Width = parent.Width"), "Width assignment should be removed");
        Assert.IsTrue(output.Contains("Anchor"), "Anchor assignment should be added");
    }

    [TestMethod]
    public async Task UnparentedWidthCodeFix_StandaloneAssignment_ReplacesWithAnchor()
    {
        const string source = @"
using System.Windows.Forms;
public class Form1 { void Method() {
    var b = new Button();
    b.Width = parent.Width - 10;
} }
";
        var solution = CreateSolutionWithSource(source);
        var fixer = new UnparentedWidthCodeFix();

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNotNull(result);
        var newDoc = result.Projects.First().Documents.First();
        var newRoot = await newDoc.GetSyntaxRootAsync();
        Assert.IsFalse(newRoot!.ToString().Contains("Width = parent.Width"), "Width assignment should be removed");
    }

    [TestMethod]
    public async Task UnparentedWidthCodeFix_NoWidthReference_ReturnsNull()
    {
        const string source = @"
using System.Windows.Forms;
public class Form1 { void Method() {
    var b = new Button { Width = 100 };
} }
";
        var solution = CreateSolutionWithSource(source);
        var fixer = new UnparentedWidthCodeFix();

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNull(result, "Should not fix Width without parent reference");
    }

    [TestMethod]
    public async Task UnparentedWidthCodeFix_EmptySolution_ReturnsNull()
    {
        var fixer = new UnparentedWidthCodeFix();
        var workspace = new AdhocWorkspace();
        var solution = workspace.CurrentSolution;

        var result = await fixer.TryFixAsync(solution, System.Array.Empty<Diagnostic>());
        Assert.IsNull(result);
    }
}

/// <summary>
/// Tests for VisionBackendException and VisionAnalyzeOptions.
/// </summary>
[TestClass]
public class VisionExceptionTests
{
    [TestMethod]
    public void VisionBackendException_WithMessage_CorrectMessage()
    {
        var ex = new VisionBackendException("Test error message");
        Assert.AreEqual("Test error message", ex.Message);
        Assert.IsNull(ex.InnerException);
    }

    [TestMethod]
    public void VisionBackendException_WithInnerException_CorrectChain()
    {
        var inner = new System.InvalidOperationException("Inner error");
        var ex = new VisionBackendException("Outer error", inner);
        Assert.AreEqual("Outer error", ex.Message);
        Assert.AreEqual(inner, ex.InnerException);
    }

    [TestMethod]
    public void VisionBackendException_InheritsFromException()
    {
        var ex = new VisionBackendException("Test");
        Assert.IsInstanceOfType(ex, typeof(Exception));
    }
}

[TestClass]
public class VisionAnalyzeOptionsTests
{
    [TestMethod]
    public void VisionAnalyzeOptions_DefaultValues_AreNull()
    {
        var options = new VisionAnalyzeOptions();
        Assert.IsNull(options.Question);
        Assert.IsNull(options.Backend);
        Assert.AreEqual(30, options.TimeoutSeconds);
    }

    [TestMethod]
    public void VisionAnalyzeOptions_SetAllProperties_CanRead()
    {
        var options = new VisionAnalyzeOptions
        {
            Question = "Test question?",
            Backend = "vision-v2",
            TimeoutSeconds = 60
        };

        Assert.AreEqual("Test question?", options.Question);
        Assert.AreEqual("vision-v2", options.Backend);
        Assert.AreEqual(60, options.TimeoutSeconds);
    }

    [TestMethod]
    public void VisionAnalyzeOptions_Equality_IndependentInstances()
    {
        var opt1 = new VisionAnalyzeOptions { Question = "q", Backend = "b" };
        var opt2 = new VisionAnalyzeOptions { Question = "q", Backend = "b" };
        Assert.AreNotEqual(opt1, opt2, "Different instances should not be equal by reference");
    }
}
