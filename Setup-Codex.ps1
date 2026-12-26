#requires -Version 7.5
[CmdletBinding()]
param([string] $SkillsHome = (Join-Path $HOME '.agents/skills'))
$ErrorActionPreference = 'Stop'
$root = if ($env:CODEX_HOME) { $env:CODEX_HOME } else { Join-Path $HOME '.codex' }
$name = 'inventor-engineering'
$dll = Join-Path $PSScriptRoot 'artifacts/server/InventorEngineeringMcp.dll'
Write-Host 'Inventor Engineering MCP | Local Codex setup'
if (!$IsWindows -or ![Environment]::Is64BitProcess) { throw 'Use 64-bit PowerShell on Windows x64.' }
if (!(Test-Path -LiteralPath $dll -PathType Leaf)) { throw 'Extract the complete Windows setup ZIP first.' }
if (!(Get-Command dotnet -CommandType Application -ErrorAction Ignore) -or
    !(dotnet --list-runtimes | Where-Object { $_ -match '^Microsoft\.NETCore\.App 10\.0\.\d+ ' })) {
    throw 'Install the Windows x64 .NET Runtime 10 from https://dotnet.microsoft.com/download/dotnet/10.0 and reopen setup.'
}
if (!(Get-Command codex -ErrorAction Ignore)) { throw 'Codex CLI was not found on PATH. Use the manual command in START-HERE.txt or install Codex CLI.' }
function Get-Registration {
    $items = codex mcp list --json
    if ($LASTEXITCODE -or !$items) { throw 'Codex could not list MCP servers. Check the CLI and its config.' }
    ($items | ConvertFrom-Json) | Where-Object name -eq $name
}
function Test-Registration($item) {
    $item.enabled -and $item.transport.command -eq 'dotnet' -and $item.transport.args.Count -eq 1 -and
        [IO.Path]::GetFullPath($item.transport.args[0]) -eq $dll
}
$existing = Get-Registration
if ($existing -and !(Test-Registration $existing)) {
    throw 'Another inventor-engineering registration exists. No changes made. See Upgrade in RELEASE.md.'
}
$skill = Join-Path $SkillsHome 'inventor-engineering/SKILL.md'
if ((Test-Path -LiteralPath $skill) -and !(Get-Content -LiteralPath $skill -Raw).Contains('<!-- installed by inventor-engineering -->')) {
    throw 'An unmanaged inventor-engineering skill exists. Inspect your existing skill before setup.'
}
& (Join-Path $PSScriptRoot 'Test-Connection.ps1')
$added = $false
try {
    if (!$existing) {
        codex mcp add $name -- dotnet $dll
        if ($LASTEXITCODE) { throw 'Codex could not register the server.' }
        $added = $true
    }
    if (!(Test-Registration (Get-Registration))) { throw 'Codex registration could not be verified.' }
    & (Join-Path $PSScriptRoot 'Install-Codex.ps1') -CodexHome $root -SkillsHome $SkillsHome
} catch {
    if ($added) { codex mcp remove $name }
    throw
}
Write-Host 'Setup complete. Keep this folder in place. Restart Codex and ask it to run inventor_versions.'
