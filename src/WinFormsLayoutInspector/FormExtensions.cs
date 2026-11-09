using System.Windows.Forms;

namespace WinFormsLayoutInspector;

/// <summary>
/// Safe invocation helper for cross-thread Windows Forms calls.
/// </summary>
public static class FormExtensions
{
    public static void InvokeOrDispatch(this Form form, Action action)
    {
        if (form.IsDisposed)
            return;

        try
        {
            if (form.InvokeRequired)
                form.Invoke(action);
            else
                action();
        }
        catch
        {
            // Form may already be disposed during shutdown
        }
    }
}
