using Microsoft.VisualStudio.TestTools.UnitTesting;
using Wtf.DesktopUiAudit.Cli;

namespace Wtf.DesktopUiAudit.Tests;

[TestClass]
public class TestScaffoldTests
{
    [TestMethod]
    public void Generate_OneForm_EmitsNamespaceConstructorAndAssert()
    {
        var code = TestScaffold.Generate(new[] { "MyApp.MainForm" }, "MyApp.LayoutTests");

        StringAssert.Contains(code, "namespace MyApp.LayoutTests;");
        StringAssert.Contains(code, "using var form = new MyApp.MainForm();");
        StringAssert.Contains(code, "form.PassLayout().AssertPass();");
        StringAssert.Contains(code, "public void MainForm_Layout_IsValid()");
    }

    [TestMethod]
    public void Generate_NestedType_UsesDottedForm_AndUnderscoreIdentifier()
    {
        var code = TestScaffold.Generate(new[] { "MyApp.Outer+InnerForm" }, "Ns");

        // Nested types must be constructed with Outer.Inner syntax, not Outer+Inner.
        StringAssert.Contains(code, "new MyApp.Outer.InnerForm()");
        StringAssert.Contains(code, "public void InnerForm_Layout_IsValid()");
        Assert.IsFalse(code.Contains("Outer+InnerForm"));
    }

    [TestMethod]
    public void Generate_TypeWithInvalidIdentifierChars_SanitizesMethodName()
    {
        var code = TestScaffold.Generate(new[] { "Ns.My-Form`1" }, "Ns");

        StringAssert.Contains(code, "public void My_Form_1_Layout_IsValid()");
    }

    [TestMethod]
    public void Generate_MultipleForms_OneTestMethodEach()
    {
        var code = TestScaffold.Generate(new[] { "Ns.A", "Ns.B" }, "Ns");

        Assert.AreEqual(2, code.Split("[TestMethod]").Length - 1);
    }

    [TestMethod]
    public void Generate_SameNamedFormsInDifferentNamespaces_MethodNamesStayUnique()
    {
        var code = TestScaffold.Generate(new[] { "Ns.A.Form1", "Other.Form1" }, "Ns");

        StringAssert.Contains(code, "public void Form1_Layout_IsValid()");
        StringAssert.Contains(code, "public void Form1_2_Layout_IsValid()");
        Assert.AreEqual(2, code.Split("_Layout_IsValid()").Length - 1);
    }
}
