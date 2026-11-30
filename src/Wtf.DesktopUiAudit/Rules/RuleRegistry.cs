using System.Linq;
using System.Reflection;

namespace Wtf.DesktopUiAudit.Rules;

/// <summary>
/// Central registry for all layout rules.
/// Handles registration, filtering, profile application, and execution.
/// </summary>
public class RuleRegistry
{
    private readonly List<IRule> _rules = new();
    private RuleFilter? _filter;

    /// <summary>All registered rules, including disabled ones.</summary>
    public IReadOnlyList<IRule> All => _rules.AsReadOnly();

    /// <summary>Only enabled rules that pass the filter.</summary>
    public IReadOnlyList<IRule> Enabled
    {
        get
        {
            return _rules
                .Where(r => r.IsEnabled)
                .Where(r => _filter is null || _filter.IsIncluded(r.RuleId))
                .ToList()
                .AsReadOnly();
        }
    }

    /// <summary>
    /// Register a rule instance.
    /// </summary>
    public RuleRegistry Register(IRule rule)
    {
        if (rule is null)
            throw new ArgumentNullException(nameof(rule));

        if (_rules.Any(r => r.RuleId == rule.RuleId))
            throw new ArgumentException($"Rule with id '{rule.RuleId}' is already registered.", nameof(rule));

        _rules.Add(rule);
        return this;
    }

    /// <summary>
    /// Register a rule type by creating a new instance.
    /// </summary>
    public RuleRegistry Register<T>() where T : IRule, new()
    {
        return Register(new T());
    }

    /// <summary>
    /// Register a rule with a custom severity override.
    /// </summary>
    public RuleRegistry Register<T>(Severity severityOverride) where T : IRule, new()
    {
        var rule = new T();
        rule.OverrideSeverity = severityOverride;
        _rules.Add(rule);
        return this;
    }

    /// <summary>
    /// Register all rules from an assembly that implement IRule.
    /// </summary>
    public RuleRegistry RegisterFromAssembly(Assembly assembly)
    {
        foreach (var type in assembly.GetTypes())
        {
            if (type.IsInterface || type.IsAbstract)
                continue;

            var ruleType = typeof(IRule);
            if (!ruleType.IsAssignableFrom(type))
                continue;

            if (type.GetConstructor(Type.EmptyTypes) is not { } ctor)
                continue;

            if (ctor.Invoke(null) is IRule rule)
            {
                _rules.Add(rule);
            }
        }

        return this;
    }

    /// <summary>
    /// Apply a predefined rule profile.
    /// Profiles set severity overrides and rule selection patterns.
    /// </summary>
    public RuleRegistry ApplyProfile(RuleProfile profile)
    {
        switch (profile)
        {
            case RuleProfile.Strict:
                foreach (var rule in _rules)
                {
                    rule.IsEnabled = true;
                    rule.OverrideSeverity = Severity.Error;
                }
                break;

            case RuleProfile.Relaxed:
                foreach (var rule in _rules)
                {
                    rule.IsEnabled = true;
                    if (rule.DefaultSeverity == Severity.Info)
                        rule.OverrideSeverity = Severity.Warning;
                }
                break;

            case RuleProfile.Accessibility:
                foreach (var rule in _rules)
                {
                    rule.IsEnabled = true;
                    if (rule.RuleId.StartsWith("A11y", StringComparison.OrdinalIgnoreCase)
                        || rule.RuleId.StartsWith("L", StringComparison.OrdinalIgnoreCase))
                    {
                        if (rule.DefaultSeverity != Severity.Error)
                            rule.OverrideSeverity = Severity.Warning;
                    }
                    else
                    {
                        rule.IsEnabled = rule.RuleId.StartsWith("A11y", StringComparison.OrdinalIgnoreCase);
                    }
                }
                break;

            case RuleProfile.Performance:
                foreach (var rule in _rules)
                {
                    rule.IsEnabled = true;
                    if (rule.RuleId.StartsWith("PERF", StringComparison.OrdinalIgnoreCase))
                    {
                        if (rule.DefaultSeverity == Severity.Info)
                            rule.OverrideSeverity = Severity.Warning;
                    }
                    else if (!rule.RuleId.StartsWith("L", StringComparison.OrdinalIgnoreCase))
                    {
                        rule.IsEnabled = false;
                    }
                }
                break;

            case RuleProfile.LayoutOnly:
                foreach (var rule in _rules)
                {
                    rule.IsEnabled = rule.RuleId.StartsWith("L", StringComparison.OrdinalIgnoreCase);
                    rule.OverrideSeverity = null;
                }
                break;

            case RuleProfile.Ux:
                foreach (var rule in _rules)
                {
                    var inScope = rule.RuleId.StartsWith("UX", StringComparison.OrdinalIgnoreCase)
                        || rule.RuleId.StartsWith("A11y", StringComparison.OrdinalIgnoreCase)
                        || rule.RuleId.StartsWith("L", StringComparison.OrdinalIgnoreCase);
                    rule.IsEnabled = inScope;
                    if (inScope && !rule.RuleId.StartsWith("UX", StringComparison.OrdinalIgnoreCase)
                        && rule.DefaultSeverity != Severity.Error)
                        rule.OverrideSeverity = Severity.Warning;
                }
                break;
        }

        return this;
    }

