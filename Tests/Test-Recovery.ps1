#requires -Version 7.5
# All rejection cases must stop before an Inventor connection.
$ErrorActionPreference='Stop'
$PSNativeCommandUseErrorActionPreference=$false
$root=Split-Path $PSScriptRoot
$operator=Join-Path $root 'artifacts/linked/Linked.dll'
$source=Join-Path $root ('artifacts/recovery-'+[guid]::NewGuid().ToString('N'))
$pending=Join-Path $source ('run-'+[guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($pending)
foreach($file in 'a.ipt','b.iam','c.idw'){
    Set-Content -LiteralPath (Join-Path $source $file) -Value 'test'
}
function Assert-RecoveryRejected([string]$mode,[string]$folder,[string]$expected) {
    $params=if($mode.StartsWith('--managed')){@($mode,$folder)}else{@($mode,'0',$folder)}
    $result=dotnet $operator @params 2>&1 | Out-String
    if(!$LASTEXITCODE -or !$result.Contains($expected) -or $result.Contains('Private copies in')) {
        throw "Expected early rejection. $result"
    }
}
Set-Content (Join-Path $pending '.ie-pending') 'mismatch'
Assert-RecoveryRejected '--recover' $pending 'unchanged source set'
Assert-RecoveryRejected '--managed-recover' $pending 'unchanged source set'
Set-Content (Join-Path $pending '.ie-verified') 'verified'
Assert-RecoveryRejected '--recover' $pending 'unchanged source set'
Assert-RecoveryRejected '--managed-recover' $pending 'unchanged source set'
Set-Content (Join-Path $source '.ie-pending') 'unsafe'
Assert-RecoveryRejected '--copy-and-save' $source 'Incomplete inputs'
Assert-RecoveryRejected '--managed' $source 'Incomplete inputs'
'Recovery rejection checks passed'
