<#
.SYNOPSIS
    Mutation tests: breaks six important rules on purpose, one at a time, and checks that the test suite turns red.

.DESCRIPTION
    Each mutation changes one line of the source, builds the solution into a separate artifacts folder and runs the
    test projects that should catch it. A mutation is "killed" when at least one test fails. It "survives" when every
    test still passes: then that rule is not really tested.

    The file is restored byte for byte after each mutation, also when a step fails or the run is stopped with Ctrl+C.
    The files the script changes must have no uncommitted changes, so that a run killed from outside can always be
    undone with git checkout.

    Do not run it while the API or the tests run from the same source with dotnet run or dotnet watch: they would pick
    up the mutated code. It takes a few minutes.

.EXAMPLE
    .\tests\scripts\Invoke-MutationTests.ps1

.EXAMPLE
    .\tests\scripts\Invoke-MutationTests.ps1 -SkipBaseline -Report mutation-report.txt
#>
[CmdletBinding()]
param(
    # Build output of the mutated code; kept apart from the normal bin and obj folders.
    [string]$Artifacts,
    # Optional text file for the summary.
    [string]$Report,
    # Skip the first run on the unchanged code (it proves the suite is green before anything is broken).
    [switch]$SkipBaseline
)

$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if (-not $Artifacts) { $Artifacts = Join-Path $repo 'artifacts\mutation' }

$mutations = @(
    @{ Id = 'M1'; Name = 'Write skew: komşu koltuğa Touch() yapılmıyor'; File = 'src/BusTicket.Domain/Bookings/SeatClaims.cs'
       From = 'neighbour.Touch();'; To = '// neighbour.Touch();'; Projects = @('BusTicket.UnitTests', 'BusTicket.IntegrationTests') },
    @{ Id = 'M2'; Name = 'IDOR: PNR ile başkasının rezervasyonu okunabiliyor'; File = 'src/BusTicket.Application/Bookings/BookingService.cs'
       From = '.Where(b => b.Pnr == normalized && b.UserId == userId)'; To = '.Where(b => b.Pnr == normalized)'; Projects = @('BusTicket.IntegrationTests') },
    @{ Id = 'M3'; Name = 'İade sınırı 12 saat yerine 11 saat'; File = 'src/BusTicket.Domain/Bookings/RefundPolicy.cs'
       From = 'new RefundTier(TimeSpan.FromHours(12), 90)'; To = 'new RefundTier(TimeSpan.FromHours(11), 90)'; Projects = @('BusTicket.UnitTests', 'BusTicket.IntegrationTests') },
    @{ Id = 'M4'; Name = 'IDOR: başkasının biletine erişim (iptal, PDF)'; File = 'src/BusTicket.Application/Tickets/TicketService.cs'
       From = 'where ticket.Id == ticketId && booking.UserId == userId &&'; To = 'where ticket.Id == ticketId &&'; Projects = @('BusTicket.IntegrationTests') },
    @{ Id = 'M5'; Name = 'Yan koltuk cinsiyet kuralı devre dışı'; File = 'src/BusTicket.Domain/Bookings/SeatSelectionPolicy.cs'
       From = '&& neighbour.OccupantGender != request.Gender'; To = '&& neighbour.OccupantGender != request.Gender && false'; Projects = @('BusTicket.UnitTests', 'BusTicket.IntegrationTests') },
    # The same RevokeFamilyAsync call also ends the session of a deactivated user, so the comment line above the
    # reuse branch is part of the match to pick the right one. The reuse is still refused and audited; only the
    # rest of the token family stays alive.
    @{ Id = 'M6'; Name = 'Refresh token tekrarında oturum ailesi iptal edilmiyor'; File = 'src/BusTicket.Application/Auth/AuthService.cs'
       From = "end every session of this login.`n            await RevokeFamilyAsync("; To = "end every session of this login.`n            // await RevokeFamilyAsync("; Projects = @('BusTicket.IntegrationTests') }
)

$lines = New-Object System.Collections.Generic.List[string]
function Write-Line([string]$text, [string]$color = '') {
    if ($color) { Write-Host $text -ForegroundColor $color } else { Write-Host $text }
    $lines.Add($text)
}

function Invoke-Build {
    $out = & dotnet build BusTicket.slnx --artifacts-path $Artifacts -v q 2>&1 | ForEach-Object { "$_" }
    if ($LASTEXITCODE -ne 0) {
        $out | Where-Object { $_ -match 'error' } | Select-Object -First 5 | ForEach-Object { Write-Line "      $_" }
        return $false
    }
    return $true
}

