<#
.SYNOPSIS
    Black-box tests against a running BusTicket API with the demo data: 32 checks, B01-B32.

.DESCRIPTION
    Sends real HTTP requests to a local API, the way an outside client would: validation, roles, other people's data,
    the purchase rules, payment errors, a seat race, idempotency, cancellation, refresh token reuse and the sign-in
    rate limit. The script finds free seats by itself and cancels the booking it makes, so it can be run again and
    again on the same database.

    The last check uses up this IP's sign-in rate limit for a minute. A run started within that minute waits for it.

    The demo password comes from -DemoPassword, else from the BUSTICKET_DEMO_PASSWORD environment variable, else from
    the API project's user-secrets (Seed:Demo:Password). It is never printed.

    The script writes data (bookings, failed sign-ins), so it only talks to an API on this machine.

.EXAMPLE
    .\tests\scripts\Invoke-BlackBoxTests.ps1

.EXAMPLE
    .\tests\scripts\Invoke-BlackBoxTests.ps1 -Api http://localhost:5080 -Web http://localhost:5090
#>
[CmdletBinding()]
param(
    [string]$Api = 'http://localhost:5080',
    [string]$Web = 'http://localhost:5090',
    [Security.SecureString]$DemoPassword
)

foreach ($url in @($Api, $Web)) {
    if (@('localhost', '127.0.0.1', '[::1]') -notcontains ([Uri]$url).Host) {
        throw "Bu betik veri yazar ve giriş hız sınırını tüketir, yalnızca bu bilgisayardaki API'ye karşı çalışır: $url"
    }
}
$Api = $Api.TrimEnd('/')
$Web = $Web.TrimEnd('/')

