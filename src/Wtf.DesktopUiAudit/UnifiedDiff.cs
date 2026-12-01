namespace Wtf.DesktopUiAudit;

/// <summary>
/// Unified diff for fix previews (CLI `fix --diff`, MCP fix). Common prefix/suffix are
/// trimmed and only the changed middle runs through LCS — typical edits are small; a huge
/// middle is emitted as one replace block instead of an O(n*m) table. Output is LF,
/// git-style headers.
/// shortcut: no "\ No newline at end of file" marker (preview-grade, consumers read JSON);
/// upgrade when a machine parses the diff.
/// </summary>
public static class UnifiedDiff
{
    private const long MaxLcsCells = 4_000_000;

    /// <summary>Diff of two texts as one unified-diff string; "" when identical.</summary>
    public static string Text(string path, string before, string after, int context = 3)
    {
        var a = Split(before);
        var b = Split(after);
        int prefix = 0;
        while (prefix < a.Length && prefix < b.Length && a[prefix] == b[prefix]) prefix++;
        int suffix = 0;
        while (suffix < a.Length - prefix && suffix < b.Length - prefix
               && a[a.Length - 1 - suffix] == b[b.Length - 1 - suffix]) suffix++;

        var am = a[prefix..(a.Length - suffix)];
        var bm = b[prefix..(b.Length - suffix)];
        var middle = am.Length * (long)bm.Length > MaxLcsCells
            ? am.Select(l => (-1, l)).Concat(bm.Select(l => (1, l))).ToList()
            : Lcs(am, bm);

        var ops = a.Take(prefix).Select(l => (0, l)).Concat(middle)
            .Concat(a.Skip(a.Length - suffix).Select(l => (0, l))).ToList();
        if (!ops.Any(o => o.Item1 != 0)) return "";

        // Per-op line numbers on each side (keep counts on both, del only a, ins only b).
        var pos = new (int A, int B)[ops.Count];
        int ai = 0, bi = 0;
        for (int k = 0; k < ops.Count; k++)
        {
            pos[k] = (ai, bi);
            if (ops[k].Item1 <= 0) ai++;
            if (ops[k].Item1 >= 0) bi++;
        }

        var changes = Enumerable.Range(0, ops.Count).Where(k => ops[k].Item1 != 0).ToList();
        var sb = new System.Text.StringBuilder();
        sb.Append($"--- a/{path}\n+++ b/{path}\n");
        // seed with the first change's own window and skip that change: its iteration would always merge into exactly this window
        int s = Math.Max(0, changes[0] - context);
        int e = Math.Min(ops.Count, changes[0] + 1 + context);
        foreach (int k in changes.Skip(1).Append(int.MaxValue))
        {
            if (k != int.MaxValue && Math.Max(0, k - context) <= e)
            {
                e = Math.Min(ops.Count, k + 1 + context);
                continue;
            }
            int aStart = pos[s].A, bStart = pos[s].B;
            int aLen = ops.Skip(s).Take(e - s).Count(o => o.Item1 <= 0);
            int bLen = ops.Skip(s).Take(e - s).Count(o => o.Item1 >= 0);
            sb.Append($"@@ -{aStart + 1},{aLen} +{bStart + 1},{bLen} @@\n");
            for (int j = s; j < e; j++)
                sb.Append((char)(ops[j].Item1 switch { -1 => '-', 1 => '+', _ => ' ' })).Append(ops[j].Item2).Append('\n');
            // Stryker disable next-line all: int.MaxValue is the last element; dropping the break only runs dead assignments
            if (k == int.MaxValue) break;
            s = Math.Max(0, k - context);
            e = Math.Min(ops.Count, k + 1 + context);
        }
        return sb.ToString();
    }

    private static string[] Split(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

    private static List<(int, string)> Lcs(string[] a, string[] b)
    {
        int n = a.Length, m = b.Length;
        var dp = new int[n + 1, m + 1];
        for (int i = n - 1; i >= 0; i--)
            for (int j = m - 1; j >= 0; j--)
                dp[i, j] = a[i] == b[j] ? dp[i + 1, j + 1] + 1 : Math.Max(dp[i + 1, j], dp[i, j + 1]);
        var ops = new List<(int, string)>();
        int x = 0, y = 0;
        while (x < n && y < m)
        {
            if (a[x] == b[y]) { ops.Add((0, a[x])); x++; y++; }
            else if (dp[x + 1, y] >= dp[x, y + 1]) { ops.Add((-1, a[x])); x++; }
            else { ops.Add((1, b[y])); y++; }
        }
        while (x < n) ops.Add((-1, a[x++]));
        while (y < m) ops.Add((1, b[y++]));
        return ops;
    }
}
