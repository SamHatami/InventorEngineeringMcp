# Inventor Engineering MCP 1.0.0

Private Windows x64 release for authorized users. It includes a local stdio server with 35 tools, the optional linked operator, agent instructions and engineering guidance. Neither Inventor nor any customer project is bundled.

## Install

1. Download the ZIP and SHA256SUMS from the same authorized release. Verify the digest before extracting. Use a new directory owned by your Windows user. The package is unsigned.
2. Install the .NET 10 runtime and PowerShell 7.5 or later. API inspection and C# review require the Autodesk Inventor interop for the requested year in its standard installation. XML lookups also require its matching XML. The broker requires Inventor, a licence, and the specific conditions in [LIVE.md](LIVE.md) and [LINKED.md](LINKED.md).
3. From PowerShell in the extracted directory, run the following for Codex. For other clients use the same dotnet command and absolute DLL argument in their stdio settings. Give them the included agent skill. Do not start the linked operator as an MCP server.

```powershell
$server = (Resolve-Path artifacts/server/InventorEngineeringMcp.dll).Path
codex mcp add inventor-engineering -- dotnet $server
codex mcp get inventor-engineering
./Install-Codex.ps1
```

Review the hook with /hooks. The installer leaves trust choices to the user. Open a new client session. Confirm 35 tools, including adoption_report. Check inventor_versions. Ask for a review of an Inventor save helper without prompting tool use. Verify consult_inventor, inspect_api, review_csharp with its consultationId and get_contribution_guidelines. Query adoption_report with that ID and check the returned review ID and target year. Also check that a non-CAD task receives no CAD advice.

## Upgrade and recovery

Finish current work. Close the clients and brokers you own. Back up the entire closed evidence directory locally, including SQLite sidecar files. Default location is %LOCALAPPDATA%\InventorEngineeringMcp unless INVENTOR_ENGINEERING_HOME is set. Never upload the database. Extract side by side, register the new path, run the installer and restart. Keep server and operator from the same package together. A running client can retain a stale catalogue or an incompatible broker pipe. Repeat consultation for open reviews after switching builds.

For rollback close these processes, restore the previous registration, hook and skill, and use the matching database backup in a separate directory. Keep newer evidence for manual reconciliation. For removal use ./Install-Codex.ps1 -Remove and codex mcp remove inventor-engineering. This leaves evidence in place.

## Scope

Read [validation](ACCEPTANCE.md), [workflow](WORKFLOW.md), [team sharing](team/README.md) and [terms](LICENSE.md). Keyword reminders cannot detect every task. Repository gates and the consultation history complement client instructions. The history proves local linkage, not identity or coverage of unseen work. Snippet references may be incomplete. Compile the actual project and confirm persistent effects in the appropriate Inventor host.

Use the tagged source checkout for build instructions, tests and site probes. The binary package contains runtime files and guidance only.
