$ErrorActionPreference = 'Stop'
$Base = 'http://localhost:5083'
$script:Passed = 0
$script:Failed = 0

function Write-Result([string]$Name, [bool]$Ok, [string]$Detail = '') {
    if ($Ok) { $script:Passed++; Write-Host "[PASS] $Name $Detail" -ForegroundColor Green }
    else { $script:Failed++; Write-Host "[FAIL] $Name $Detail" -ForegroundColor Red }
}
function Get-PlainPassword([string]$Prompt) {
    $secure = Read-Host $Prompt -AsSecureString
    $ptr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($secure)
    try { return [Runtime.InteropServices.Marshal]::PtrToStringBSTR($ptr) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($ptr) }
}
function Invoke-Api([string]$Path, [string]$Token = $null) {
    $headers = @{ Accept = 'application/json' }
    if ($Token) { $headers.Authorization = "Bearer $Token" }
    return Invoke-RestMethod -Method Get -Uri ($Base + $Path) -Headers $headers -TimeoutSec 25
}
function Test-Endpoint([string]$Role, [string]$Path, [string]$Token) {
    try { $null = Invoke-Api $Path $Token; Write-Result "$Role $Path" $true }
    catch {
        $detail = $_.Exception.Message
        if ($_.Exception.Response) { $detail += " (HTTP $([int]$_.Exception.Response.StatusCode))" }
        Write-Result "$Role $Path" $false $detail
    }
}
function Sign-In([string]$Role) {
    Write-Host "`n--- $Role sign-in ---" -ForegroundColor Cyan
    $email = Read-Host "$Role email"
    $password = Get-PlainPassword "$Role password"
    try {
        $body = @{ email = $email; password = $password } | ConvertTo-Json
        $response = Invoke-RestMethod -Method Post -Uri "$Base/api/auth/login" -ContentType 'application/json' -Body $body -TimeoutSec 25
        $token = $response.accessToken
        $roles = @($response.user.roles)
        if (-not $token) { throw 'Login response did not contain accessToken.' }
        if ($roles -notcontains $Role) { throw "This account is not assigned the $Role role. Returned roles: $($roles -join ', ')" }
        Write-Result "$Role login and role claim" $true
        return $token
    } catch {
        Write-Result "$Role login and role claim" $false $_.Exception.Message
        return $null
    } finally { $password = $null }
}

Write-Host 'MEDICARE FINAL INTEGRATION CHECK' -ForegroundColor Cyan
Write-Host "API: $Base"
try {
    $null = Invoke-RestMethod -Method Get -Uri "$Base/swagger/index.html" -TimeoutSec 10
    Write-Result 'Backend API / Swagger reachable' $true
} catch {
    Write-Result 'Backend API / Swagger reachable' $false $_.Exception.Message
    Write-Host 'Start MediCare.API in Visual Studio, then run this script again.' -ForegroundColor Yellow
    exit 1
}

try { $null = Invoke-Api '/api/specializations'; Write-Result 'Public specializations endpoint' $true }
catch { Write-Result 'Public specializations endpoint' $false $_.Exception.Message }
try {
    $directory = Invoke-Api '/api/doctors?pageNumber=1&pageSize=10'
    Write-Result 'Public doctor directory endpoint' $true
} catch { Write-Result 'Public doctor directory endpoint' $false $_.Exception.Message; $directory = $null }

$patientToken = Sign-In 'Patient'
if ($patientToken) {
    foreach ($path in @(
        '/api/patients/me',
        '/api/patients/me/allergies',
        '/api/appointments/my/search?page=1&pageSize=5',
        '/api/medical-records/my?page=1&pageSize=5',
        '/api/prescriptions/my?page=1&pageSize=5',
        '/api/notifications?page=1&pageSize=5',
        '/api/notifications/unread-count',
        '/api/notifications/preferences'
    )) { Test-Endpoint 'Patient' $path $patientToken }

    # Read-only availability sweep for the next 14 calendar days.
    $items = @($directory.items)
    if ($items.Count -gt 0 -and $items[0].doctorProfileId) {
        $doctorId = $items[0].doctorProfileId
        $slotSuccess = 0
        $slotTotal = 0
        for ($i = 0; $i -lt 14; $i++) {
            $date = (Get-Date).Date.AddDays($i).ToString('yyyy-MM-dd')
            try {
                $slots = Invoke-Api "/api/doctors/$doctorId/available-slots?date=$date" $patientToken
                $count = @($slots).Count
                $slotTotal += $count
                $slotSuccess++
                Write-Host "[INFO] Slots $date : $count"
            } catch { Write-Result "Availability $date" $false $_.Exception.Message }
        }
        Write-Result 'Availability endpoint returned 14 successful dates' ($slotSuccess -eq 14) "($slotTotal slots total)"
        if ($slotSuccess -eq 14 -and $slotTotal -eq 0) {
            Write-Host '[WARN] API is responding, but there are no bookable slots in the next 14 days. Review doctor approval/listing, saved weekly schedule, clinic time zone and booking lead time.' -ForegroundColor Yellow
        }
    } else { Write-Host '[WARN] No listed doctors returned; availability sweep skipped.' -ForegroundColor Yellow }
}

$doctorToken = Sign-In 'Doctor'
if ($doctorToken) {
    $from = (Get-Date).Date.AddDays(-7).ToString('yyyy-MM-dd')
    $to = (Get-Date).Date.AddDays(90).ToString('yyyy-MM-dd')
    foreach ($path in @(
        '/api/doctors/me/profile',
        '/api/doctors/me/schedule',
        '/api/doctors/me/time-off',
        '/api/doctor-certificates/my',
        '/api/notifications?page=1&pageSize=5',
        '/api/notifications/unread-count',
        '/api/notifications/preferences',
        "/api/appointments/doctor/search?from=$from&to=$to&page=1&pageSize=5"
    )) { Test-Endpoint 'Doctor' $path $doctorToken }
}

$adminToken = Sign-In 'Admin'
if ($adminToken) {
    foreach ($path in @(
        '/api/admin/doctors?page=1&pageSize=5',
        '/api/admin/patients?page=1&pageSize=5',
        '/api/admin/specializations',
        '/api/admin/appointments?page=1&pageSize=5',
        '/api/admin/reports/overview',
        '/api/admin/settings',
        '/api/admin/admins?page=1&pageSize=5',
        '/api/admin/notifications/email-status',
        '/api/audit-logs?page=1&pageSize=5',
        '/api/notifications?page=1&pageSize=5',
        '/api/notifications/unread-count',
        '/api/notifications/preferences'
    )) { Test-Endpoint 'Admin' $path $adminToken }
}

Write-Host "`nSUMMARY: $script:Passed passed / $script:Failed failed" -ForegroundColor Cyan
if ($script:Failed -gt 0) { exit 2 }
Write-Host 'Read-only checks completed. No appointments or patient data were changed.' -ForegroundColor Green
