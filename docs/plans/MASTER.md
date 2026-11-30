# MASTER plan — wtf-desktop-ui-audit

Session ledger: every finding, deferred fix and disproven claim, with source and estimate.
The authoritative product roadmap stays in [PLAN.md](../../PLAN.md); this file tracks work
found while doing other work.

## Done

| Source | Item | Ref |
|--------|------|-----|
| Avalonia spike | Chrome criterion made precise (`TemplatedParent != null`), `TextBlock` text maps to a name (A11y002 FPs) | `eb85a76` |
| Rename task | LayoutGuard -> wtf-desktop-ui-audit: namespaces/projects/packages, CLI command, MCP name, AGENTS markers (legacy `layoutguard:*` markers still recognised and replaced in place), report identity kebab; config `.layoutguard.json`, state dir `.layoutguard/`, rule IDs and public type names kept | `b14279e` |
| Style task | Report identity stamped everywhere from one source (`Reporters.ToolInfo`): `tool`/`toolVersion` in report.json, SARIF `driver.name/version/informationUri`, GitLab `tools`; versions 1.2.0 -> 2.0.0; README restructured in the web-sibling style (reports/exit codes, versioning, cross-link); CHANGELOG 2.0.0 | this commit |

## Pending

| Source | Item | Estimate |
|--------|------|----------|
| Rename task | Publish: repo has no remote — create `wtfsoftware/wtf-desktop-ui-audit`, push `master`, annotated tag `v2.0.0`; the `release-cli` workflow builds and attaches the win-x64 zip itself. Action sample pins `@v2.0.0`: a mutable `@v2` major tag would need hand-moving every major and would re-trigger the tag workflow into a duplicate release | S |
| Rename task | Global MCP wiring: `~/.config/opencode/opencode.json` mcp key `layoutguard` -> `wtf-desktop-ui-audit`, command path -> `cli\Wtf.DesktopUiAudit.Cli\bin\Release\net8.0-windows\Wtf.DesktopUiAudit.Cli.exe` (needs the Release build) | XS |
| Rename task | PATH shim `~/.local/bin/layoutguard.cmd` -> `wtf-desktop-ui-audit.cmd` pointing at the new Release exe; delete the old shim | XS |
| Rename task | Regenerate the repo-local agent skill after the Release build (`wtf-desktop-ui-audit init --agents`) and delete the stale gitignored `.opencode/skills/layoutguard/` (its content still documents the old command) | XS |
| Rename task | External consumers still naming `layoutguard`/`LayoutGuard`: `dynamic` repo (`.github/workflows/ci.yml`, Makefile, AGENTS.md), `DrumTech/AGENTS.md`, `cidpistart` harness `C:\TEMP\opencode\lg-harness` (`ProjectReference` to `LayoutGuard.Wpf` -> `Wtf.DesktopUiAudit.Wpf`). Record the row in each repo's own plan too | S |
| Rename task | Rename the checkout folder `WinFormsLayoutInspector` -> `wtf-desktop-ui-audit` and rebuild the GitNexus index (index already named `wtf-desktop-ui-audit`). If a locked folder blocks the rename (MCP child holds cwd), the verified workaround: re-materialize from origin at the target path | S |
| Style task | Report-contract alignment with the web sibling (per consult verdict: do NOT merge rule code families, only align contract). Done: kebab tool identity, `toolVersion`, SARIF `informationUri`. Decided against: web's exit 2 (usage) / 130 (cancel) — desktop merges usage errors into 1; changing that is a breaking shift with no consumer need | — |
| Style task | Web sibling README action sample says `uses: wtfsoftware/wtf-ui-audit@v1` — no `v1` tag existed before the rename work; verify against the web repo tags and fix the sample or create the major tag (row lives in the web MASTER) | XS |