function Get-DemoPassword {
    if ($DemoPassword) {
        $bstr = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($DemoPassword)
        try { return [Runtime.InteropServices.Marshal]::PtrToStringBSTR($bstr) }
        finally { [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($bstr) }
    }
    if ($env:BUSTICKET_DEMO_PASSWORD) { return $env:BUSTICKET_DEMO_PASSWORD }
    $project = Join-Path $PSScriptRoot '..\..\src\BusTicket.Api'
    foreach ($line in @(& dotnet user-secrets list --project $project 2>$null)) {
        if ("$line" -match '^Seed:Demo:Password = (.+)$') { return $Matches[1] }
    }
    throw 'Demo parolası bulunamadı. -DemoPassword verin, BUSTICKET_DEMO_PASSWORD ortam değişkenini ayarlayın ya da user-secrets''e Seed:Demo:Password ekleyin.'
}
$password = Get-DemoPassword

Add-Type -AssemblyName System.Net.Http
$handler = New-Object System.Net.Http.HttpClientHandler
$handler.AllowAutoRedirect = $false
$http = New-Object System.Net.Http.HttpClient($handler)
$http.Timeout = [TimeSpan]::FromSeconds(60)
$results = New-Object System.Collections.Generic.List[object]

function Send([string]$method, [string]$url, $body = $null, [string]$token = $null, [hashtable]$headers = @{}, [string]$raw = $null) {
    $req = New-Object System.Net.Http.HttpRequestMessage([System.Net.Http.HttpMethod]::new($method), $url)
    if ($token) { $req.Headers.Authorization = New-Object System.Net.Http.Headers.AuthenticationHeaderValue('Bearer', $token) }
    foreach ($k in $headers.Keys) { [void]$req.Headers.TryAddWithoutValidation($k, [string]$headers[$k]) }
    # Windows PowerShell turns a $null [string] parameter into '', so test for empty rather than null.
    if (-not [string]::IsNullOrEmpty($raw)) { $req.Content = New-Object System.Net.Http.StringContent($raw, [Text.Encoding]::UTF8, 'application/json') }
    elseif ($null -ne $body) { $req.Content = New-Object System.Net.Http.StringContent(($body | ConvertTo-Json -Depth 6 -Compress), [Text.Encoding]::UTF8, 'application/json') }
    return $req
}

function Call($req) {
    $res = $http.SendAsync($req).GetAwaiter().GetResult()
    $text = $res.Content.ReadAsStringAsync().GetAwaiter().GetResult()
    $json = $null
    try { if ($text) { $json = $text | ConvertFrom-Json } } catch { }
    [pscustomobject]@{ Status = [int]$res.StatusCode; Json = $json; Text = $text; Headers = $res.Headers; ContentHeaders = $res.Content.Headers }
}

function Check([string]$id, [string]$name, [bool]$ok, [string]$detail) {
    $results.Add([pscustomobject]@{ Id = $id; Test = $name; Result = $(if ($ok) { 'GEÇTİ' } else { 'KALDI' }); Detail = $detail })
}

function Skip([string]$id, [string]$name, [string]$detail) {
    $results.Add([pscustomobject]@{ Id = $id; Test = $name; Result = 'ATLANDI'; Detail = $detail })
}

function Code($r) { if ($r.Json -and ($r.Json.PSObject.Properties.Name -contains 'code')) { $r.Json.code } else { '-' } }

function NewKey { @{ 'Idempotency-Key' = [guid]::NewGuid().ToString() } }

# The sign-in limit is a fixed window per IP. When an earlier run used it up, wait for the window once.
function Login([string]$email, [string]$secret) {
    $r = Call (Send 'POST' "$Api/api/auth/login" @{ email = $email; password = $secret })
    if ($r.Status -eq 429) {
        $wait = 61
        # PowerShell unwraps the nullable TimeSpan itself, so Delta is the TimeSpan (Delta.Value would be null).
        $delta = $(if ($r.Headers.RetryAfter) { $r.Headers.RetryAfter.Delta } else { $null })
        if ($null -ne $delta) { $wait = [int][Math]::Ceiling(([TimeSpan]$delta).TotalSeconds) + 1 }
        Write-Host "Giriş hız sınırı dolu (önceki bir koşudan). $wait sn bekleniyor..."
        Start-Sleep -Seconds $wait
        $r = Call (Send 'POST' "$Api/api/auth/login" @{ email = $email; password = $secret })
    }
    return $r
}

# Demo trips cover two weeks from the day the database was seeded, so look a few days ahead, in Turkish time.
$turkey = try { [TimeZoneInfo]::FindSystemTimeZoneById('Europe/Istanbul') } catch { [TimeZoneInfo]::FindSystemTimeZoneById('Turkey Standard Time') }
$today = [TimeZoneInfo]::ConvertTimeFromUtc([DateTime]::UtcNow, $turkey).Date
function Find-Trips([int]$origin, [int]$destination) {
    foreach ($offset in 2, 3, 4, 5, 6, 7, 1) {
        $date = $today.AddDays($offset).ToString('yyyy-MM-dd')
        $r = Call (Send 'GET' "$Api/api/trips?originCityId=$origin&destinationCityId=$destination&date=$date&page=1&size=20")
        $items = @($r.Json.items | Where-Object { $_ })
        if ($items.Count -gt 0) { return $items }
    }
    return @()
}

function Get-Seats([string]$tripId) { @((Call (Send 'GET' "$Api/api/trips/$tripId/seats")).Json.seats) }
function Get-Seat([string]$tripId, [int]$number) { @(Get-Seats $tripId | Where-Object { $_.seatNumber -eq $number })[0] }
function Test-Free($seat) { $seat -and $seat.status -eq 'Available' -and $null -eq $seat.restrictedToGender }

$exitCode = 0
try {
    # --- Public surface ---------------------------------------------------------------------------------------------
    $tomorrow = $today.AddDays(1).ToString('yyyy-MM-dd')

    $r = Call (Send 'GET' "$Api/health")
    Check 'B01' 'Sağlık kontrolü' ($r.Status -eq 200) "HTTP $($r.Status)"
    if ($r.Status -ne 200) { throw "API $Api adresinde yanıt vermiyor." }

    $r = Call (Send 'GET' "$Api/api/trips?originCityId=abc&destinationCityId=34&date=$tomorrow&page=1&size=20")
    Check 'B02' 'Hatalı sorgu parametresi 400 + ProblemDetails' ($r.Status -eq 400 -and (Code $r) -eq 'validation_failed') "HTTP $($r.Status), code=$(Code $r)"

    $r = Call (Send 'GET' "$Api/api/trips?originCityId=6&destinationCityId=34&date=$tomorrow&page=1&size=1000")
    Check 'B03' 'Sayfa boyutu üst sınırı (size=1000) 400' ($r.Status -eq 400) "HTTP $($r.Status), code=$(Code $r)"

    $r = Call (Send 'GET' "$Api/api/trips/$([guid]::NewGuid())/seats")
    Check 'B04' 'Olmayan seferin koltukları 404' ($r.Status -eq 404 -and (Code $r) -eq 'not_found') "HTTP $($r.Status), code=$(Code $r)"

    $r = Call (Send 'GET' "$Api/api/bookings")
    Check 'B05' 'Girişsiz rezervasyon listesi 401' ($r.Status -eq 401) "HTTP $($r.Status)"

    $r = Call (Send 'GET' "$Api/api/cities")
    $nosniff = $r.Headers.Contains('X-Content-Type-Options') -and (($r.Headers.GetValues('X-Content-Type-Options') -join '') -eq 'nosniff')
    $referrer = $r.Headers.Contains('Referrer-Policy')
    Check 'B06' 'Güvenlik başlıkları (nosniff, Referrer-Policy)' ($nosniff -and $referrer) "nosniff=$nosniff, referrer=$referrer, il sayısı=$(@($r.Json).Count)"

    # CORS: the preflight of a foreign origin must not be allowed, the Blazor origin's must be.
    $evil = Call (Send 'OPTIONS' "$Api/api/bookings" -headers @{ Origin = 'http://evil.example'; 'Access-Control-Request-Method' = 'POST' })
    $good = Call (Send 'OPTIONS' "$Api/api/bookings" -headers @{ Origin = $Web; 'Access-Control-Request-Method' = 'POST' })
    $evilAllowed = $evil.Headers.Contains('Access-Control-Allow-Origin')
    $goodAllowed = $good.Headers.Contains('Access-Control-Allow-Origin')
    Check 'B07' 'CORS yalnızca Blazor kaynağına açık' ((-not $evilAllowed) -and $goodAllowed) "yabancı kaynak=$evilAllowed, web=$goodAllowed"

    $page = $null
    try { $page = $http.GetAsync("$Web/").GetAwaiter().GetResult() } catch { }
    if ($null -eq $page) {
        Skip 'B08' 'Web sayfasında CSP var, script-src unsafe-inline yok' "web arayüzü $Web adresinde çalışmıyor"
    }
    else {
        $html = $page.Content.ReadAsStringAsync().GetAwaiter().GetResult()
        $csp = ($html -match 'Content-Security-Policy') -or $page.Headers.Contains('Content-Security-Policy')
        $unsafeInlineScript = $html -match "script-src[^;""]*'unsafe-inline'"
        Check 'B08' 'Web sayfasında CSP var, script-src unsafe-inline yok' ($csp -and -not $unsafeInlineScript) "csp=$csp, satır içi betik serbest=$unsafeInlineScript"
    }

    # --- Sign-in and roles --------------------------------------------------------------------------------------------
    $p1 = Login 'yolcu@example.com' $password
    $p2 = Login 'doluluk.yolcusu@example.com' $password
    $admin = Login 'firma.yonetici@example.com' $password
    Check 'B09' 'Demo hesaplarıyla giriş' ($p1.Status -eq 200 -and $p2.Status -eq 200 -and $admin.Status -eq 200) "yolcu=$($p1.Status), doluluk=$($p2.Status), firma=$($admin.Status)"
    if ($p1.Status -ne 200 -or $p2.Status -ne 200 -or $admin.Status -ne 200) { throw 'Demo hesaplarıyla giriş yapılamadı. Demo verisi yüklü mü, parola doğru mu?' }
    $t1 = $p1.Json.accessToken; $t2 = $p2.Json.accessToken; $ta = $admin.Json.accessToken

    $parts = $t1.Split('.')
    $sig = $parts[2]
    $flipped = $(if ($sig[5] -eq 'A') { 'B' } else { 'A' })
    $tampered = $parts[0] + '.' + $parts[1] + '.' + $sig.Substring(0, 5) + $flipped + $sig.Substring(6)
    $r = Call (Send 'GET' "$Api/api/bookings" -token $tampered)
    Check 'B10' 'İmzası bozulmuş JWT 401' ($r.Status -eq 401) "HTTP $($r.Status)"

    $r = Call (Send 'GET' "$Api/api/company/trips?page=1&size=10" -token $t1)
    Check 'B11' 'Yolcu firma ucuna 403' ($r.Status -eq 403) "HTTP $($r.Status), code=$(Code $r)"

    $r = Call (Send 'POST' "$Api/api/bookings" @{ tripId = [guid]::NewGuid().ToString(); passengers = @(@{ seatNumber = 1; fullName = 'Ali Veli'; gender = 'Male' }); paymentToken = 'tok_success' } -token $ta -headers (NewKey))
    Check 'B12' 'Firma yöneticisi bilet alamaz 403' ($r.Status -eq 403) "HTTP $($r.Status)"

    # The demo company admin runs Anadolu Ekspres; İzmir → İstanbul is also run by another company.
    $foreign = @(Find-Trips 35 34 | Where-Object { $_.companyName -ne 'Anadolu Ekspres' })[0]
    if ($foreign) {
        $r = Call (Send 'GET' "$Api/api/company/trips/$($foreign.tripId)" -token $ta)
        Check 'B13' 'Başka firmanın seferi 404 (IDOR)' ($r.Status -eq 404) "HTTP $($r.Status), code=$(Code $r), sefer: $($foreign.companyName)"
        $r = Call (Send 'POST' "$Api/api/company/trips/$($foreign.tripId)/cancel" @{ } -token $ta)
        Check 'B14' 'Başka firmanın seferini iptal 404' ($r.Status -eq 404) "HTTP $($r.Status), code=$(Code $r)"
    }
    else {
        Check 'B13' 'Başka firmanın seferi 404 (IDOR)' $false 'İzmir → İstanbul yönünde başka firmanın seferi bulunamadı'
        Check 'B14' 'Başka firmanın seferini iptal 404' $false 'sefer bulunamadı'
    }

    # --- Purchase: a quiet regional trip and seats that are free now -----------------------------------------------
    # Van → Bitlis. Seat A and its neighbour B are free; two more free seats for the payment errors.
    $trip = @(Find-Trips 65 13)[0]
    if (-not $trip) { throw 'Van → Bitlis seferi bulunamadı. Demo verisi iki hafta sonra biter: veritabanını silip API''yi yeniden başlatın.' }
    $tripId = $trip.tripId
    $seats = Get-Seats $tripId
    $free = @($seats | Where-Object { Test-Free $_ })
    $seatA = $null; $seatB = $null
    foreach ($s in $free) {
        if ($s.adjacentSeatNumber -and @($free | Where-Object { $_.seatNumber -eq $s.adjacentSeatNumber }).Count -gt 0) { $seatA = $s.seatNumber; $seatB = $s.adjacentSeatNumber; break }
    }
    $singles = @($free | Where-Object { $_.seatNumber -ne $seatA -and $_.seatNumber -ne $seatB } | Select-Object -First 2 | ForEach-Object { $_.seatNumber })
    if (-not $seatA -or $singles.Count -lt 2) { throw "Van → Bitlis seferinde ($tripId) yan yana iki boş koltuk ve iki boş koltuk daha bulunamadı." }

    $body = @{ tripId = $tripId; passengers = @(@{ seatNumber = $seatA; fullName = 'Mert Ak'; gender = 'Male' }); paymentToken = 'tok_success' }
    $r = Call (Send 'POST' "$Api/api/bookings" $body -token $t1)
    Check 'B20' 'Idempotency-Key olmadan 400' ($r.Status -eq 400) "HTTP $($r.Status), code=$(Code $r)"

    $six = @{ tripId = $tripId; passengers = @(1..6 | ForEach-Object { @{ seatNumber = $_; fullName = 'Ali Veli'; gender = 'Male' } }); paymentToken = 'tok_success' }
    $r = Call (Send 'POST' "$Api/api/bookings" $six -token $t1 -headers (NewKey))
    Check 'B21' 'Altı yolcu (üst sınır 5) 400' ($r.Status -eq 400) "HTTP $($r.Status), code=$(Code $r)"

    $long = @{ tripId = $tripId; passengers = @(@{ seatNumber = $seatA; fullName = ('A' * 400); gender = 'Male' }); paymentToken = 'tok_success' }
    $r = Call (Send 'POST' "$Api/api/bookings" $long -token $t1 -headers (NewKey))
    Check 'B22' '400 karakterlik ad 400' ($r.Status -eq 400) "HTTP $($r.Status)"

    $r = Call (Send 'POST' "$Api/api/bookings" -raw '{"tripId": "x", "passengers": [' -token $t1 -headers (NewKey))
    $leak = $r.Text -match 'at BusTicket|StackTrace|Exception'
    Check 'B23' 'Bozuk JSON 400, iç ayrıntı sızmaz' ($r.Status -eq 400 -and -not $leak) "HTTP $($r.Status), sızıntı=$leak"

    # Twenty parallel purchases of seat A (PLAN §11): exactly one 201, the rest 409, never 500.
    $keys = 1..20 | ForEach-Object { [guid]::NewGuid().ToString() }
    $raceBody = @{ tripId = $tripId; passengers = @(@{ seatNumber = $seatA; fullName = 'Yarış Yolcusu'; gender = 'Female' }); paymentToken = 'tok_success' }
    $tasks = @($keys | ForEach-Object { $http.SendAsync((Send 'POST' "$Api/api/bookings" $raceBody -token $t1 -headers @{ 'Idempotency-Key' = $_ })) })
    [System.Threading.Tasks.Task]::WaitAll([System.Threading.Tasks.Task[]]$tasks)
    $codes = [int[]]@($tasks | ForEach-Object { [int]$_.Result.StatusCode })
    $created = @($codes | Where-Object { $_ -eq 201 }).Count
    $conflict = @($codes | Where-Object { $_ -eq 409 }).Count
    $errors = @($codes | Where-Object { $_ -ge 500 }).Count
    Check 'B24' '20 eşzamanlı istek aynı koltuğa: 1×201, 19×409, 0×5xx' ($created -eq 1 -and $conflict -eq 19 -and $errors -eq 0) "201=$created, 409=$conflict, 5xx=$errors (koltuk $seatA)"
    $winner = $null; $winnerKey = $null
    $winnerIndex = [Array]::IndexOf($codes, 201)
    if ($winnerIndex -ge 0) {
        $winnerKey = $keys[$winnerIndex]
        $winner = $tasks[$winnerIndex].Result.Content.ReadAsStringAsync().GetAwaiter().GetResult() | ConvertFrom-Json
    }
    $ticketId = $(if ($winner) { @($winner.tickets)[0].ticketId } else { $null })

    $taken = Get-Seat $tripId $seatA
    Check 'B25' 'Yarıştan sonra koltuk dolu, yolcusu kadın' ($taken.status -eq 'Unavailable' -and $taken.occupantGender -eq 'Female') "koltuk $seatA durum=$($taken.status), yolcu=$($taken.occupantGender)"

    $male = @{ tripId = $tripId; passengers = @(@{ seatNumber = $seatB; fullName = 'Mert Ak'; gender = 'Male' }); paymentToken = 'tok_success' }
    $r = Call (Send 'POST' "$Api/api/bookings" $male -token $t2 -headers (NewKey))
    Check 'B19' 'Kadın yolcunun yanına erkek 422 gender_rule_violation' ($winner -and $r.Status -eq 422 -and (Code $r) -eq 'gender_rule_violation') "HTTP $($r.Status), code=$(Code $r) (koltuk $seatB, yanı $seatA)"

    if ($winner) {
        $r = Call (Send 'POST' "$Api/api/bookings" $raceBody -token $t1 -headers @{ 'Idempotency-Key' = $winnerKey })
        $replayed = $r.Headers.Contains('Idempotent-Replayed')
        Check 'B26' 'Aynı anahtar + aynı gövde: aynı PNR, tekrar başlığı' ($r.Status -eq 201 -and $r.Json.pnr -eq $winner.pnr -and $replayed) "HTTP $($r.Status), aynı PNR=$($r.Json.pnr -eq $winner.pnr), tekrar başlığı=$replayed"

        $otherBody = @{ tripId = $tripId; passengers = @(@{ seatNumber = $seatB; fullName = 'Yarış Yolcusu'; gender = 'Female' }); paymentToken = 'tok_success' }
        $r = Call (Send 'POST' "$Api/api/bookings" $otherBody -token $t1 -headers @{ 'Idempotency-Key' = $winnerKey })
        Check 'B27' 'Aynı anahtar + farklı gövde 422' ($r.Status -eq 422 -and (Code $r) -eq 'idempotency_key_reuse') "HTTP $($r.Status), code=$(Code $r)"
    }
    else {
        Check 'B26' 'Aynı anahtar + aynı gövde: aynı PNR, tekrar başlığı' $false 'yarışta satın alma olmadı'
        Check 'B27' 'Aynı anahtar + farklı gövde 422' $false 'yarışta satın alma olmadı'
    }

    # --- Own data only: the booking the race created -----------------------------------------------------------------
    if ($winner) {
        $other = Call (Send 'GET' "$Api/api/bookings/$($winner.pnr)" -token $t2)
        $own = Call (Send 'GET' "$Api/api/bookings/$($winner.pnr)" -token $t1)
        Check 'B15' 'Başkasının PNR''ı 404, kendisininki 200 (IDOR)' ($other.Status -eq 404 -and $own.Status -eq 200) "başkası=$($other.Status), sahibi=$($own.Status)"

        $other = Call (Send 'GET' "$Api/api/tickets/$ticketId/pdf" -token $t2)
        $own = Call (Send 'GET' "$Api/api/tickets/$ticketId/pdf" -token $t1)
        Check 'B16' 'Başkasının bilet PDF''i 404, kendi PDF''i 200' ($other.Status -eq 404 -and $own.Status -eq 200 -and "$($own.ContentHeaders.ContentType)" -eq 'application/pdf') "başkası=$($other.Status), sahibi=$($own.Status) $($own.ContentHeaders.ContentType)"

        $r = Call (Send 'POST' "$Api/api/tickets/$ticketId/cancel" @{ } -token $t2)
        Check 'B17' 'Başkasının biletini iptal 404' ($r.Status -eq 404) "HTTP $($r.Status), code=$(Code $r)"
    }
    else {
        Check 'B15' 'Başkasının PNR''ı 404, kendisininki 200 (IDOR)' $false 'yarışta satın alma olmadı'
        Check 'B16' 'Başkasının bilet PDF''i 404, kendi PDF''i 200' $false 'yarışta satın alma olmadı'
        Check 'B17' 'Başkasının biletini iptal 404' $false 'yarışta satın alma olmadı'
    }

    $r = Call (Send 'GET' "$Api/api/bookings/'%20OR%20'1'='1" -token $t1)
    Check 'B18' 'SQL enjeksiyonu denemesi 500 vermez' ($r.Status -eq 404 -or $r.Status -eq 400) "HTTP $($r.Status)"

    # --- Payment errors ----------------------------------------------------------------------------------------------
    $declined = @{ tripId = $tripId; passengers = @(@{ seatNumber = $singles[0]; fullName = 'Ret Yolcusu'; gender = 'Male' }); paymentToken = 'tok_declined' }
    $r = Call (Send 'POST' "$Api/api/bookings" $declined -token $t1 -headers (NewKey))
    $after = Get-Seat $tripId $singles[0]
    Check 'B28' 'Reddedilen ödeme 402, koltuk boşa döner' ($r.Status -eq 402 -and (Code $r) -eq 'payment_declined' -and $after.status -eq 'Available') "HTTP $($r.Status), code=$(Code $r), koltuk $($singles[0])=$($after.status)"

    $gateway = @{ tripId = $tripId; passengers = @(@{ seatNumber = $singles[1]; fullName = 'Hata Yolcusu'; gender = 'Male' }); paymentToken = 'tok_gateway_error' }
    $r = Call (Send 'POST' "$Api/api/bookings" $gateway -token $t1 -headers (NewKey))
    $after = Get-Seat $tripId $singles[1]
    Check 'B29' 'Ödeme sağlayıcısı hatası 502, koltuk boşa döner' ($r.Status -eq 502 -and (Code $r) -eq 'payment_gateway_error' -and $after.status -eq 'Available') "HTTP $($r.Status), code=$(Code $r), koltuk $($singles[1])=$($after.status)"

    # Cancel the race winner's ticket twice: the second one is a conflict. This also frees seat A for the next run.
    if ($ticketId) {
        $quote = Call (Send 'GET' "$Api/api/tickets/$ticketId/refund-quote" -token $t1)
        $c1 = Call (Send 'POST' "$Api/api/tickets/$ticketId/cancel" @{ } -token $t1)
        $c2 = Call (Send 'POST' "$Api/api/tickets/$ticketId/cancel" @{ } -token $t1)
        Check 'B30' 'Bilet iptali 200, ikinci iptal 409' ($c1.Status -eq 200 -and $c2.Status -eq 409) "ilk=$($c1.Status) (iade %$($quote.Json.ratePercent)), ikinci=$($c2.Status) code=$(Code $c2)"
    }
    else {
        Check 'B30' 'Bilet iptali 200, ikinci iptal 409' $false 'yarışta satın alma olmadı'
    }

    # --- Refresh token rotation and reuse detection -----------------------------------------------------------------
    $s = Login 'yolcu@example.com' $password
    $first = $s.Json.refreshToken
    $rot = Call (Send 'POST' "$Api/api/auth/refresh" @{ refreshToken = $first })
    $second = $rot.Json.refreshToken
    $reuse = Call (Send 'POST' "$Api/api/auth/refresh" @{ refreshToken = $first })
    $later = Call (Send 'POST' "$Api/api/auth/refresh" @{ refreshToken = $second })
    Check 'B31' 'Refresh rotasyonu; eski token tekrarı bütün aileyi iptal eder' ($rot.Status -eq 200 -and $second -ne $first -and $reuse.Status -eq 401 -and $later.Status -eq 401) "rotasyon=$($rot.Status), eski token tekrar=$($reuse.Status), yeni token sonra=$($later.Status)"

    # --- Rate limit, last: it blocks this IP's sign-ins for a minute ---------------------------------------------------
    $statuses = 1..14 | ForEach-Object { (Call (Send 'POST' "$Api/api/auth/login" @{ email = "yok-$_@example.com"; password = 'yanlis-parola-123' })).Status }
    $limited = @($statuses | Where-Object { $_ -eq 429 }).Count
    Check 'B32' 'Giriş ucunda hız sınırı (429)' ($limited -gt 0 -and -not ($statuses -contains 500)) "durumlar: $($statuses -join ',')"
}
catch {
    Write-Host "Betik yarıda kaldı: $($_.Exception.Message)" -ForegroundColor Red
    $exitCode = 1
}
finally {
    $http.Dispose()
}

$results | Sort-Object Id | Format-Table -AutoSize -Wrap | Out-String -Width 220 | Write-Host
$passed = @($results | Where-Object { $_.Result -eq 'GEÇTİ' }).Count
$failed = @($results | Where-Object { $_.Result -eq 'KALDI' }).Count
$skipped = @($results | Where-Object { $_.Result -eq 'ATLANDI' }).Count
Write-Host ('{0} geçti, {1} kaldı, {2} atlandı (toplam {3}/32 kontrol çalıştı)' -f $passed, $failed, $skipped, $results.Count)
if ($failed -gt 0 -or $results.Count -lt 32) { $exitCode = 1 }
exit $exitCode
