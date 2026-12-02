<#
.SYNOPSIS
    Boş bir veritabanına demo verisi yükler (docs/demo.md).

.DESCRIPTION
    API üzerinden, gerçek uçları kullanarak şunları oluşturur: bir firma ve firma yöneticisi, 2+1 düzenli bir
    otobüs tipi, iki otobüs, yarından başlayan 14 günlük Ankara - İstanbul seferleri ve yan koltuk kuralını
    göstermek için yarınki 08:30 seferinde birkaç dolu koltuk. Parolalar parametre verilmezse gizli olarak sorulur;
    hiçbir parola ekrana ya da dosyaya yazılmaz. Yalnızca yeni (boş) bir veritabanında bir kez çalıştırın.

.EXAMPLE
    .\scripts\demo-data.ps1 -AdminEmail admin@ornek.com
#>
param(
    [string] $ApiUrl = "https://localhost:7080",
    [Parameter(Mandatory = $true)] [string] $AdminEmail,
    [Security.SecureString] $AdminPassword,
    [string] $CompanyAdminEmail = "firma.yonetici@example.com",
    [Security.SecureString] $CompanyAdminPassword
)

$ErrorActionPreference = "Stop"

function ConvertTo-PlainText([Security.SecureString] $Secret) {
    $pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($Secret)
    try { return [Runtime.InteropServices.Marshal]::PtrToStringBSTR($pointer) }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer) }
}

function New-RandomSecret {
    $bytes = New-Object byte[] 24
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    return [Convert]::ToBase64String($bytes)
}

function Invoke-Api([string] $Method, [string] $Path, $Body = $null, [string] $Token = $null, [hashtable] $Headers = @{}) {
    $requestHeaders = @{} + $Headers
    if ($Token) { $requestHeaders["Authorization"] = "Bearer $Token" }
    $request = @{
        Method      = $Method
        Uri         = $ApiUrl.TrimEnd('/') + $Path
        Headers     = $requestHeaders
        ContentType = "application/json; charset=utf-8"
    }
    if ($null -ne $Body) {
        $request.Body = [Text.Encoding]::UTF8.GetBytes(($Body | ConvertTo-Json -Depth 10 -Compress))
    }
    try {
        return Invoke-RestMethod @request
    }
    catch {
        $problem = ""
        if ($_.Exception.Response) {
            $reader = New-Object IO.StreamReader($_.Exception.Response.GetResponseStream())
            $problem = $reader.ReadToEnd()
        }
        throw "$Method $Path başarısız oldu: $($_.Exception.Message) $problem"
    }
}

if (-not $AdminPassword) { $AdminPassword = Read-Host "PlatformAdmin parolası" -AsSecureString }
if (-not $CompanyAdminPassword) {
    $CompanyAdminPassword = Read-Host "Oluşturulacak firma yöneticisinin parolası (en az 10 karakter)" -AsSecureString
}

Write-Host "1/6 PlatformAdmin girişi..."
$platform = Invoke-Api POST "/api/auth/login" @{ email = $AdminEmail; password = (ConvertTo-PlainText $AdminPassword) }

Write-Host "2/6 Firma ve firma yöneticisi..."
$company = Invoke-Api POST "/api/admin/companies" @{ name = "Anadolu Ekspres" } $platform.accessToken
Invoke-Api POST "/api/admin/companies/$($company.id)/admins" @{
    email    = $CompanyAdminEmail
    fullName = "Demo Firma Yöneticisi"
    password = (ConvertTo-PlainText $CompanyAdminPassword)
} $platform.accessToken | Out-Null
$companyAdmin = Invoke-Api POST "/api/auth/login" @{ email = $CompanyAdminEmail; password = (ConvertTo-PlainText $CompanyAdminPassword) }
$token = $companyAdmin.accessToken

Write-Host "3/6 Otobüs tipi (2+1, 30 koltuk) ve otobüsler..."
# Each row: a single seat on the left (column 1), the aisle (column 2), a pair on the right (columns 3-4).
$seats = @()
for ($row = 1; $row -le 10; $row++) {
    $single = 3 * $row - 2
    $window = 3 * $row - 1
    $aisle = 3 * $row
    $seats += @{ seatNumber = $single; row = $row; column = 1; adjacentSeatNumber = $null }
    $seats += @{ seatNumber = $window; row = $row; column = 3; adjacentSeatNumber = $aisle }
    $seats += @{ seatNumber = $aisle; row = $row; column = 4; adjacentSeatNumber = $window }
}
$busType = Invoke-Api POST "/api/company/bus-types" @{ name = "2+1 Suit"; seats = $seats } $token
$bus1 = Invoke-Api POST "/api/company/buses" @{ plateNumber = "06 ABC 101"; busTypeId = $busType.id } $token
$bus2 = Invoke-Api POST "/api/company/buses" @{ plateNumber = "06 ABC 102"; busTypeId = $busType.id } $token

Write-Host "4/6 Yarından itibaren 14 günlük seferler..."
$from = (Get-Date).AddDays(1).ToString("yyyy-MM-dd")
$to = (Get-Date).AddDays(14).ToString("yyyy-MM-dd")
$allDays = @("Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday")
$schedules = @(
    @{ originCityId = 6; destinationCityId = 34; busId = $bus1.id; localDepartureTime = "08:30"; price = 650 },
    @{ originCityId = 34; destinationCityId = 6; busId = $bus1.id; localDepartureTime = "16:00"; price = 650 },
    @{ originCityId = 6; destinationCityId = 34; busId = $bus2.id; localDepartureTime = "23:00"; price = 590 }
)
$created = 0
foreach ($schedule in $schedules) {
    $schedule.durationMinutes = 330
    $schedule.daysOfWeek = $allDays
    $schedule.dateFrom = $from
    $schedule.dateTo = $to
    $created += (Invoke-Api POST "/api/company/trips/bulk" $schedule $token).createdCount
}

Write-Host "5/6 Yan koltuk kuralını göstermek için dolu koltuklar..."
$passenger = Invoke-Api POST "/api/auth/register" @{
    email    = "doluluk.yolcusu@example.com"
    password = (New-RandomSecret)
    fullName = "Doluluk Yolcusu"
}
$trips = Invoke-Api GET "/api/trips?originCityId=6&destinationCityId=34&date=$from&page=1&size=10"
$morningTrip = $trips.items | Where-Object { $_.companyName -eq "Anadolu Ekspres" } | Select-Object -First 1
$booking = Invoke-Api POST "/api/bookings" @{
    tripId       = $morningTrip.tripId
    paymentToken = "tok_success"
    passengers   = @(
        @{ seatNumber = 2; fullName = "Ayşe Yılmaz"; gender = "Female" },
        @{ seatNumber = 6; fullName = "Mehmet Demir"; gender = "Male" },
        @{ seatNumber = 7; fullName = "Ali Kaya"; gender = "Male" }
    )
} $passenger.accessToken @{ "Idempotency-Key" = [Guid]::NewGuid().ToString("N") }

Write-Host "6/6 Tamam."
Write-Host ""
Write-Host "Firma            : $($company.name)"
Write-Host "Firma yöneticisi : $CompanyAdminEmail"
Write-Host "Oluşan sefer     : $created"
Write-Host "Örnek arama      : Ankara -> İstanbul, $from (08:30 seferinde 2, 6 ve 7 numaralı koltuklar dolu, PNR $($booking.pnr))"
