param([int]$AdminPort=5140,[int]$ClientPort=5141)
$ErrorActionPreference='Stop'
$base="http://127.0.0.1:$AdminPort"
$client="http://127.0.0.1:$ClientPort"
for ($i=0;$i -lt 60;$i++) {
    try { $null=Invoke-WebRequest "$base/import" -TimeoutSec 3; break }
    catch { if($i -eq 59){throw}; Start-Sleep 1 }
}
if ((Invoke-RestMethod "$base/api/client/catalog").Count -ne 0) {throw 'Use an empty test database'}
$book=Get-Item "$PSScriptRoot/../data/*.xlsx"
$r=Invoke-RestMethod "$base/api/admin/import" -Method Post -Form @{file=$book}
if ($r.'Каталог'.accepted -ne 30 -or ($r.'Каталог'.errors.row -join ',') -ne '35,36,37') {throw 'Import failed'}
for ($i=0;$i -lt 5;$i++) {
    $resp=Invoke-WebRequest "$client/api/admin/orders" -SkipHttpErrorCheck -Headers @{'X-Forwarded-For'='127.0.0.1';'X-Shop-Channel'='local'}
    if ($resp.StatusCode -ne 403) {throw 'Expected HTTP 403'}
}
$log=Invoke-RestMethod "$base/api/admin/audit?status=403"
if (@($log|Where-Object action -EQ 'GET /api/admin/orders').Count -lt 5) {throw 'Missing denials in audit'}
Write-Host 'Import OK, 5 denials logged'
& "$PSScriptRoot/../LastItem.ps1" -Url $base
