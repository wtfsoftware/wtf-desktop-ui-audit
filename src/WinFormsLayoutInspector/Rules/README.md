using System.Windows.Forms;
using System.Drawing;

namespace WinFormsLayoutInspector.Rules;

/// <summary>
/// Rule engine infrastructure for the WinForms layout inspector.
/// Provides a composable, extensible rule system with profiles, filtering,
/// and a standardized execution model.
/// </summary>
///
/// ## Architecture
///
/// ```
/// IRule                          // All rules implement this
///   ├── RuleId, RuleName, Severity
///   ├── Check(RuleContext) → Issue[]
///   └── Execute(RuleEngine) → Issue[]
///
/// RuleContext                    // Context passed to every rule
///   ├── Controls[]               // ControlRect list
///   ├── FormSize                 // Parent bounds
///   ├── RenderTimeMs             // How long layout took
///   ├── Extensions               // Cross-rule metadata
///   └── Registry                 // Access to other rules
///
/// RuleRegistry                   // Registration + filtering
///   ├── Register<NoOverlapsRule>()
///   ├── RegisterProfile(Accessibility)
///   ├── FilterByPattern("L*", exclude: "L006")
///   ├── All → IRule[]
///   └── Enabled → IRule[]
///
/// RuleProfile                    // Presets
///   ├── Strict     → all rules, all as errors
///   ├── Relaxed    → info rules as warnings
///   ├── Accessibility → + WCAG rules
///   └── Performance  → + PERF rules
/// ```
