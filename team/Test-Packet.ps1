#requires -Version 7.5
param([Parameter(Mandatory)][string] $Path)
$ErrorActionPreference = 'Stop'
$file = Get-Item -LiteralPath $Path
if ($file.LinkType -or $file.PSIsContainer -or $file.Length -gt 800000) { throw 'Expected a small regular packet file' }
$raw = [IO.File]::ReadAllText($file.FullName)
if ($raw.Length -gt 200000) { throw 'Packet exceeds MCP limit' }
$doc = $raw | ConvertFrom-Json -AsHashtable -DateKind String
$r = $doc.untrusted
if ($doc.format -cne 'inventor-evidence-1' -or $r.schemaVersion -ne 1 -or
    $r.id -cnotmatch '^C-[0-9a-f]{32}$' -or $file.Name -cne ($r.id + '.json') -or
    $r.category -cnotin 'finding','validation','proposal','benchmark' -or !$r.api -or !$r.version -or !$r.evidence) {
    throw 'Expected one exported MCP packet named after its receipt'
}
$normalized = $doc | ConvertTo-Json -Depth 100 -Compress
if ($normalized -match '(?i)\b[a-z]:[\\/]|\\\\\\\\|/(users|home)/|\.(ipt|iam|idw|dwg|tank)\b|[\w.+-]+@[\w.-]+\.\w+|bearer\s+|\bgh[pousr]_[a-z0-9]{20,}|\bgithub_pat_\w{20,}|\bxox[a-z]-[\w-]{10,}|\bAKIA[A-Z0-9]{16}\b|\bsk-[\w-]{20,}|\beyJ[\w-]{10,}\.[\w-]{10,}|api[_-]?key|password') {
    throw 'Potential sensitive material. Do not share.'
}
Write-Output 'Basic screening passed. Inspect all fields manually before sharing. No import or publication occurred.'
