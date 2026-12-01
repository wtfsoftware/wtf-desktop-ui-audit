# MASTER plan — wtf-desktop-ui-audit

Session ledger: every finding, deferred fix and disproven claim, with source and estimate.
The authoritative product roadmap stays in [PLAN.md](../../PLAN.md); this file tracks work
found while doing other work.

## Done

| Source | Item | Ref |
|--------|------|-----|
| Publish | Repo `wtfsoftware/wtf-desktop-ui-audit` public; `master` pushed; annotated tag `v2.0.0`; GitHub Release with `wtf-desktop-ui-audit-v2.0.0-win-x64.zip` built by the release-cli workflow (green) | `068944e..1996634` |
| Publish | `v2.1.0` released: `master` = `0b86b7f` pushed and read back via `ls-remote`, annotated tag peeled to the same commit; tag CI green x3 (Release CLI zip `wtf-desktop-ui-audit-v2.1.0-win-x64.zip` on the GitHub Release, Publish to NuGet behind the secret guard, Build/Test/Layout Check); GitNexus index rebuilt to `0b86b7f` | `fe08c7f..0b86b7f` |
| Global surfaces | MCP key `layoutguard` -> `wtf-desktop-ui-audit` (server live under new name); PATH shim `wtf-desktop-ui-audit.cmd` added, `layoutguard.cmd` kept forwarding until consumers update; repo skill regenerated via `init --agents`, stale `.opencode/skills/layoutguard` deleted | 2026-11-30 |
| CI hygiene | `publish.yml`: NuGet push step guarded by `if: env.NUGET_KEY != ''` fed from job `env` so a tag run without the secret is green (zip is the default distribution). A job-level `if: ${{ secrets.X != '' }}` is an INVALID expression (secrets context forbidden in job `if`): GitHub skips scheduling and records a failed zero-job run named after the workflow file path — the two red `publish.yml` "runs" on `master` were that parse failure, the step-guard version produces none | `1996634` |
| Avalonia spike | Chrome criterion made precise (`TemplatedParent != null`), `TextBlock` text maps to a name (A11y002 FPs) | `eb85a76` |
| Rename task | LayoutGuard -> wtf-desktop-ui-audit: namespaces/projects/packages, CLI command, MCP name, AGENTS markers (legacy `layoutguard:*` markers still recognised and replaced in place), report identity kebab; config `.layoutguard.json`, state dir `.layoutguard/`, rule IDs and public type names kept | `b14279e` |
| Style task | Report identity stamped everywhere from one source (`Reporters.ToolInfo`): `tool`/`toolVersion` in report.json, SARIF `driver.name/version/informationUri`, GitLab `tools`; versions 1.2.0 -> 2.0.0; README restructured in the web-sibling style (reports/exit codes, versioning, cross-link); CHANGELOG 2.0.0 | this commit |

## Pending

| Source | Item | Estimate |
|--------|------|----------|
| Publish | Tag-registration race at first publish: pushing a tag in the same breath as the repo's first branch push triggers no tag workflow (tag workflows are evaluated against the default branch, which had nothing registered yet). Fixed by re-pushing the tag after `master` carried the workflows; `v2.0.0` GitHub Release (zip) is green. Residual cosmetic: the red "Publish to NuGet" check on tag v2.0.0 ran the pre-guard `publish.yml` (commit `068944e`, no NuGet secret) — the guard (`1996634`) applies from the next tag; do not re-run it | — |
| Rename task | External consumers still naming `layoutguard`/`LayoutGuard`: `dynamic` repo (`.github/workflows/ci.yml`, Makefile, AGENTS.md), `DrumTech/AGENTS.md`, `cidpistart` harness `C:\TEMP\opencode\lg-harness` (`ProjectReference` to `LayoutGuard.Wpf` -> `Wtf.DesktopUiAudit.Wpf`). Record the row in each repo's own plan too | S |
| Rename task | Checkout folder renamed `WinFormsLayoutInspector` → `wtf-desktop-ui-audit` after the old-path MCP child processes were stopped (the PEB-cwd race never needed: with holders gone `Rename-Item` just works). GitNexus storage refused the moved folder ("foreign" identity) — deleting the gitignored `.gitnexus` and a full `analyze` rebuilt it at the new path; shims, MCP config path and repo gitnexus block refreshed; Release build and exe serve from the new path (`--version` 2.0.0) | 2026-11-30 |
| Style task | Report-contract alignment with the web sibling (per consult verdict: do NOT merge rule code families, only align contract). Done: kebab tool identity, `toolVersion`, SARIF `informationUri`. Decided against: web's exit 2 (usage) / 130 (cancel) — desktop merges usage errors into 1; changing that is a breaking shift with no consumer need | — |
| Style task | Web sibling README action sample reference to a nonexistent `@v1` — disproven: the sample uses `@main` with a "pin a release tag" note; nothing to fix | — |
| Distribution | winget manifest + NuGet for Analyzers: zip needs manual PATH; `dotnet tool` blocked by NETSDK1146 (net8.0-windows); analyzers on NuGet = WFL rules red-squiggling in the IDE without CI — the organic adoption vector | S–M |
| Accuracy evidence | 1482 unit tests prove no self-regression, not the FP rate on foreign apps (fonts, DPI, themes, high-contrast). Run on several real WinForms/WPF apps, publish the FP/FN matrix; add a template repo with a proven CI workflow as the install on-ramp | M |
| Framework honesty | WPF (37 tests, WPF00x) and Avalonia (15 tests, AVAL00x) are far behind WinForms (1482 tests, 6 rule families) — either a parity roadmap or an explicit "WinForms GA, WPF/Avalonia preview" label in README | S |
| CI hygiene | Dependabot PRs (MSTest 4.x bump) sit red on `Build, Test & Layout Check` — red PRs read as an abandoned repo; triage: bump-and-fix or close with a reason | S |
| Agent contract | Cross-repo design approved track: `agent-contract v1` lives in the web repo — `docs/plans/2026-12-01-agent-contract-design.md` (normalized finding + stable key + nextActions in report.json/MCP, fix diff-by-default, `$GITHUB_STEP_SUMMARY` machine block, baseline note-journal, NuGet analyzers, winget manifest). Desktop rows 1–6 of its rollout plan are this repo's 2.1.0 scope | see design |
| Agent contract | 2.1.0 implemented: contract core + schema pin + `StepSummary` (web-sibling format), CLI `fix --diff/--apply` and `check --baseline` journal, MCP `fix.apply` gated, skill/AGENTS synced; 24 mutation-killer tests (diff LCS branches, hunk windows after emit, contract markdown pins). Mutation gate green: scoped Stryker run6 = 100.00% (AgentContract 154/154, UnifiedDiff 151 killed + 7 timeout, 1 per-mutation disable for the provably equivalent sentinel break). Equivalent mutants removed structurally, not suppressed: the diff loop no longer starts with a provable no-op first iteration, so the seed-window mutants are killed by existing tests | 2026-12-01 |
