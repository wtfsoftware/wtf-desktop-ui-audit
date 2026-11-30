<!-- gitnexus:start -->
# GitNexus — Code Intelligence

This project is indexed by GitNexus as **wtf-desktop-ui-audit** (4495 symbols, 12984 relationships, 270 execution flows).

> Index stale? Run `node .gitnexus/run.cjs analyze --index-only` from the project root — it auto-selects an available runner. No `.gitnexus/run.cjs` yet? Bootstrap with `npx`, `bunx`, or `pnpm dlx` — e.g. `bunx gitnexus@latest analyze` (npm 11 npx crash; #1939).

## Always Do

- **MUST run impact before editing.** Use `impact({target: "symbolName", direction: "upstream"})` or `node .gitnexus/run.cjs impact "symbolName" --direction upstream --repo .`; report callers, processes, and risk. Never substitute grep for graph analysis.
- **MUST analyze graph changes before committing.** Use `detect_changes({scope: "all"})` (MCP) or `node .gitnexus/run.cjs detect-changes --scope all --repo .` (CLI fallback). `partial: true` or `truncated: true` is not a clean check — a zero means unseen, not unaffected; re-run it. For regression review: `detect_changes({scope: "compare", base_ref: "main"})` or `node .gitnexus/run.cjs detect-changes --scope compare --base-ref "main" --repo .`.
- MUST warn on HIGH/CRITICAL `risk` pre-edit; never use `riskSharedAxes` to waive a HIGH/CRITICAL `risk` warning. Compare File/symbol: MCP File omits axes; Graph-RAG expands File.
- **MUST treat `risk: UNKNOWN` as unresolved, not as low.** An empty caller set is not evidence the symbol is unused — it can also mean the callers are not resolvable by the index (plain-object property access, dynamic dispatch, cross-language calls). `impact` pairs `UNKNOWN` with a `riskNote` saying so. Confirm with a text search before treating the symbol as safe to change or delete; do not proceed on the strength of a zero.
- **MUST use `query({search_query: "concept"})` for concepts/flows, `context({name: "symbolName"})` for a named symbol, or `impact` for blast radius, on read-only callers, dependencies, imports, or execution flow.** Graph first; text search only for empty/`UNKNOWN`/literals.
- For security review, `explain({target: "fileOrSymbol"})` lists taint findings (source→sink flows; needs `analyze --pdg`).

## Never Do

- NEVER edit a function, class, or method before MCP/CLI impact analysis.
- NEVER ignore HIGH or CRITICAL risk warnings from impact analysis, and never read `UNKNOWN` as an all-clear — it means the walk could not answer, which is the one verdict that requires confirming by other means.
- NEVER rename symbols with find-and-replace — use `rename` which understands the call graph.
- NEVER commit before MCP/CLI graph change analysis.

## Resources

| Resource | Use for |
| --- | --- |
| `gitnexus://repo/wtf-desktop-ui-audit/context` | Codebase overview, check index freshness |
| `gitnexus://repo/wtf-desktop-ui-audit/clusters` | All functional areas |
| `gitnexus://repo/wtf-desktop-ui-audit/processes` | All execution flows |
| `gitnexus://repo/wtf-desktop-ui-audit/process/{name}` | Step-by-step execution trace |

## CLI

| Task | Read this skill file |
| --- | --- |
| Understand architecture / "How does X work?" | `.claude/skills/gitnexus-exploring/SKILL.md` |
| Blast radius / "What breaks if I change X?" | `.claude/skills/gitnexus-impact-analysis/SKILL.md` |
| Trace bugs / "Why is X failing?" | `.claude/skills/gitnexus-debugging/SKILL.md` |
| Rename / extract / split / refactor | `.claude/skills/gitnexus-refactoring/SKILL.md` |
| Tools, resources, schema reference | `.claude/skills/gitnexus-guide/SKILL.md` |
| Index, status, clean, wiki CLI commands | `.claude/skills/gitnexus-cli/SKILL.md` |

<!-- gitnexus:end -->

<!-- wtf-desktop-ui-audit:start -->
## wtf-desktop-ui-audit - layout verification loop

After editing `*Form*.cs`, `*.Designer.cs`, or `*.xaml` in this app:

1. Rebuild the target app (`dotnet build`).
2. `wtf-desktop-ui-audit check <app.dll> --format summary` - scope with `--form Foo,Bar` or `--changed`;
   `--format json` carries the agent-contract block (stable finding keys, counts, nextActions).
3. Mechanical fixes: `wtf-desktop-ui-audit fix <file-or-dir> --diff` first - it prints a unified diff
   and writes nothing until `--apply`; show the human the diff before applying.
4. Before committing: `wtf-desktop-ui-audit check <app.dll> --baseline .layoutguard/baseline.json`
   - exit 1 only on issues ADDED vs the baseline (first run captures it). With the
   `"baseline"` key in `.layoutguard.json`, a plain `check` gates automatically.
   After fixing errors, show the human the printed diff, then re-take with
   `--update-baseline --note "<why this baseline change is intentional>"` (every re-take is
   journaled with its sha256 to `baseline.log` next to the baseline).

Notes: `--fail-on error` gates only on errors (default fails on any issue);
`wtf-desktop-ui-audit rules` maps every rule ID to its prescription; `wtf-desktop-ui-audit doctor`
diagnoses environment problems. If `.layoutguard.json` exists here, `wtf-desktop-ui-audit
check` is this repository's check command (it overrides stack defaults).
<!-- wtf-desktop-ui-audit:end -->
