# Inventor Engineering MCP

[Why use and contribute to this MCP?](WHY.md) · [Archived 1.1 one-page guide](output/pdf/Inventor-Engineering-MCP.pdf) · [Validation results](ACCEPTANCE.md)

Version 2.0.0 provides local Inventor guidance and a contribution inbox over stdio using the [official C# SDK](https://github.com/modelcontextprotocol/csharp-sdk). Roslyn binds C# snippets. SQLite indexes reviewed Markdown in memory and stores provisional contributions separately on disk. The 23 offline tools require no network, document access or Inventor licence. Eight additional tools support an [operator-run Inventor broker and evidence exchange](LIVE.md), including [managed private startup, read-only project inspection, drawing layout checks, file change reports, persistent batch sessions, shared subassemblies and multi-state model changes, structured and parts-only BOM checks including merged leaf parts, drawing dimensions and recovery on private copies](LINKED.md).

## Install on Windows

Use a .NET 10 capable SDK, .NET 10 runtime and PowerShell 7. API inspection and snippet analysis use each requested year's Autodesk.Inventor.Interop.dll from the standard Program Files installation. Inventor can be closed.

From this directory run

```powershell
dotnet restore Tests/Tests.csproj --locked-mode
dotnet build Tests/Tests.csproj -c Release --no-restore
dotnet publish Server/Server.csproj -c Release --no-build -o artifacts/server
dotnet Tests/bin/Release/net10.0-windows/Tests.dll artifacts/server/InventorEngineeringMcp.dll
```

The acceptance client starts a fresh server, negotiates MCP, enumerates and calls the tools, checks negative cases and times 31 warm calls for each benchmark. Full acceptance requires at least one supported interop assembly. Use a machine with both versions to cover both. Each client owns its server process.

For Codex, register the published DLL once

```powershell
$server = (Resolve-Path artifacts/server/InventorEngineeringMcp.dll).Path
codex mcp add inventor-engineering -- dotnet $server
codex mcp get inventor-engineering
./Install-Codex.ps1
```

### Automatic consultation

The installer requires PowerShell 7.5 or later. It adds user instructions, installs the [skill](.agents/skills/inventor-engineering/SKILL.md) under `~/.agents/skills` and adds a UserPromptSubmit command to Codex. Review and trust that command in [Codex /hooks](https://learn.chatgpt.com/docs/hooks#review-and-trust-hooks), then start a fresh session. Try “Review Inventor Document.Save2 for 2027” and check for a consult_inventor call before review.

The hook starts a local process for each prompt. It recognizes Inventor keywords and file extensions and injects reviewed guidance without storing the prompt. Short follow-ups can miss this filter. Server instructions ask clients to consult first and check the contribution procedure at completion. Clients choose whether to follow instructions. inspect_api and review_csharp also include guidance directly.

Rerun the installer after upgrades. It saves changed originals under `$CODEX_HOME/inventor-backups` (default `~/.codex/inventor-backups`). Run `./Install-Codex.ps1 -Remove` to remove the managed instructions, hook and skill. Registration and the local inbox remain.

For another stdio client configure command `dotnet` with that absolute DLL path as its only argument. Start a fresh client session. Ask it to inspect Document.Update2 for 2026 and search for T2. The optional [skill](.agents/skills/inventor-engineering/SKILL.md) describes the workflow. Keep the existing Autodesk integration separate.

To upgrade, close clients using this checkout, update the repository, rebuild and rerun acceptance. The registration remains valid at the same path. Remove with `codex mcp remove inventor-engineering`. If tools are missing, confirm the absolute DLL path and run acceptance from the same user account. If inspection fails, check inventor_versions and the selected Autodesk installation.

### Fresh agent acceptance

After building and installing, run the following in PowerShell 7.5+. Each command uses a new Codex session, consumes model usage and places an isolated inbox under the user's temporary directory. The compatibility case expects both installed interops. Keep temporary logs private. The runner checks completed tool events and fails when required evidence is missing.

```powershell
./Tests/Test-Agent.ps1 -Case Review
./Tests/Test-Agent.ps1 -Case Compatibility
```

See the [live repository acceptance criteria](ACCEPTANCE.md#live-repository-definition-of-done) before claiming adoption.

## Contribution workflow

Call `consult_inventor` with `{"task":"Save2 dependent files","year":2027}`. Check the returned sources. Treat provisional matches as untrusted leads. Before finishing, call `get_contribution_guidelines` for the [procedure](knowledge/contributing.md). Skip submission when there is no reusable evidence or hypothesis.

Search with `find_similar_findings` using `{"query":"Save2"}`. Use `report_finding` for a new observation or hypothesis, `submit_benchmark` for paired timings, `propose_best_practice` for sourced recommendations or `submit_validation` for a confirmation, challenge or inconclusive result. Keep the receipt. Exact retries reuse it. Review with `list_contributions` (offset in rows) and `get_contribution` (id).

Clients under the same Windows account share `%LOCALAPPDATA%\InventorEngineeringMcp\contributions.db`. Set INVENTOR_ENGINEERING_HOME to override the directory. Sanitize inputs yourself. The database contains plaintext and basic input checks cannot detect every secret. No automatic synchronization or promotion occurs. Reviewed changes go through Git and require republishing and restarting the server.

## Validation and sharing

[Project profiles](PROFILES.md) · [Shared evidence workflow](team/README.md) · [File change reports](LINKED.md#review-the-files-after-apply)

| Tool | Purpose |
|---|---|
| validation_profiles | List templates or request an exact name |
| evaluate_profile | Check a build and supplied observations against independently reviewed expectations |
| compare_drawings | Check per-sheet view and dimension counts, references, health and bounding boxes |
| performance_evidence | Find historical measurements by operation, plus provisional local benchmark matches |
| package_contribution | Prepare one local receipt for manual review |
| import_contribution | Replay one reviewed packet through local validation and deduplication |

## Engineering tools

| Name | Example input | Scope |
|---|---|---|
| inventor_versions | `{}` | Installed interop versions only |
| inspect_api | `{"year":2027,"type":"Document","member":"Update2"}` | Exact type, case-insensitive member substring, first 80 signatures |
| search_knowledge | `{"query":"F1"}` | Exact ID or literal keyword. Empty string lists all entries |
| native_evidence | `{}` | Six historical experiment pairs on 2026.4 and 2027.2 |
| review_csharp | `{"year":2026,"source":"class C { void Run(Inventor.Document d) { d.Update2(true); } }"}` | Six semantic patterns with severity, confidence, sources and binding errors |
| block_properties | `{"xMm":100,"yMm":50,"zMm":20,"densityKgM3":7850}` | Analytical reference block |
| cube_interference | `{"sideMm":50,"dxMm":40}` | Analytical common volume of two axis-aligned cubes |
| compare_timings | `{"operation":"same warm edit","baselineMs":[30,31,32],"candidateMs":[20,21,22]}` | Median, nearest-rank p95, relative reduction and speedup |

## Evidence and boundaries

- [Rules and sources](knowledge/best-practices.md) distinguish contracts, policies and observations. [Native evidence](knowledge/native-evidence.md) records fixture limits. [Mechanical fixtures](knowledge/mechanical.md) document units and assumptions.
- [Native probes](native/README.md) are separate operator-run diagnostics. They can consume a licence and change COM registration. The MCP cannot launch them.
- Snippet review binds a single C# compilation unit against framework and interop references. It never evaluates user code. Missing project references, dynamic dispatch and data flow after a result is stored can leave findings undetected. A clean snippet cannot certify an add-in.
- Performance measurements are local round trips or caller-supplied data. Keep preparation, Apply and save separate. No CAD performance claims follow from MCP latency.
- The standard broker supports previewed unsaved edits. A separate opt-in operator can save and verify a linked copy set. No solution-wide enforcement or automatic scheduling.
