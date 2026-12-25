# Inventor Engineering MCP

A local, read-only MCP server for Autodesk Inventor developers. The server communicates over standard input and output using the [official C# SDK](https://github.com/modelcontextprotocol/csharp-sdk). It uses Roslyn for C# binding and an in-memory SQLite index rebuilt from versioned Markdown at launch. No network calls, document access or Inventor licence are required during tool execution.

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
```

For another stdio client configure command `dotnet` with that absolute DLL path as its only argument. Start a fresh client session. Ask it to inspect Document.Update2 for 2026 and search for T2. The optional [skill](.agents/skills/inventor-engineering/SKILL.md) describes the workflow. Keep the existing Autodesk integration separate.

To upgrade, close clients using this checkout, update the repository, rebuild and rerun acceptance. The registration remains valid at the same path. Remove with `codex mcp remove inventor-engineering`. If tools are missing, confirm the absolute DLL path and run acceptance from the same user account. If inspection fails, check inventor_versions and the selected Autodesk installation.

## Tools

| Name | Example input | Scope |
|---|---|---|
| inventor_versions | `{}` | Installed interop versions only |
| inspect_api | `{"year":2027,"type":"Document","member":"Update2"}` | Exact type, case-insensitive member substring, first 80 signatures |
| search_knowledge | `{"query":"F1"}` | Exact ID or literal keyword. Empty string lists all entries |
| native_evidence | `{}` | Six historical experiment pairs on 2026.4 and 2027.2 |
| review_csharp | `{"year":2026,"source":"class C { void Run(Inventor.Document d) { d.Update2(true); } }"}` | Advisory T2 and F2 diagnostics with binding errors |
| block_properties | `{"xMm":100,"yMm":50,"zMm":20,"densityKgM3":7850}` | Analytical reference block |
| cube_interference | `{"sideMm":50,"dxMm":40}` | Analytical common volume of two axis-aligned cubes |
| compare_timings | `{"operation":"same warm edit","baselineMs":[30,31,32],"candidateMs":[20,21,22]}` | Median, nearest-rank p95, relative reduction and speedup |

## Evidence and boundaries

- [Rules and sources](knowledge/best-practices.md) distinguish contracts, policies and observations. [Native evidence](knowledge/native-evidence.md) records fixture limits. [Mechanical fixtures](knowledge/mechanical.md) document units and assumptions.
- [Native probes](native/README.md) are separate operator-run diagnostics. They can consume a licence and change COM registration. The MCP cannot launch them.
- Snippet review binds a single C# compilation unit against framework and interop references. It never evaluates user code. Missing project references, dynamic dispatch and data flow after a result is stored can leave findings undetected. A clean snippet cannot certify an add-in.
- Performance measurements are local round trips or caller-supplied data. Keep preparation, Apply and save separate. No CAD performance claims follow from MCP latency.
- The current milestone has no live CAD editing, persistent run ingestion, solution-wide enforcement or automatic scheduling. Those need independent acceptance tests and site-specific access controls.