    /// <summary>
    /// Apply include/exclude patterns to filter which rules are enabled.
    /// Patterns support glob: "*" = anything, "?" = single char.
    /// </summary>
    public RuleRegistry ApplyFilter(string? includePattern = null, string? excludePattern = null)
    {
        _filter = new RuleFilter(includePattern, excludePattern);
        return this;
    }

    /// <summary>
    /// Disable all rules matching a pattern.
    /// </summary>
    public RuleRegistry ExcludeRules(string excludePattern)
    {
        _filter = new RuleFilter(null, excludePattern);
        return this;
    }

    /// <summary>
    /// Enable only rules matching a pattern (disable everything else).
    /// </summary>
    public RuleRegistry IncludeOnly(string includePattern)
    {
        _filter = new RuleFilter(includePattern, null);
        return this;
    }

    /// <summary>
    /// Override the severity for a specific rule.
    /// </summary>
    public RuleRegistry SetSeverity(string ruleId, Severity severity)
    {
        var rule = _rules.FirstOrDefault(r => string.Equals(r.RuleId, ruleId, StringComparison.OrdinalIgnoreCase));
        if (rule != null)
        {
            rule.OverrideSeverity = severity;
        }

        return this;
    }

    /// <summary>
    /// Execute all enabled rules and collect issues.
    /// </summary>
    public IReadOnlyList<LayoutIssue> Execute(RuleContext context)
    {
        var issues = new List<LayoutIssue>();

        foreach (var rule in Enabled)
        {
            try
            {
                var ruleIssues = rule.Check(context);
                if (ruleIssues != null)
                {
                    foreach (var issue in ruleIssues)
                    {
                        if (rule.OverrideSeverity.HasValue)
                        {
                            issue.Severity = rule.OverrideSeverity.Value;
                        }

                        issues.Add(issue);
                    }
                }
            }
            catch (Exception ex)
            {
                issues.Add(LayoutIssue.Create(
                    ruleId: rule.RuleId,
                    ruleName: rule.RuleName,
                    severity: Severity.Warning,
                    detail: $"Rule execution error: {ex.Message}"));
            }
        }

        return issues;
    }

    /// <summary>
    /// Execute specific rules only.
    /// </summary>
    public IReadOnlyList<LayoutIssue> Execute(RuleContext context, IEnumerable<string> ruleIds)
    {
        var ruleIdsSet = new HashSet<string>(ruleIds, StringComparer.OrdinalIgnoreCase);
        var contextCopy = new RuleContext(context.Controls, context.FormSize, context.DpiX, context.DpiY, context.RenderTimeMs, this);
        // Copy extensions (screenshot, formInfo, ...) or extension-backed rules silently degrade here.
        foreach (var (key, value) in context.Extensions)
            contextCopy.SetExtension(key, value);

        var issues = new List<LayoutIssue>();

        foreach (var rule in _rules.Where(r => ruleIdsSet.Contains(r.RuleId) && r.IsEnabled))
        {
            try
            {
                var ruleIssues = rule.Check(contextCopy);
                if (ruleIssues != null)
                {
                    foreach (var issue in ruleIssues)
                    {
                        if (rule.OverrideSeverity.HasValue)
                        {
                            issue.Severity = rule.OverrideSeverity.Value;
                        }

                        issues.Add(issue);
                    }
                }
            }
            catch (Exception ex)
            {
                issues.Add(LayoutIssue.Create(
                    ruleId: rule.RuleId,
                    ruleName: rule.RuleName,
                    severity: Severity.Warning,
                    detail: $"Rule execution error: {ex.Message}"));
            }
        }

        return issues;
    }

    /// <summary>
    /// Clear all registered rules.
    /// </summary>
    public void Clear()
    {
        _rules.Clear();
        _filter = null;
    }

    /// <summary>
    /// Get the count of enabled rules.
    /// </summary>
    public int EnabledCount => Enabled.Count;

    /// <summary>
    /// Get the total count of registered rules.
    /// </summary>
    public int TotalCount => _rules.Count;
}