function Invoke-Tests([string[]]$projects) {
    $summary = @(); $failedNames = @(); $failedCount = 0; $allGreen = $true
    foreach ($p in $projects) {
        $out = & dotnet test --project "tests\$p" --artifacts-path $Artifacts --no-build 2>&1 | ForEach-Object { "$_" }
        if ($LASTEXITCODE -ne 0) { $allGreen = $false }
        $total = @($out | ForEach-Object { if ($_ -match '^\s*total:\s*(\d+)') { [int]$Matches[1] } } | Select-Object -Last 1)
        $failed = @($out | ForEach-Object { if ($_ -match '^\s*failed:\s*(\d+)') { [int]$Matches[1] } } | Select-Object -Last 1)
        $f = $(if ($failed.Count -gt 0) { $failed[0] } else { 0 })
        $failedCount += $f
        $summary += ('{0}: {1} testten {2} kırmızı' -f $p, $(if ($total.Count -gt 0) { $total[0] } else { '?' }), $f)
        $failedNames += $out | Where-Object { $_ -cmatch '^\s*failed\s+[A-Za-z_]' } | ForEach-Object { ($_ -replace '^\s*failed\s+', '' -replace '\s*\(\d[^)]*\)\s*$', '').Trim() }
    }
    [pscustomobject]@{ AllGreen = $allGreen; FailedCount = $failedCount; Summary = ($summary -join ' | '); FailedNames = $failedNames }
}

# An interrupted run must be undoable with git, so the files must match the last commit.
Push-Location $repo
$dirty = @(& git status --porcelain -- ($mutations | ForEach-Object { $_.File }))
Pop-Location
if ($dirty.Count -gt 0) {
    Write-Host 'Bu dosyalarda kaydedilmemiş değişiklik var; önce commit edin ya da geri alın:' -ForegroundColor Red
    $dirty | ForEach-Object { Write-Host "  $_" }
    exit 1
}

$previousLanguage = $env:DOTNET_CLI_UI_LANGUAGE
$previousNoLogo = $env:DOTNET_NOLOGO
$exitCode = 0
Push-Location $repo
try {
    # English test output, so the summary lines can be read whatever the machine's language.
    $env:DOTNET_CLI_UI_LANGUAGE = 'en'
    $env:DOTNET_NOLOGO = '1'

    if (-not $SkipBaseline) {
        Write-Line 'Önce bozulmamış kodla: derleme ve testler...'
        if (-not (Invoke-Build)) { throw 'Bozulmamış kod derlenmedi.' }
        $base = Invoke-Tests @('BusTicket.UnitTests', 'BusTicket.IntegrationTests')
        Write-Line "    $($base.Summary)"
        if (-not $base.AllGreen) { throw 'Bozulmamış kodda testler kırmızı; mutasyon sonuçları anlamsız olur.' }
    }

    foreach ($m in $mutations) {
        $path = Join-Path $repo $m.File
        $original = [IO.File]::ReadAllBytes($path)
        $bom = $original.Length -ge 3 -and $original[0] -eq 0xEF -and $original[1] -eq 0xBB -and $original[2] -eq 0xBF
        $skip = $(if ($bom) { 3 } else { 0 })
        $text = (New-Object System.Text.UTF8Encoding $false).GetString($original, $skip, $original.Length - $skip)
        # A mutation point that spans lines is written with `n; match the line endings the file has on this machine.
        $eol = $(if ($text.Contains("`r`n")) { "`r`n" } else { "`n" })
        $from = $m.From.Replace("`n", $eol)
        $to = $m.To.Replace("`n", $eol)
        $occurrences = [regex]::Matches($text, [regex]::Escape($from)).Count
        if ($occurrences -ne 1) {
            Write-Line "$($m.Id) $($m.Name): mutasyon noktası $occurrences kez bulundu, tam bir kez olmalı. Kod değişmiş olabilir." 'Yellow'
            $exitCode = 1
            continue
        }

        try {
            [IO.File]::WriteAllText($path, $text.Replace($from, $to), (New-Object System.Text.UTF8Encoding $bom))
            if (-not (Invoke-Build)) {
                Write-Line "$($m.Id) $($m.Name): bozulmuş kod derlenmedi" 'Yellow'
                $exitCode = 1
                continue
            }
            $run = Invoke-Tests $m.Projects
            if ($run.FailedCount -gt 0) {
                Write-Line "$($m.Id) YAKALANDI  $($m.Name)" 'Green'
            }
            else {
                Write-Line "$($m.Id) HAYATTA KALDI  $($m.Name): hiçbir test kırılmadı" 'Red'
                $exitCode = 1
            }
            Write-Line "    $($run.Summary)"
            $run.FailedNames | ForEach-Object { Write-Line "      $_" }
        }
        finally {
            [IO.File]::WriteAllBytes($path, $original)
        }
    }

    $after = @(& git status --porcelain -- ($mutations | ForEach-Object { $_.File }))
    if ($after.Count -eq 0) { Write-Line 'Kaynak dosyalar geri yüklendi, git status temiz.' }
    else { Write-Line "Geri yükleme sonrası değişiklik görünüyor: $($after -join ', ')" 'Red'; $exitCode = 1 }
}
catch {
    Write-Line "Betik yarıda kaldı: $($_.Exception.Message)" 'Red'
    $exitCode = 1
}
finally {
    $env:DOTNET_CLI_UI_LANGUAGE = $previousLanguage
    $env:DOTNET_NOLOGO = $previousNoLogo
    Pop-Location
}

if ($Report) { $lines | Set-Content -Encoding UTF8 -Path $Report }
exit $exitCode
