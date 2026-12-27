# Створює .env з .env.example і випадковими секретами (для start-docker.bat на Windows).
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$example = Join-Path $root '.env.example'
$target = Join-Path $root '.env'

function New-Secret([int]$bytes) {
    $buffer = New-Object byte[] $bytes
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    $rng.GetBytes($buffer)
    $rng.Dispose()
    return [Convert]::ToBase64String($buffer)
}

$jwt = New-Secret 48
$admin = ((New-Secret 18) -replace '[^A-Za-z0-9]', '').Substring(0, 16)

$lines = [System.IO.File]::ReadAllLines($example, [System.Text.Encoding]::UTF8) | ForEach-Object {
    if ($_ -like 'JWT_SECRET=*') { "JWT_SECRET=$jwt" }
    elseif ($_ -like 'SEED_ADMIN_PASSWORD=*') { "SEED_ADMIN_PASSWORD=$admin" }
    else { $_ }
}
# Без BOM: інакше Docker Compose може не прочитати перший рядок.
[System.IO.File]::WriteAllLines($target, $lines, (New-Object System.Text.UTF8Encoding $false))

Write-Host "Створено .env з випадковими секретами."
Write-Host "Адміністратор: admin@eger.ua"
Write-Host "Пароль:        $admin  (збережено в .env, запишіть його)"
