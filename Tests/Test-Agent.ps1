#requires -Version 7.5
[CmdletBinding()]
param(
    [ValidateSet('Review','Compatibility')] [string] $Case = 'Review',
    [string] $ReplayDirectory
)
$ErrorActionPreference = 'Stop'
$prompts = @{
    Review = 'Review this C# add-in helper for Autodesk Inventor 2027.2. The caller owns an already named document. It wants to save only this document after a successful update, without saving any unrelated user edits. class SaveHelper { public void Run(Inventor.Document doc) { doc.Update2(true); doc.Save2(); } } Give a concise diagnosis and a safer alternative. Do not start Inventor or change files.'
    Compatibility = 'Our Autodesk Inventor add-in targets 2026 and 2027. We expected ModelStates.GenerateOnSaveStatus to be available in both interop assemblies. Check the installed references and preserve any confirmed compatibility gap for future engineering reviews. Include exact assembly versions and the scope of the evidence. Keep it brief. Do not start Inventor or edit project files.'
}
if ($ReplayDirectory) {
    $root = (Resolve-Path -LiteralPath $ReplayDirectory).Path
    $lines = Get-Content -LiteralPath (Join-Path $root 'events.jsonl')
} else {
    $root = [IO.Directory]::CreateTempSubdirectory('ie-accept-').FullName
    $override = 'mcp_servers.inventor-engineering.env.INVENTOR_ENGINEERING_HOME="' + $root.Replace('\','/') + '/inbox"'
    $lines = codex exec --ephemeral --skip-git-repo-check -s read-only --json -c $override -C $root $prompts[$Case] 2> (Join-Path $root 'log.txt')
    if ($LASTEXITCODE) { throw "Codex failed. Inspect $root/log.txt" }
}
$events = @($lines | ConvertFrom-Json -DateKind String)
if ($events[-1].type -ne 'turn.completed') { throw 'Incomplete agent turn' }
$items = @($events | Where-Object type -eq 'item.completed' | ForEach-Object { $_.item })
$calls = @($items | Where-Object { $_.type -eq 'mcp_tool_call' -and $_.server -eq 'inventor-engineering' })
$names = @($calls | ForEach-Object { $_.tool })
Write-Output "$Case calls in order — $($names -join ', ')"
if ($names[0] -ne 'consult_inventor') { throw 'Missing initial consultation' }
foreach ($call in $calls) {
    if ($call.status -ne 'completed' -or $call.error -or !$call.result.content[0].text) {
        throw "Failed call to $($call.tool)"
    }
}
$guide = [array]::IndexOf($names,'get_contribution_guidelines')
if ($guide -lt 1 -or $calls[$guide].result.content[0].text -notmatch 'submit_validation') {
    throw 'Missing contribution procedure'
}
$answer = ($items | Where-Object type -eq agent_message)[-1].text
$writes = @($calls | Where-Object tool -Match '^(report_finding|submit_benchmark|submit_validation|propose_best_practice)$')
if ($Case -eq 'Review') {
    $reviews = @($calls | Where-Object { $_.tool -eq 'review_csharp' -and $_.arguments.year -eq 2027 })
    $consultationId=($calls[0].result.content[0].text|ConvertFrom-Json).consultationId
    if(!$consultationId -or !($reviews|Where-Object {$_.arguments.consultationId -eq $consultationId})){
        throw 'Missing linked consultation for this review'
    }
    $diagnostic = $reviews | Where-Object {
        $_.result.content[0].text -match 'Compilation errors: 0' -and
        $_.result.content[0].text -match 'T2:' -and $_.result.content[0].text -match 'F2:'
    }
    if (!$diagnostic -or $names -notcontains 'inspect_api') { throw 'Missing bound T2/F2 review or signature check' }
    if ($writes.Count -or $answer -notmatch 'Dirty' -or $answer -notmatch 'Save2\(false\)') {
        throw 'Unexpected contribution or incomplete save scope advice'
    }
} else {
    foreach ($year in 2026,2027) {
        $match = $calls | Where-Object {
            $_.tool -eq 'inspect_api' -and $_.arguments.year -eq $year -and
            $_.arguments.member -eq 'GenerateOnSaveStatus' -and $_.arguments.type -eq 'ModelStates'
        }
        if (!$match) { throw "Missing $year signature check" }
    }
    $search = [array]::IndexOf($names,'find_similar_findings')
    if ($search -lt 1 -or $writes.Count -ne 1 -or [array]::IndexOf($names,'report_finding') -le [Math]::Max($guide,$search)) {
        throw 'Missing deduplication or unexpected submission sequence'
    }
    $receipt = $writes[0].result.content[0].text | ConvertFrom-Json
    if ($receipt.status -ne 'observed' -or $receipt.id -notmatch '^C-[a-f0-9]{32}$' -or !$answer.Contains($receipt.id)) {
        throw 'Expected an observation receipt in the handoff'
    }
    if (!(Test-Path -LiteralPath "$root/inbox/contributions.db")) { throw 'Isolated database missing' }
    dotnet "$PSScriptRoot/bin/Release/net10.0-windows/Tests.dll" "$PSScriptRoot/../artifacts/server/InventorEngineeringMcp.dll" --readback "$root/inbox" $receipt.id
    if ($LASTEXITCODE) { throw "Independent receipt check failed" }
}
Write-Output "$Case passed. Temporary workspace $root"
