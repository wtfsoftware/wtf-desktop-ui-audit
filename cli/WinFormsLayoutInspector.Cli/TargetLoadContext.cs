using System.Reflection;
using System.Runtime.Loader;

namespace WinFormsLayoutInspector.Cli;

/// <summary>
/// Loads the target (user) assembly outside the default context so wrong-version
/// dependencies next to the target DLL cannot poison the CLI's own assemblies.
/// </summary>
internal sealed class TargetLoadContext : AssemblyLoadContext
{
    private readonly string _probeDir;

    public TargetLoadContext(string probeDir) : base(isCollectible: true)
    {
        _probeDir = probeDir;
    }

    protected override Assembly? Load(AssemblyName name)
    {
        // Contracts already loaded by the CLI (WinForms, WinFormsLayoutInspector) must
        // resolve to Default so type identity is preserved.
        foreach (var loaded in Default.Assemblies)
            if (loaded.GetName().Name == name.Name)
                return null;

        var path = Path.Combine(_probeDir, name.Name + ".dll");
        return File.Exists(path) ? LoadFromAssemblyPath(path) : null;
    }
}
