$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
if (!(Test-Path .env) -and !$env:SHOP_DB_PASSWORD) {
    $password = [guid]::NewGuid().ToString('N')
    Set-Content -LiteralPath .env -Value "SHOP_DB_PASSWORD=$password" -Encoding ascii
}
docker compose up -d --build
if ($LASTEXITCODE) {throw 'Docker Compose failed'}
Write-Host 'http://127.0.0.1:5140/import'
