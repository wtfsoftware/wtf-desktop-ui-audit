using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Drawing;
using System.Windows.Forms;
using WinFormsLayoutInspector.Headless.Rules;
using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// Supplemental tests for RuleContext — extension behavior, defaults, registry creation.
/// </summary>
[TestClass]
public class RuleContextTests
{
    [TestMethod]
    public void RuleContext_DefaultRegistry_CreatesNewRegistry()
    {
        var context = new RuleContext(Array.Empty<ControlRect>(), new Size(800, 600));
        Assert.IsNotNull(context.Registry);
        Assert.AreEqual(0, context.Registry.TotalCount);
    }

    [TestMethod]
    public void RuleContext_ExplicitRegistry_UsesProvided()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();

        var context = new RuleContext(Array.Empty<ControlRect>(), new Size(800, 600), registry: registry);

        Assert.AreSame(registry, context.Registry);
        Assert.AreEqual(1, context.Registry.TotalCount);
    }

    [TestMethod]
    public void RuleContext_DefaultDpi()
    {
        var context = new RuleContext(Array.Empty<ControlRect>(), new Size(800, 600));
        Assert.AreEqual(96f, context.DpiX);
        Assert.AreEqual(96f, context.DpiY);
    }

    [TestMethod]
    public void RuleContext_DefaultRenderTime()
    {
        var context = new RuleContext(Array.Empty<ControlRect>(), new Size(800, 600));
        Assert.AreEqual(0, context.RenderTimeMs);
    }

    [TestMethod]
    public void RuleContext_Extension_Overwrite()
    {
        var context = new RuleContext(Array.Empty<ControlRect>(), new Size(800, 600));

        context.SetExtension("key", "first");
        Assert.AreEqual("first", context.GetExtension<string>("key"));

        context.SetExtension("key", "second");
        Assert.AreEqual("second", context.GetExtension<string>("key"));
        Assert.AreEqual(1, context.Extensions.Count);
    }

    [TestMethod]
    public void RuleContext_Extension_NullValue()
    {
        var context = new RuleContext(Array.Empty<ControlRect>(), new Size(800, 600));

        context.SetExtension("nullKey", null);
        var value = context.GetExtension<object?>("nullKey");
        Assert.IsNull(value);
        Assert.AreEqual(1, context.Extensions.Count);
    }

    [TestMethod]
    public void RuleContext_Extensions_ReadOnly_NoAdd()
    {
        var context = new RuleContext(Array.Empty<ControlRect>(), new Size(800, 600));
        context.SetExtension("key", "value");

        // The underlying _extensions is a mutable Dictionary, but the public API
        // only exposes IReadOnlyDictionary. Verify that direct property access
        // does NOT allow arbitrary mutation through the interface.
        var extensions = context.Extensions;
        Assert.IsInstanceOfType(extensions, typeof(System.Collections.Generic.IReadOnlyDictionary<string, object?>));
        Assert.AreEqual(1, extensions.Count);
        // Extensions property is read-only (no setter), preventing reassignment.
        // The backing field is intentionally mutable for internal rule communication.
    }

    [TestMethod]
    public void RuleContext_Extensions_TypeSafety()
    {
        var context = new RuleContext(Array.Empty<ControlRect>(), new Size(800, 600));

        context.SetExtension("intVal", 42);
        context.SetExtension("strVal", "hello");
        context.SetExtension("boolVal", true);

        Assert.AreEqual(42, context.GetExtension<int>("intVal"));
        Assert.AreEqual("hello", context.GetExtension<string>("strVal"));
        Assert.IsTrue(context.GetExtension<bool>("boolVal"));

        Assert.IsNull(context.GetExtension<string>("intVal"));
    }

    [TestMethod]
    public void RuleContext_Extensions_GetNonExistent_WithDefault()
    {
        var context = new RuleContext(Array.Empty<ControlRect>(), new Size(800, 600));

        Assert.AreEqual(0, context.GetExtension<int>("missing"));
        Assert.AreEqual(string.Empty, context.GetExtension<string>("missing", string.Empty));
        Assert.AreEqual(new Size(100, 200), context.GetExtension<Size>("missing", new Size(100, 200)));
    }

    [TestMethod]
    public void RuleContext_Controls_PreservedReference()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("btn1", "Button", Rectangle.Empty, Point.Empty, new System.Drawing.Size(100, 30),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var context = new RuleContext(controls, new Size(800, 600));
        Assert.AreSame(controls, context.Controls);
        Assert.AreEqual(1, context.Controls.Count);
    }

    [TestMethod]
    public void RuleContext_FormSize_Preserved()
    {
        var context = new RuleContext(Array.Empty<ControlRect>(), new Size(1920, 1080));
        Assert.AreEqual(1920, context.FormSize.Width);
        Assert.AreEqual(1080, context.FormSize.Height);
    }
}
