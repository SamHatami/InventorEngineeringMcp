#requires -Version 7.5
# Local smoke test. Never launches Inventor or writes a contribution.
$ErrorActionPreference = 'Stop'
$start = [Diagnostics.ProcessStartInfo]::new('dotnet')
$start.Environment['INVENTOR_ENGINEERING_SYNC'] = 'off'
$start.ArgumentList.Add((Join-Path $PSScriptRoot 'artifacts/server/InventorEngineeringMcp.dll'))
$start.UseShellExecute = $false
$start.RedirectStandardInput = $start.RedirectStandardOutput = $start.RedirectStandardError = $true
$start.StandardOutputEncoding = $start.StandardInputEncoding = [Text.UTF8Encoding]::new($false)
$client = [Diagnostics.Process]::Start($start)
$log = $client.StandardError.ReadToEndAsync()
function Invoke-Frame($method,$parameters,$id) {
    $frame = @{jsonrpc='2.0';method=$method;params=$parameters}
    if ($id) { $frame.id = $id }
    $client.StandardInput.WriteLine(($frame | ConvertTo-Json -Compress -Depth 8))
    if (!$id) { return }
    do {
        $line = $client.StandardOutput.ReadLineAsync().WaitAsync([TimeSpan]::FromSeconds(15)).GetAwaiter().GetResult()
        if (!$line) { throw 'The server exited. Check .NET 10 and extract all files.' }
        $reply = $line | ConvertFrom-Json -AsHashtable
    } until ($reply.id -eq $id)
    if ($reply.error -or $reply.result.isError) { throw "Server failed $method" }
    $reply.result
}
try {
    $info = Invoke-Frame initialize @{protocolVersion='2025-06-18';capabilities=@{};clientInfo=@{name='setup';version='1'}} 1
    if ($info.serverInfo.name -ne 'InventorEngineeringMcp') { throw 'Unexpected server name' }
    Invoke-Frame 'notifications/initialized' @{} $null
    $tools = (Invoke-Frame 'tools/list' @{} 2).tools
    foreach ($tool in 'consult_inventor','review_csharp','adoption_report','get_contribution_guidelines') {
        if ($tool -notin $tools.name) { throw "Missing $tool. Check the package." }
    }
    $result = Invoke-Frame 'tools/call' @{name='inventor_versions';arguments=@{}} 3
    Write-Host "Connected locally. $($tools.Count) tools available. Installed Inventor references"
    Write-Host $result.content[0].text
} finally {
    try { $client.StandardInput.Close() } finally {
        [void]$client.WaitForExit(3000)
        $client.Dispose()
    }
}
