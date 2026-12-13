# MediCare - one-time local secrets setup (Gmail SMTP + JWT + first admin)
# Run from PowerShell:  .\SETUP-SECRETS.ps1
# Secrets are stored in Visual Studio User Secrets (outside the project), not in any file here.

$ErrorActionPreference = "Stop"
$api = Join-Path $PSScriptRoot "Backend\MediCare.API"
Set-Location $api

function Plain([System.Security.SecureString]$s) {
    [System.Net.NetworkCredential]::new("", $s).Password
}
function SetSecret($k, $v) { dotnet user-secrets set $k $v | Out-Null; Write-Host "  set $k" }

Write-Host "`n== Gmail SMTP ==" -ForegroundColor Cyan
Write-Host "You need a Google *App Password* (not your normal password):"
Write-Host "Google Account > Security > turn on 2-Step Verification > App passwords > create one."
$email = Read-Host "Gmail address"
$pass  = Plain (Read-Host "App password (16 letters, spaces are fine)" -AsSecureString)
SetSecret "Smtp:Host" "smtp.gmail.com"
SetSecret "Smtp:Port" "587"
SetSecret "Smtp:Username" $email
SetSecret "Smtp:Password" ($pass -replace "\s", "")
SetSecret "Smtp:FromEmail" $email

Write-Host "`n== JWT key ==" -ForegroundColor Cyan
$existing = (dotnet user-secrets list) -join "`n"
if ($existing -match "Jwt:Key") {
    Write-Host "  Jwt:Key already exists - keeping it."
} else {
    $bytes = New-Object byte[] 48
    [System.Security.Cryptography.RandomNumberGenerator]::Fill($bytes)
    SetSecret "Jwt:Key" ([Convert]::ToBase64String($bytes))
}

Write-Host "`n== First administrator (optional) ==" -ForegroundColor Cyan
$adminEmail = Read-Host "Admin email (press Enter to skip)"
if ($adminEmail) {
    $adminPass = Plain (Read-Host "Admin password (10+ chars, upper + lower + digit)" -AsSecureString)
    SetSecret "AdminSeed:Enabled" "true"
    SetSecret "AdminSeed:Email" $adminEmail
    SetSecret "AdminSeed:FullName" "Clinic Administrator"
    SetSecret "AdminSeed:Password" $adminPass
}

Write-Host "`nDone. Current secret names:" -ForegroundColor Green
(dotnet user-secrets list) | ForEach-Object { ($_ -split "=")[0] }
Write-Host "`nNow run the API again (stop it first if it is running)."
