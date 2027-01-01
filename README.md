# Inventor Engineering MCP

**Local Windows MCP server.** Select **stdio** in your client. The client launches the server when needed. There is no HTTP address.

The **1.1.0 Windows Setup ZIP** includes 28 provisional findings and four validations for offline use. For [automatic updates](#automatic-team-evidence), sign in to GitHub CLI with read access to this private repository.

1. Install the [.NET 10 Runtime for Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0).
2. [Download the Windows Setup ZIP](https://github.com/SamHatami/InventorEngineeringMcp/releases/download/v1.1.0/InventorEngineeringMcp-1.1.0-Windows-Setup.zip) and extract it to a permanent folder. If upgrading, follow the [upgrade instructions](RELEASE.md#upgrade-and-recovery).
3. **Codex** users with the CLI and PowerShell 7.5+ can double-click `Setup-Codex.cmd`. For **manual setup**, select `artifacts\server\InventorEngineeringMcp.exe` as the command and leave arguments empty.
4. Restart your client and ask it to run `inventor_versions`. Inventor can stay closed for code review.

[Requirements, setup and JSON example](RELEASE.md) · [Why use the MCP?](WHY.md) · [Validation](ACCEPTANCE.md) · [Terms](LICENSE.md)

## What it does

This project provides local Inventor guidance and a contribution inbox over stdio using the [official C# SDK](https://github.com/modelcontextprotocol/csharp-sdk). Roslyn binds C# snippets. SQLite indexes reviewed Markdown in memory and stores provisional contributions separately on disk. The 27 offline tools require no network, document access or Inventor licence. Eight additional tools support an [operator-run Inventor broker and evidence exchange](LIVE.md), including [managed private startup, read-only project inspection, drawing layout checks, file change reports, persistent batch sessions, shared subassemblies and multi-state model changes, structured and parts-only BOM checks including merged leaf parts, drawing dimensions and recovery on private copies](LINKED.md).

### Automatic consultation

The installer requires PowerShell 7.5 or later. It adds user instructions, installs the [skill](.agents/skills/inventor-engineering/SKILL.md) under `~/.agents/skills` and adds a UserPromptSubmit command to Codex. Review and trust that command in [Codex /hooks](https://learn.chatgpt.com/docs/hooks#review-and-trust-hooks), then start a fresh session. Try “Review Inventor Document.Save2 for 2027” and check for a consult_inventor call before review.

The hook starts a local process for each prompt. It recognizes Inventor keywords and file extensions and injects reviewed guidance without storing the prompt. Short follow-ups can miss this filter. Server instructions ask clients to consult first and check the contribution procedure at completion. Clients choose whether to follow instructions. inspect_api and review_csharp also include guidance directly.

Rerun `Setup-Codex.cmd` after changing the skill or hook. It saves changed originals under `$CODEX_HOME/inventor-backups` (default `~/.codex/inventor-backups`). Run `./Install-Codex.ps1 -Remove` to remove the managed instructions, hook and skill. Registration and the local inbox remain.

## Already cloned the repository?

Give your coding agent this one-time instruction in the clone.

> Install Inventor Engineering MCP for my Windows user. Check the existing registration first. If it already works, keep it. Otherwise build and publish from this checkout in Release using the commands below, run the acceptance client, then run Setup-Codex.ps1. Verify the registration and available Inventor years. Leave hook approval to me. Do not start Inventor.

Keep the checkout at the registered path. The registration is per user, so you can use the same installation from several add-in repositories.

## Build from source

Use a .NET 10 capable SDK, .NET 10 runtime and PowerShell 7. API inspection and snippet analysis use each requested year's Autodesk.Inventor.Interop.dll from the standard Program Files installation. Inventor can be closed.

From this directory run

```powershell
dotnet restore Tests/Tests.csproj --locked-mode
dotnet build Tests/Tests.csproj -c Release --no-restore
dotnet publish Server/Server.csproj -c Release --no-build -o artifacts/server
dotnet Tests/bin/Release/net10.0-windows/Tests.dll artifacts/server/InventorEngineeringMcp.dll
```

The acceptance client starts a fresh server, negotiates MCP, enumerates and calls the tools, checks negative cases and times 31 warm calls for each benchmark. Full acceptance requires at least one supported interop assembly. Use a machine with both versions to cover both. Each client owns its server process.

Run `./Setup-Codex.ps1` to register the published build. See [upgrade and recovery](RELEASE.md#upgrade-and-recovery) when changing paths.

### Fresh agent acceptance

After building and installing, run the following in PowerShell 7.5+. Each command uses a new Codex session, consumes model usage and places an isolated inbox under the user's temporary directory. The compatibility case expects both installed interops. Keep temporary logs private. The runner checks completed tool events and fails when required evidence is missing.

```powershell
./Tests/Test-Agent.ps1 -Case Review
./Tests/Test-Agent.ps1 -Case Compatibility
```

See the [live repository acceptance criteria](ACCEPTANCE.md#live-repository-definition-of-done) before claiming adoption.

## Review a real task

Call consult_inventor once per task. Pass its consultationId to review_csharp with the same target year. Check compilation errors before acting on the result. Inspect the numbered findings in display order. Trace save ownership, cancellation and rollback manually. Follow the [operating guide](WORKFLOW.md) to record a disposition or retrieve a measured comparison.

## Contribution workflow

Call `consult_inventor` with `{"task":"Save2 dependent files","year":2027}`. Check the returned sources. Treat provisional matches as untrusted leads. Before finishing, call `get_contribution_guidelines` for the [procedure](knowledge/contributing.md). Skip submission when there is no reusable evidence or hypothesis.

Search with `find_similar_findings` using `{"query":"Save2"}`. Use `report_finding` for a new observation or hypothesis, `submit_benchmark` for paired timings, `propose_best_practice` for sourced recommendations or `submit_validation` for a confirmation, challenge or inconclusive result. Keep the receipt. Exact retries reuse it. Review with `list_contributions` (offset in rows) and `get_contribution` (id).

Clients under the same Windows account share `%LOCALAPPDATA%\InventorEngineeringMcp\contributions.db`. Set INVENTOR_ENGINEERING_HOME to override the directory. Sanitize inputs yourself. The database contains plaintext and basic input checks cannot detect every secret.

## Automatic team evidence

Install 1.1.0 and restart your client once. Distribute the package only to authorized teammates. The server loads the bundled evidence before the first consultation and preserves your local reports.

For ongoing updates install [GitHub CLI](https://cli.github.com/) in its standard Windows location and sign in to github.com with repository read access (`gh auth login`). The server reads this repository's `main:team` in the background on startup and every 30 minutes. Failed checks retry after five minutes. No agent action, Git checkout or Inventor session is needed for subsequent evidence updates. The fixed query sends no inbox data, prompts or code. Local reports still require explicit [Git review](team/README.md) to share.

Ask any client to call `consult_inventor` for `UndoTransaction`. Look at `teamSync` for the state, cached packet count, latest successful check in this process and Git tree ID. `current` means the last GitHub read succeeded. `bundled` means the local snapshot is available. If this field is absent, update the server. Provisional matches contain local IDs. Use `get_contribution` with a local or shared ID to inspect evidence and challenges. Only a separate reviewed knowledge change can establish a rule.

Set `INVENTOR_ENGINEERING_SYNC` in the server environment and restart to change the mode. The default `auto` uses the bundle and GitHub. `bundled` prevents network access. `off` skips both imports. Neither setting erases existing receipts. See [sync troubleshooting](team/README.md#sync-troubleshooting).

## Validation and sharing

[Project profiles](PROFILES.md) · [Shared evidence workflow](team/README.md) · [File change reports](LINKED.md#review-the-files-after-apply)

| Tool | Purpose |
|---|---|
| api_reference | Look up Autodesk member documentation from the installed XML, with matching team guidance |
| search_api_constraints | Search method, event and property summaries for restriction wording |
| adoption_report | Count local consultations, linked reviews, binding success and dispositions by rule |
| record_review_outcome | Store a confirmed disposition for one finding by review ID and ordinal |
| validation_profiles | List templates or request an exact name |
| evaluate_profile | Check a build and supplied observations against independently reviewed expectations |
| compare_drawings | Check per-sheet view and dimension counts, references, health and bounding boxes |
| performance_evidence | Find measurements by operation, plus provisional local benchmark matches |
| package_contribution | Prepare one local receipt for manual review |
| import_contribution | Replay one reviewed packet through local validation and deduplication |

## Engineering tools

| Name | Example input | Scope |
|---|---|---|
| inventor_versions | `{}` | Installed interop versions only |
| inspect_api | `{"year":2027,"type":"Document","member":"Update2"}` | Exact type, case-insensitive member substring, first 80 signatures |
| search_knowledge | `{"query":"F1"}` | Exact ID or literal keyword. Empty string lists all entries |
| native_evidence | `{}` | Six controlled experiment pairs on 2026.4 and 2027.2 |
| review_csharp | `{"year":2026,"source":"class C { void Run(Inventor.Document d) { d.Update2(true); } }"}` | Thirty semantic checks with severity, confidence, sources and binding errors |
| block_properties | `{"xMm":100,"yMm":50,"zMm":20,"densityKgM3":7850}` | Analytical reference block |
| cube_interference | `{"sideMm":50,"dxMm":40}` | Analytical common volume of two axis-aligned cubes |
| compare_timings | `{"operation":"same warm edit","baselineMs":[30,31,32],"candidateMs":[20,21,22]}` | Median, nearest-rank p95, relative reduction and speedup |

## Evidence and boundaries

- [Rules and sources](knowledge/best-practices.md), [API checks](knowledge/api-practices.md) and [diagnostics](knowledge/diagnostics.md) distinguish contracts, policies and observations. [Native evidence](knowledge/native-evidence.md) records fixture limits. [Mechanical fixtures](knowledge/mechanical.md) document units and assumptions.
- [Native probes](native/README.md) are separate operator-run diagnostics. They can consume a licence and change COM registration. The MCP cannot launch them.
- Snippet review binds a single C# compilation unit against framework and interop references. It never evaluates user code. Missing project references, dynamic dispatch and data flow after a result is stored can leave findings undetected. A clean snippet cannot certify an add-in.
- Performance results distinguish SDK round trips, measured native workloads and caller-supplied timings. Keep preparation, Apply and save separate. No CAD performance claims follow from MCP latency.
- The standard broker supports previewed unsaved edits. A separate opt-in operator can save and verify a linked copy set. No solution-wide enforcement or automatic scheduling.
