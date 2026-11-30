using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Wtf.DesktopUiAudit.Analyzers.Static.Rules;

namespace Wtf.DesktopUiAudit.Tests;

/// <summary>
/// Compiles real C# snippets and runs each analyzer against them to verify
/// diagnostics actually fire (positive) and stay silent (negative).
/// </summary>
[TestClass]
public class AnalyzerDiagnosticTests
{
    private static async Task<bool> DiagnosticFiresAsync(DiagnosticAnalyzer analyzer, string code, string diagnosticId)
    {
        var tree = CSharpSyntaxTree.ParseText(code);
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Where(p => p.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            .Select(p => (MetadataReference)MetadataReference.CreateFromFile(p));
        var compilation = CSharpCompilation.Create(
            "AnalyzerTestAssembly",
            new[] { tree },
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var withAnalyzers = compilation.WithAnalyzers(ImmutableArray.Create(analyzer));
        // ConfigureAwait(false): prior WinForms tests install a WindowsFormsSynchronizationContext
        // on the test thread that is never pumped — without this the continuation deadlocks.
        var diagnostics = await withAnalyzers.GetAnalyzerDiagnosticsAsync().ConfigureAwait(false);
        return diagnostics.Any(d => d.Id == diagnosticId);
    }

    // WFL001 — Width from unparented parent.Width

    [TestMethod]
    public async Task WFL001_Fires_OnWidthFromParentWidth()
    {
        var code = """
            class C : System.Windows.Forms.Form
            {
                void M()
                {
                    var f = new System.Windows.Forms.Form { Width = this.Parent.Width - 10 };
                }
            }
            """;
        Assert.IsTrue(await DiagnosticFiresAsync(new UnparentedWidthAnalyzer(), code, "WFL001").ConfigureAwait(false));
    }

    [TestMethod]
    public async Task WFL001_DoesNotFire_OnFixedWidth()
    {
        var code = """
            class C
            {
                void M()
                {
                    var f = new System.Windows.Forms.Form { Width = 300 };
                }
            }
            """;
        Assert.IsFalse(await DiagnosticFiresAsync(new UnparentedWidthAnalyzer(), code, "WFL001").ConfigureAwait(false));
    }

    // WFL002 — AutoSize + explicit Width

    [TestMethod]
    public async Task WFL002_Fires_OnAutoSizeWithWidth()
    {
        var code = """
            class C
            {
                void M()
                {
                    var label = new System.Windows.Forms.Label { AutoSize = true, Width = 50 };
                }
            }
            """;
        Assert.IsTrue(await DiagnosticFiresAsync(new AutoSizeConflictAnalyzer(), code, "WFL002").ConfigureAwait(false));
    }

    [TestMethod]
    public async Task WFL002_DoesNotFire_OnAutoSizeOnly()
    {
        var code = """
            class C
            {
                void M()
                {
                    var label = new System.Windows.Forms.Label { AutoSize = true, Text = "hi" };
                }
            }
            """;
        Assert.IsFalse(await DiagnosticFiresAsync(new AutoSizeConflictAnalyzer(), code, "WFL002").ConfigureAwait(false));
    }

    // WFL003 — Dock=Fill inside Dock=Fill

    [TestMethod]
    public async Task WFL003_Fires_OnNestedDockFill()
    {
        var code = """
            class C
            {
                void M()
                {
                    var outer = new System.Windows.Forms.Panel
                    {
                        Dock = System.Windows.Forms.DockStyle.Fill,
                        Controls = { new System.Windows.Forms.Panel { Dock = System.Windows.Forms.DockStyle.Fill } }
                    };
                }
            }
            """;
        Assert.IsTrue(await DiagnosticFiresAsync(new DockConflictAnalyzer(), code, "WFL003").ConfigureAwait(false));
    }

    [TestMethod]
    public async Task WFL003_DoesNotFire_OnDifferentDock()
    {
        var code = """
            class C
            {
                void M()
                {
                    var outer = new System.Windows.Forms.Panel
                    {
                        Dock = System.Windows.Forms.DockStyle.Fill,
                        Controls = { new System.Windows.Forms.Panel { Dock = System.Windows.Forms.DockStyle.Top } }
                    };
                }
            }
            """;
        Assert.IsFalse(await DiagnosticFiresAsync(new DockConflictAnalyzer(), code, "WFL003").ConfigureAwait(false));
    }

    // WFL004 — fixed Width inside TopDown FlowLayoutPanel

    [TestMethod]
    public async Task WFL004_Fires_OnFixedWidthInTopDownFlow()
    {
        var code = """
            class C
            {
                void M()
                {
                    var flow = new System.Windows.Forms.FlowLayoutPanel
                    {
                        FlowDirection = System.Windows.Forms.FlowDirection.TopDown,
                        Controls = { new System.Windows.Forms.Button { Width = 100 } }
                    };
                }
            }
            """;
        Assert.IsTrue(await DiagnosticFiresAsync(new FixedSizeInFlowAnalyzer(), code, "WFL004").ConfigureAwait(false));
    }

    [TestMethod]
    public async Task WFL004_DoesNotFire_OnChildWithoutWidth()
    {
        var code = """
            class C
            {
                void M()
                {
                    var flow = new System.Windows.Forms.FlowLayoutPanel
                    {
                        FlowDirection = System.Windows.Forms.FlowDirection.TopDown,
                        Controls = { new System.Windows.Forms.Button { Text = "ok" } }
                    };
                }
            }
            """;
        Assert.IsFalse(await DiagnosticFiresAsync(new FixedSizeInFlowAnalyzer(), code, "WFL004").ConfigureAwait(false));
    }

    // WFL005 — explicit Location inside FlowLayoutPanel

    [TestMethod]
    public async Task WFL005_Fires_OnLocationInFlow()
    {
        var code = """
            class C
            {
                void M()
                {
                    var flow = new System.Windows.Forms.FlowLayoutPanel
                    {
                        FlowDirection = System.Windows.Forms.FlowDirection.TopDown,
                        Controls = { new System.Windows.Forms.Button { Location = new System.Drawing.Point(10, 20) } }
                    };
                }
            }
            """;
        Assert.IsTrue(await DiagnosticFiresAsync(new ManualLocationInFlowAnalyzer(), code, "WFL005").ConfigureAwait(false));
    }

    [TestMethod]
    public async Task WFL005_DoesNotFire_OnChildWithoutLocation()
    {
        var code = """
            class C
            {
                void M()
                {
                    var flow = new System.Windows.Forms.FlowLayoutPanel
                    {
                        FlowDirection = System.Windows.Forms.FlowDirection.TopDown,
                        Controls = { new System.Windows.Forms.Button { Text = "ok" } }
                    };
                }
            }
            """;
        Assert.IsFalse(await DiagnosticFiresAsync(new ManualLocationInFlowAnalyzer(), code, "WFL005").ConfigureAwait(false));
    }

    // WFL003/004/005 — variable-based `parent.Controls.Add(child)` form

    [TestMethod]
    public async Task WFL003_Fires_OnDockFillChildAddedByVariable()
    {
        var code = """
            class C
            {
                void M()
                {
                    var inner = new System.Windows.Forms.Panel { Dock = System.Windows.Forms.DockStyle.Fill };
                    var outer = new System.Windows.Forms.Panel { Dock = System.Windows.Forms.DockStyle.Fill };
                    outer.Controls.Add(inner);
                }
            }
            """;
        Assert.IsTrue(await DiagnosticFiresAsync(new DockConflictAnalyzer(), code, "WFL003").ConfigureAwait(false));
    }

    [TestMethod]
    public async Task WFL004_Fires_OnWidthChildAddedByVariable()
    {
        var code = """
            class C
            {
                void M()
                {
                    var flow = new System.Windows.Forms.FlowLayoutPanel { FlowDirection = System.Windows.Forms.FlowDirection.TopDown };
                    var btn = new System.Windows.Forms.Button { Width = 100 };
                    flow.Controls.Add(btn);
                }
            }
            """;
        Assert.IsTrue(await DiagnosticFiresAsync(new FixedSizeInFlowAnalyzer(), code, "WFL004").ConfigureAwait(false));
    }

    [TestMethod]
    public async Task WFL004_DoesNotFire_OnNonTopDownFlowVariable()
    {
        var code = """
            class C
            {
                void M()
                {
                    var flow = new System.Windows.Forms.FlowLayoutPanel();
                    var btn = new System.Windows.Forms.Button { Width = 100 };
                    flow.Controls.Add(btn);
                }
            }
            """;
        Assert.IsFalse(await DiagnosticFiresAsync(new FixedSizeInFlowAnalyzer(), code, "WFL004").ConfigureAwait(false));
    }

    [TestMethod]
    public async Task WFL005_Fires_OnLocationChildAddedByVariable()
    {
        var code = """
            class C
            {
                void M()
                {
                    var flow = new System.Windows.Forms.FlowLayoutPanel { FlowDirection = System.Windows.Forms.FlowDirection.TopDown };
                    var btn = new System.Windows.Forms.Button { Location = new System.Drawing.Point(5, 5) };
                    flow.Controls.Add(btn);
                }
            }
            """;
        Assert.IsTrue(await DiagnosticFiresAsync(new ManualLocationInFlowAnalyzer(), code, "WFL005").ConfigureAwait(false));
    }

    // WFL003/004/005 — semantic resolution: field parents and cross-method Add calls

    [TestMethod]
    public async Task WFL004_Fires_OnFieldFlowParent_AddedFromAnotherMethod()
    {
        var code = """
            class C
            {
                private System.Windows.Forms.FlowLayoutPanel _flow = new System.Windows.Forms.FlowLayoutPanel
                {
                    FlowDirection = System.Windows.Forms.FlowDirection.TopDown
                };

                void M()
                {
                    var btn = new System.Windows.Forms.Button { Width = 100 };
                    _flow.Controls.Add(btn);
                }
            }
            """;
        Assert.IsTrue(await DiagnosticFiresAsync(new FixedSizeInFlowAnalyzer(), code, "WFL004").ConfigureAwait(false));
    }

    [TestMethod]
    public async Task WFL004_Fires_OnFieldChild_AddedFromMethod()
    {
        var code = """
            class C
            {
                private readonly System.Windows.Forms.Button _btn = new System.Windows.Forms.Button { Width = 100 };

                void M()
                {
                    var flow = new System.Windows.Forms.FlowLayoutPanel { FlowDirection = System.Windows.Forms.FlowDirection.TopDown };
                    flow.Controls.Add(_btn);
                }
            }
            """;
        Assert.IsTrue(await DiagnosticFiresAsync(new FixedSizeInFlowAnalyzer(), code, "WFL004").ConfigureAwait(false));
    }

    [TestMethod]
    public async Task WFL005_Fires_OnFieldFlowParent_AddedFromAnotherMethod()
    {
        var code = """
            class C
            {
                private System.Windows.Forms.FlowLayoutPanel _flow = new System.Windows.Forms.FlowLayoutPanel
                {
                    FlowDirection = System.Windows.Forms.FlowDirection.TopDown
                };

                void M()
                {
                    var btn = new System.Windows.Forms.Button { Location = new System.Drawing.Point(5, 5) };
                    _flow.Controls.Add(btn);
                }
            }
            """;
        Assert.IsTrue(await DiagnosticFiresAsync(new ManualLocationInFlowAnalyzer(), code, "WFL005").ConfigureAwait(false));
    }

    [TestMethod]
    public async Task WFL003_Fires_OnFieldParent_AddedFromAnotherMethod()
    {
        var code = """
            class C
            {
                private System.Windows.Forms.Panel _outer = new System.Windows.Forms.Panel { Dock = System.Windows.Forms.DockStyle.Fill };

                void M()
                {
                    var inner = new System.Windows.Forms.Panel { Dock = System.Windows.Forms.DockStyle.Fill };
                    _outer.Controls.Add(inner);
                }
            }
            """;
        Assert.IsTrue(await DiagnosticFiresAsync(new DockConflictAnalyzer(), code, "WFL003").ConfigureAwait(false));
    }

    // WFL006 — self-referential Font re-assignment leaks the replaced handle

    [TestMethod]
    public async Task WFL006_Fires_OnFontReassignedFromItself()
    {
        var code = """
            class C
            {
                void M(System.Windows.Forms.Button btn)
                {
                    btn.Font = new System.Drawing.Font(btn.Font, System.Drawing.FontStyle.Bold);
                }
            }
            """;
        Assert.IsTrue(await DiagnosticFiresAsync(new FontReassignLeakAnalyzer(), code, "WFL006").ConfigureAwait(false));
    }

    [TestMethod]
    public async Task WFL006_DoesNotFire_OnPreviousFontCapturedFirst()
    {
        var code = """
            class C
            {
                void M(System.Windows.Forms.Button btn)
                {
                    var old = btn.Font;
                    btn.Font = new System.Drawing.Font(old, System.Drawing.FontStyle.Bold);
                }
            }
            """;
        Assert.IsFalse(await DiagnosticFiresAsync(new FontReassignLeakAnalyzer(), code, "WFL006").ConfigureAwait(false));
    }

    [TestMethod]
    public async Task WFL006_DoesNotFire_OnFreshFont()
    {
        var code = """
            class C
            {
                void M(System.Windows.Forms.Button btn)
                {
                    btn.Font = new System.Drawing.Font("Segoe UI", 10f);
                }
            }
            """;
        Assert.IsFalse(await DiagnosticFiresAsync(new FontReassignLeakAnalyzer(), code, "WFL006").ConfigureAwait(false));
    }
}
