#requires -Version 7.5
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$server=Join-Path $root 'artifacts/server/InventorEngineeringMcp.dll'
$client=Join-Path $PSScriptRoot 'bin/Release/net10.0-windows/Tests.dll'
$sample=Join-Path $root 'evidence/2027-2-broker.jsonl'
$profilePath=Join-Path $root ('artifacts/exchange-'+[guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($profilePath)
$prior=$env:INVENTOR_ENGINEERING_HOME
$env:INVENTOR_ENGINEERING_HOME=$profilePath
$PSNativeCommandUseErrorActionPreference=$false
try {
    foreach ($attempt in 1,2) {
        dotnet $server --import-evidence $sample
        if ($LASTEXITCODE) {throw 'Expected idempotent import'}
    }
    $lines=Get-Content $sample
    $bad=Join-Path $profilePath 'bad.jsonl'
    $first=$lines[0] -replace '"Milliseconds":\d+', '"Milliseconds":9999'
    $new=$first.Replace(($first | ConvertFrom-Json).Id,[guid]::NewGuid().ToString())
    foreach ($invalid in $first,$first.Replace('preview','unknown'),$first.Replace('}',',"path":"extra"}')) {
        @($new,$invalid) | Set-Content $bad
        dotnet $server --import-evidence $bad 2>$null
        if (!$LASTEXITCODE) {throw 'Invalid evidence accepted'}
    }
    dotnet $client $server --imported $profilePath
    if ($LASTEXITCODE) {throw 'Expected original 16 records after rejected imports'}
    $output=Join-Path $profilePath 'local.jsonl'
    dotnet $server --export-evidence $output
    if ($LASTEXITCODE -or (Get-Item $output).Length) {throw 'Imported records leaked into export'}
    'Exchange passed'
} finally {
    $env:INVENTOR_ENGINEERING_HOME=$prior
}
