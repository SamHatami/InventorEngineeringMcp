# Inventor Engineering MCP 1.1.0

Private Windows x64 release for authorized users. It includes a local stdio server with 35 tools, the optional linked operator, agent instructions and engineering guidance. Neither Inventor nor any customer project is bundled.

## Connect on Windows

[Download Windows Setup ZIP](https://github.com/SamHatami/InventorEngineeringMcp/releases/download/v1.1.0/InventorEngineeringMcp-1.1.0-Windows-Setup.zip) · [Private release and checksums](https://github.com/SamHatami/InventorEngineeringMcp/releases/tag/v1.1.0)

Choose **Local / stdio** in your MCP client. The client starts a program on your PC and talks to it through standard input and output. There is no HTTP address, port or server to leave running. A client with only a URL field cannot connect directly.

### What do I need?

| Task | Requirements |
|---|---|
| Run the server and search guidance | Windows x64, [.NET Runtime 10 for Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) and a client supporting local stdio |
| Use automatic Codex setup | Also install [PowerShell 7.5 or later](https://learn.microsoft.com/powershell/scripting/install/install-powershell-on-windows) and have the [Codex CLI](https://developers.openai.com/codex/cli/) on PATH |
| Receive new team findings automatically | Install [GitHub CLI](https://cli.github.com/) in its default Program Files folder and run `gh auth login` with read access to the private repository. The 32 bundled records work offline. |
| Inspect APIs or review C# | Install Inventor 2026 or 2027 for the year you target. The server reads its interop DLL and uses the matching XML for reference lookups. Inventor can stay closed. |
| Work with open CAD documents | A licensed Inventor session and the optional [operator broker](LIVE.md). Skip this for normal code review. |

The ZIP is ready to run. You can skip Visual Studio, Python, the .NET SDK and the build steps.

### Codex setup

1. Download **Windows Setup ZIP** above with an authorized GitHub account. Extract all files into a permanent folder you own. Keep the folder there after setup.
2. Double-click **Setup-Codex.cmd**. It checks the runtime, connects to the server, reports installed Inventor references, registers the server and installs the Codex instructions, skill and prompt hook for your user.
3. Restart Codex. Review the Inventor command under `/hooks` before trusting it. In a new chat ask **“Run inventor_versions and tell me which Inventor APIs are available.”** Expect the installed builds or “not installed”. A successful connection lists 35 tools.

### Other clients and manual setup

Extract the ZIP and use these fields in your client's local MCP settings. This also works for Codex without the CLI. Manual registration alone does not install the optional agent skill or hook.

| Field | Enter |
|---|---|
| Name | `inventor-engineering` |
| Connection | `stdio` or `Local command` |
| Command | Browse to `artifacts\server\InventorEngineeringMcp.exe` inside your extracted folder. Use the full path. |
| Arguments | Leave empty |
| URL, API key and environment variables | Leave empty |

Save and restart the client. Let it launch the program. Double-clicking the server itself opens a console that waits for protocol messages.

For clients using an `mcpServers` JSON file, merge this entry into your existing settings and change the example folder to yours.

```json
{
  "mcpServers": {
    "inventor-engineering": {
      "command": "C:/Tools/InventorEngineeringMcp/artifacts/server/InventorEngineeringMcp.exe",
      "args": []
    }
  }
}
```

If your client requires a command and an argument, use `dotnet` as the command with the absolute path to `InventorEngineeringMcp.dll` as one argument. This is the form used by automated Codex setup and the Tank review scripts.

## Troubleshooting

- **Only a URL field** — choose a client with local MCP support. This package has no hosted endpoint.
- **No setup file** — use the Windows Setup ZIP for either manual registration or Codex setup. GitHub source archives require building.
- **Scripts blocked** — follow your organization's software policy. Manual stdio setup can be used without the scripts.
- **Connection failed** — keep the entire extracted folder together. Run `./Test-Connection.ps1` from PowerShell 7.5+ in that folder to check the server independently of your client.
- **Missing Inventor year** — check the requested installation under Program Files. A missing year limits API tools for that year.
- **Verify the download** — compare `Get-FileHash .\InventorEngineeringMcp-1.1.0-Windows-Setup.zip` with the SHA-256 digest on the release page. The package is unsigned.

## Upgrade and recovery

Finish current work. Close the clients and brokers you own. Back up the entire closed evidence directory locally, including SQLite sidecar files. Default location is %LOCALAPPDATA%\InventorEngineeringMcp unless INVENTOR_ENGINEERING_HOME is set. Never upload the database. Extract side by side. Setup refuses to overwrite a different registration. Inspect `codex mcp get inventor-engineering` and save its settings. When intentionally replacing that entry, run `codex mcp remove inventor-engineering` and then run `Setup-Codex.cmd` in the new folder. Restart Codex. For manual setups, update the command in your client. Keep server and operator from the same package together. A running client can retain a stale catalogue or an incompatible broker pipe. Repeat consultation for open reviews after switching builds.

For rollback close these processes, restore the previous registration, hook and skill, and use the matching database backup in a separate directory. Keep newer evidence for manual reconciliation. For removal use ./Install-Codex.ps1 -Remove and codex mcp remove inventor-engineering. This leaves evidence in place.

## Verify automatic evidence synchronization

Ask your agent to call `consult_inventor` for `UndoTransaction` and show `teamSync`. Expect at least 32 cached packets. The state starts as `bundled` and changes to `current` after a successful GitHub check. The server checks again every 30 minutes. The setup connection test skips imports and network access.

To keep the server offline, set `INVENTOR_ENGINEERING_SYNC=bundled` in the client environment before launch. Local reports are never uploaded automatically. See [sync modes](README.md#automatic-team-evidence) and [troubleshooting](team/README.md#sync-troubleshooting).

## Scope

Read [validation](ACCEPTANCE.md), [workflow](WORKFLOW.md), [team sharing](team/README.md) and [terms](LICENSE.md). Keyword reminders cannot detect every task. Repository gates and the consultation history complement client instructions. The history proves local linkage, not identity or coverage of unseen work. Snippet references may be incomplete. Compile the actual project and confirm persistent effects in the appropriate Inventor host.

Use the tagged source checkout for build instructions, tests and site probes. The setup package includes the runtime files, setup scripts and guidance.
