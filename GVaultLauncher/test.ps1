# Tests G-Port and writes a report with pictures: "Test results\Report.html", beside this folder.
# Everything is silent, no game is started, and your own library is only read. Double-click "Test G-Port.cmd", or:
#   test.ps1              builds G-Port, tests it, and looks at the copy that is installed
#   test.ps1 -Installed   only the installed copy: a few seconds
#   test.ps1 -Live        also asks GitHub for the newest version, once
#   test.ps1 -Full        also speed, memory and leaks, with a copy of your own library, compared with the last time: about 13 minutes.
#                         Leave the PC alone meanwhile, else the numbers are not fair. -Only Tiles,Sky measures only those themes.
param([switch]$Installed, [switch]$Live, [switch]$Full, [string[]]$Only, [switch]$NoOpen, [string]$Out)
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $Out) { $Out = Join-Path (Split-Path -Parent $here) 'Test results' }
$clock = [Diagnostics.Stopwatch]::StartNew()
$results = New-Object Collections.ArrayList
$shots = New-Object Collections.ArrayList

# state: ok, look (you decide whether it is right) or FAIL
function Add-Result($group, $what, $state, $more) {
    [void]$results.Add([pscustomobject]@{ Group = $group; What = $what; State = $state; More = $more })
    if ($state -ne 'ok') { Write-Host ("  {0,-5} {1}: {2} {3}" -f $state, $group, $what, $more) -ForegroundColor $(if ($state -eq 'FAIL') { 'Red' } else { 'Yellow' }) }
}
function Test-That($group, $what, [bool]$good, $more, $else = 'FAIL') { Add-Result $group $what $(if ($good) { 'ok' } else { $else }) $(if (-not $good) { $more }) }
function Read-Text($path) { # also while G-Port has it open
    $f = [IO.File]::Open($path, 'Open', 'Read', 'ReadWrite, Delete')
    try { (New-Object IO.StreamReader($f, [Text.Encoding]::UTF8)).ReadToEnd() } finally { $f.Dispose() }
}
function Read-Json($path) { $v = Read-Text $path | ConvertFrom-Json; if ($null -eq $v) { throw 'empty' }; $v }
function Get-Print($path) { if (Test-Path -LiteralPath $path) { (Get-FileHash -LiteralPath $path).Hash } else { 'none' } }

# ---- Speed, memory and leaks ----
$numbers = New-Object Collections.ArrayList # what was measured
function Add-Number($name, [double]$value, $unit, [double]$slack) { [void]$numbers.Add([pscustomobject]@{ Name = $name; Value = [math]::Round($value, 1); Unit = $unit; Slack = $slack; Before = $null; Worse = $false }) }

# A copy of the user's own library with its pictures, or the made-up one
function New-Sample($dir, $theme) {
    [void](New-Item -ItemType Directory -Force "$dir\data")
    if (Test-Path -LiteralPath "$data\library.json") {
        Copy-Item "$data\*" "$dir\data" -Recurse -Force
        Remove-Item "$dir\data\log.txt", "$dir\data\backups", "$dir\data\damaged" -Recurse -Force -ErrorAction SilentlyContinue
        $s = Read-Json "$dir\data\settings.json"
        foreach ($p in @{ Theme = $theme; Fullscreen = $false; SetUp = $true; ScanOnStart = $false; Language = 'English' }.GetEnumerator()) { $s | Add-Member $p.Key $p.Value -Force }
        [IO.File]::WriteAllText("$dir\data\settings.json", (ConvertTo-Json $s -Depth 6 -Compress))
    }
    else { [IO.File]::WriteAllText("$dir\data\library.json", $games); [IO.File]::WriteAllText("$dir\data\settings.json", "{`"Theme`":`"$theme`",`"SetUp`":true,`"ScanOnStart`":false,`"Fullscreen`":false}") }
}
function Start-Measure($name, $theme) {
    $dir = Join-Path $Out "speed $name"
    New-Sample $dir $theme
    $p = Start-Process "$bin\G-Port.exe" "--selftest `"$dir`" --launch $name" -PassThru
    [void]$p.Handle
    [pscustomobject]@{ P = $p; Dir = $dir; Name = $name; Theme = $theme }
}
# Waits for it and gives back the lines of its report
function Complete-Measure($r, $group, $limit) {
    $ended = $r.P.WaitForExit($limit * 1000)
    if (-not $ended) { $r.P.Kill(); [void]$r.P.WaitForExit(5000) }
    $file = "$($r.Dir)\report.txt"; $lines = @()
    if (-not $ended) { Add-Result $group 'ends in time' 'FAIL' "stopped after $limit seconds" }
    elseif (-not (Test-Path -LiteralPath $file)) { Add-Result $group 'ends by itself' 'FAIL' "it crashed, code $($r.P.ExitCode)" }
    else {
        $lines = [IO.File]::ReadAllLines($file)
        foreach ($l in $lines) { if ($l -match '^(ok  |FAIL)  (.*)$') { Test-That $group $Matches[2] ($Matches[1] -eq 'ok  ') } }
    }
    foreach ($s in 1..20) { try { if (Test-Path -LiteralPath "$($r.Dir)\data") { Remove-Item -LiteralPath "$($r.Dir)\data" -Recurse -Force -ErrorAction Stop }; break } catch { Start-Sleep -Milliseconds 250 } }
    , $lines
}
function Measure-All {
    $themes = 'Classic', 'Sky', 'Horizon', 'Tiles', 'Still water', 'Shizuka Night' | Where-Object { -not $Only -or $Only -contains $_ }
    $kept = Join-Path (Split-Path -Parent $here) 'Speed history.json'
    $old = @(); if (Test-Path -LiteralPath $kept) { $old = @(Read-Json $kept) }
    $last = @{}; foreach ($run in $old) { foreach ($x in $run.Numbers) { $last[$x.Name] = [double]$x.Value } }
    # Leaks: they do not depend on the speed, so three at a time
    Write-Host 'Leaks, three themes at a time...'
    for ($i = 0; $i -lt @($themes).Count; $i += 3) {
        $some = foreach ($t in @($themes)[$i..($i + 2)]) { if ($t) { Start-Measure "leaks-$($t -replace ' ', '_')" $t } }
        foreach ($r in $some) { [void](Complete-Measure $r "$($r.Theme), leaks" 240); Write-Host "  done  $($r.Theme)" }
    }
    # Speed: one at a time, nothing else runs
    Write-Host 'Starting, five times...'
    $starts = foreach ($n in 0..5) { $r = Start-Measure 'startup' 'Classic'; $l = Complete-Measure $r 'Starting' 60; if ($n -and "$l" -match 'start (\d+) ms') { [int]$Matches[1] } } # the first one is only to warm up
    if ($starts) { Add-Number 'Start, until the window is drawn' (@($starts | Sort-Object)[[int][math]::Floor(@($starts).Count / 2)]) 'ms' 150 }
    Write-Host 'Smoothness, one theme after the other...'
    foreach ($t in $themes) {
        # Another program that works for a moment spoils the numbers: what looks worse is measured once more, and the better one counts
        $best = @{}; $order = @()
        foreach ($try in 1, 2) {
            $from = $results.Count
            $l = Complete-Measure (Start-Measure "hop-$($t -replace ' ', '_')" $t) "$t, smoothness" 180
            foreach ($x in $l) {
                if ($x -match '^\s+(.+?): (\d+) frames a second, usual [\d.,]+ ms, slowest 1 in 100 ([\d.,]+) ms, worst ([\d.,]+) ms') {
                    foreach ($v in @("$($Matches[1]), slowest 1 in 100 frames", $Matches[3]), @("$($Matches[1]), worst frame", $Matches[4])) {
                        $ms = [double]($v[1] -replace ',', '.')
                        if (-not $best.ContainsKey($v[0])) { $order += $v[0]; $best[$v[0]] = $ms } elseif ($ms -lt $best[$v[0]]) { $best[$v[0]] = $ms }
                    }
                }
            }
            $failed = @($results | Select-Object -Skip $from | Where-Object { $_.State -eq 'FAIL' })
            $worse = @($order | Where-Object { $last.ContainsKey($_) -and $best[$_] - $last[$_] -gt $(if ($_ -like '*worst frame') { 25 } else { 6 }) })
            if ($try -eq 2 -or -not ($failed -or $worse)) { break }
            Write-Host "  again $t"
            while ($results.Count -gt $from) { $results.RemoveAt($results.Count - 1) }
        }
        foreach ($k in $order) { Add-Number $k $best[$k] 'ms' $(if ($k -like '*worst frame') { 25 } else { 6 }) }
        Write-Host "  done  $t"
    }
    Write-Host 'Memory and processor, through every game and page...'
    $l = Complete-Measure (Start-Measure 'memory' 'Classic') 'Memory' 300
    foreach ($x in $l) {
        if ($x -match '^mem   (home, first game|after round \d|resting on home): (\d+) MB') { Add-Number "Memory, $($Matches[1])" $Matches[2] 'MB' 40 }
        if ($x -match '^mem   highest: (\d+) MB') { Add-Number 'Memory, highest' $Matches[1] 'MB' 60 }
        if ($x -match '^cpu   (.+): (\d+)% of one core') {
            Add-Number "Processor, after much use, $($Matches[1])" $Matches[2] '% of one core' 15
            Test-That 'Memory' "it calms down after much use, $($Matches[1]): $($Matches[2])% of one core" ([int]$Matches[2] -lt 60) 'something works on and on'
        }
    }
    Write-Host 'At rest...'
    foreach ($t in 'Classic', 'Shizuka Night') {
        $l = Complete-Measure (Start-Measure "idle-$($t -replace ' ', '_')" $t) "$t, at rest" 120
        foreach ($x in $l) { if ($x -match '^idle  (.+?): (\d+)% of one core') { Add-Number "Processor, $t, $($Matches[1])" $Matches[2] '% of one core' 35 } }
    }
    # Against the last time on this PC
    foreach ($x in $numbers) {
        if ($last.ContainsKey($x.Name)) {
            $x.Before = $last[$x.Name]
            $x.Worse = $x.Value - $x.Before -gt $x.Slack -and $x.Value -gt $x.Before * 1.2
            Test-That 'Compared with the last time' "$($x.Name): $($x.Value) $($x.Unit)" (-not $x.Worse) "it was $($x.Before)" 'look'
        }
    }
    $new = [pscustomobject]@{ When = (Get-Date).ToString('yyyy-MM-dd HH:mm'); Version = $version; Numbers = @($numbers | Select-Object Name, Value, Unit) }
    [IO.File]::WriteAllText($kept, (ConvertTo-Json @(@($old) + $new | Select-Object -Last 40) -Depth 5))
}

# Only a folder that this script made is ever emptied.
$mark = Join-Path $Out 'made by test.ps1'
if (Test-Path -LiteralPath $Out) {
    if (-not (Test-Path -LiteralPath $mark) -and (Get-ChildItem -LiteralPath $Out -Force)) { throw "$Out holds other files. Choose another folder with -Out." }
    Get-ChildItem -LiteralPath $Out -Force | Where-Object { $_.FullName -ne $mark } | Remove-Item -Recurse -Force
}
[void](New-Item -ItemType Directory -Force $Out)
[IO.File]::WriteAllText($mark, '')

$version = [regex]::Match([IO.File]::ReadAllText("$here\src\App\Core.cs"), 'Version = "([\d.]+)"').Groups[1].Value
$data = Join-Path $env:LOCALAPPDATA 'G-Port\data'
$own = 'library.json', 'settings.json', 'history.json' | ForEach-Object { Join-Path $data $_ }
Write-Host "Testing G-Port $version. No sound, and no game is started."

if (-not $Installed) {
    # ---- Build ----
    Write-Host 'Building...'
    $bin = Join-Path $Out 'program'
    [void](New-Item -ItemType Directory $bin)
    $env:GPORT_SILENT = '1'
    $env:GPORT_DATA = Join-Path $Out 'nobody' # whatever goes wrong, not the real library
    $builds = foreach ($b in @(@('usual', 'The program', ''), @('tests', 'The program with its tests', '-Tests'))) {
        $exe = if ($b[0] -eq 'usual') { "$bin\usual.exe" } else { "$bin\G-Port.exe" }
        $p = Start-Process powershell "-NoProfile -ExecutionPolicy Bypass -File `"$here\build.ps1`" $($b[2]) -Out `"$exe`"" -PassThru -WindowStyle Hidden -RedirectStandardOutput "$Out\build $($b[0]).txt" -RedirectStandardError "$Out\build $($b[0]) errors.txt"
        [void]$p.Handle
        [pscustomobject]@{ P = $p; Name = $b[1]; Exe = $exe; Log = "$Out\build $($b[0])" }
    }
    foreach ($b in $builds) {
        if (-not $b.P.WaitForExit(180000)) { $b.P.Kill() }
        Test-That 'Build' "$($b.Name) can be built" ($b.P.ExitCode -eq 0 -and (Test-Path -LiteralPath $b.Exe)) ((Get-Content "$($b.Log).txt", "$($b.Log) errors.txt" | Select-Object -Last 6) -join "`n")
    }
    if (Test-Path "$bin\usual.exe") { $v = (Get-Item "$bin\usual.exe").VersionInfo.ProductVersion; Test-That 'Build' "Windows shows version $version" ($v -eq $version) "it shows '$v'" }
    $user = [regex]::Escape("\Users\$env:USERNAME")
    $found = Get-ChildItem "$here\src", "$here\tests", "$here\*.ps1" -Recurse -File | Select-String -Pattern $user -List
    Test-That 'Build' 'no path of this PC in the source' (-not $found) (($found | ForEach-Object { $_.Path }) -join "`n")

    # ---- Tests, four at a time ----
    if (Test-Path "$bin\G-Port.exe") {
        foreach ($d in 'model', 'music', 'themes') { if (Test-Path "$here\$d") { Copy-Item "$here\$d" "$bin\$d" -Recurse } }
        # A made-up library, so that every PC tests the same
        $n = 0
        $games = foreach ($t in 'Paper Lanterns', 'Night Harbour', 'The Long Road of Quiet Rivers and Older Mountains', 'Skate Yard 2', 'Copper Sky', 'Little Comet', 'Winter Station', 'Glass Garden', 'Red Kite', 'Deep Signal', 'Moss', 'Last Ferry') {
            $n++
            @{ Id = "test$n"; Title = $t; Source = $(if ($n % 3) { 'Steam' } else { 'Emulated' }); Platform = $(if ($n % 3) { 'PC' } else { 'PlayStation 2' }); Launch = 'exe'; Target = "Z:\not there\$n.exe"; Installed = $true; Favorite = ($n -lt 4); PlaySeconds = 5000 * $n; Added = 1760000000 + $n }
        }
        $games = ConvertTo-Json @($games)
        $queue = New-Object Collections.Queue
        $queue.Enqueue(@('safe', 'Recovery, online switch, versions, names', 0, 25))
        $queue.Enqueue(@('social-logic', 'Bell and Steam status', 0, 1))
        foreach ($t in 'Classic', 'Sky', 'Horizon', 'Tiles', 'Still', 'Shizuka') {
            $title = switch ($t) { 'Still' { 'Still water' } 'Shizuka' { 'Shizuka Night' } default { $t } }
            $queue.Enqueue(@("safe-$t", "$title, English", 7, $(if ($t -eq 'Shizuka') { 7 } else { 6 })))
            $queue.Enqueue(@("safe-$t-Arabic", "$title, Arabic", 7, $(if ($t -eq 'Shizuka') { 8 } else { 7 })))
        }
        if ($Live) { $queue.Enqueue(@('safe-live', 'GitHub answers', 0, 2)) }
        $all = $queue.Count
        Write-Host "Running $all tests, about a minute..."
        $running = @()
        while ($queue.Count -or $running) {
            while ($queue.Count -and $running.Count -lt 4) {
                $t = $queue.Dequeue()
                $dir = Join-Path $Out $t[0]
                [void](New-Item -ItemType Directory "$dir\data")
                [IO.File]::WriteAllText("$dir\data\library.json", $games)
                [IO.File]::WriteAllText("$dir\data\settings.json", '{"Online":false,"SetUp":true,"ScanOnStart":false,"Intro":false}')
                $p = Start-Process "$bin\G-Port.exe" "--selftest `"$dir`" --launch $($t[0])" -PassThru
                [void]$p.Handle
                $running += [pscustomobject]@{ P = $p; Test = $t; Dir = $dir; Since = $clock.Elapsed.TotalSeconds; Web = @{} }
            }
            Start-Sleep -Milliseconds 250
            # Windows' own list of connections: a second witness for "off means off"
            foreach ($line in (netstat -ano -p TCP) + (netstat -ano -p TCPv6)) {
                if ($line -match '^\s*TCP\s+\S+\s+(\S+)\s+\S+\s+(\d+)\s*$') {
                    $to = $Matches[1]; $id = [int]$Matches[2]
                    if ($to -match '^(127\.|0\.0\.0\.0|\[::1?\])') { continue }
                    foreach ($r in $running) { if ($r.P.Id -eq $id) { $r.Web[$to] = 1 } }
                }
            }
            foreach ($r in @($running)) {
                $late = $clock.Elapsed.TotalSeconds - $r.Since -gt 120
                if (-not $r.P.HasExited -and -not $late) { continue }
                if (-not $r.P.HasExited) { $r.P.Kill(); [void]$r.P.WaitForExit(5000) }
                $running = @($running | Where-Object { $_ -ne $r })
                $group = $r.Test[1]; $report = "$($r.Dir)\report.txt"
                if ($late) { Add-Result $group 'ends in time' 'FAIL' 'stopped after 2 minutes' }
                elseif (-not (Test-Path -LiteralPath $report)) { Add-Result $group 'ends by itself' 'FAIL' "it crashed, code $($r.P.ExitCode)" }
                else {
                    $count = 0
                    $lines = [IO.File]::ReadAllLines($report)
                    for ($i = 0; $i -lt $lines.Count; $i++) {
                        if ($lines[$i] -notmatch '^(ok  |FAIL)  (.*)$') { continue }
                        $count++; $good = $Matches[1] -eq 'ok  '; $what = $Matches[2]; $more = @()
                        while ($i + 1 -lt $lines.Count -and $lines[$i + 1] -match '^\s+\S') { $i++; $more += $lines[$i].Trim() }
                        Test-That $group $what $good ($more -join "`n")
                    }
                    # A test that stops half way must not look like a good one
                    Test-That $group 'nothing was skipped' ($count -ge $r.Test[3]) "$count checks, $($r.Test[3]) expected"
                    Test-That $group 'its result agrees with its checks' ($r.P.ExitCode -eq @($lines -match '^FAIL  ').Count) "code $($r.P.ExitCode)"
                }
                if ($r.Test[2]) {
                    $pics = @(Get-ChildItem $r.Dir -Filter *.jpg | Sort-Object Name)
                    Test-That $group 'all pages were pictured' ($pics.Count -ge $r.Test[2]) "$($pics.Count) of $($r.Test[2])"
                    foreach ($f in $pics) {
                        $name = ($f.BaseName -replace '^\d+-', '') -replace '-', ', '
                        [void]$shots.Add([pscustomobject]@{ Group = $group; File = "$($r.Test[0])/$($f.Name)"; Name = $name })
                    }
                    Test-That $group 'offline: Windows saw no connection' ($r.Web.Count -eq 0) ('it did see: ' + ($r.Web.Keys -join ', '))
                }
                foreach ($d in 'data', 'safe files') { if (Test-Path -LiteralPath "$($r.Dir)\$d") { Remove-Item -LiteralPath "$($r.Dir)\$d" -Recurse -Force -ErrorAction SilentlyContinue } }
                Write-Host "  done  $group"
            }
        }
    }
    if ($Full -and (Test-Path "$bin\G-Port.exe")) { . Measure-All }
    Remove-Item -LiteralPath $bin -Recurse -Force -ErrorAction SilentlyContinue
    $nobody = Join-Path $Out 'nobody'
    if (Test-Path -LiteralPath $nobody) { Remove-Item -LiteralPath $nobody -Recurse -Force -ErrorAction SilentlyContinue }
}

# ---- The copy that is installed. Only read. ----
Write-Host 'Looking at the installed G-Port...'
$g = 'Your G-Port'
$key = Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\G-Port' -ErrorAction SilentlyContinue
if (-not $key) { Add-Result $g 'it is installed' 'look' 'not on this PC, so this part was left out' }
else {
    $exe = Join-Path $key.InstallLocation 'G-Port.exe'
    $there = Test-Path -LiteralPath $exe
    Test-That $g 'its program is there' $there $exe
    Test-That $g "Windows lists version $version" ($key.DisplayVersion -eq $version) "installed is $($key.DisplayVersion)" 'look'
    if ($there -and (Test-Path "$here\G-Port.exe")) { Test-That $g 'it is the last one built here' ((Get-Print $exe) -eq (Get-Print "$here\G-Port.exe")) 'another build is installed: run the newest setup' 'look' }
    foreach ($d in 'model', 'music', 'themes') { Test-That $g "its folder $d is there" ([bool](Get-ChildItem (Join-Path $key.InstallLocation $d) -File -Recurse -ErrorAction SilentlyContinue | Select-Object -First 1)) 'empty or missing' }

    $now = $null
    foreach ($f in $own) {
        $name = Split-Path $f -Leaf
        if (-not (Test-Path -LiteralPath $f)) { if ($name -ne 'history.json') { Add-Result $g "$name is there" 'look' 'not made yet' }; continue }
        try { $v = Read-Json $f; if ($name -eq 'library.json') { $now = @($v) }; Add-Result $g "$name can be read" 'ok' } catch { Add-Result $g "$name can be read" 'FAIL' "$_" }
    }
    $copies = @(Get-ChildItem "$data\backups" -Filter 'library ????-??-??.json' -ErrorAction SilentlyContinue | Sort-Object Name)
    Test-That $g 'a daily copy of the library is kept' ($copies.Count -gt 0) 'open G-Port once, then test again' 'look'
    foreach ($c in Get-ChildItem "$data\backups" -Filter *.json -ErrorAction SilentlyContinue) { try { [void](Read-Json $c.FullName) } catch { Add-Result $g "the copy $($c.Name) can be read" 'FAIL' "$_" } }
    if ($now -and $copies) {
        $then = @(Read-Json $copies[0].FullName); $day = $copies[0].BaseName.Substring(8)
        $by = @{}; foreach ($x in $now) { $by[$x.Id] = $x }
        $gone = @($then | Where-Object { -not $by[$_.Id] })
        $less = @($then | Where-Object { $by[$_.Id] -and [long]$by[$_.Id].PlaySeconds + [long]$by[$_.Id].ImportedSeconds -lt [long]$_.PlaySeconds + [long]$_.ImportedSeconds })
        $fav = @($then | Where-Object { $_.Favorite -and $by[$_.Id] -and -not $by[$_.Id].Favorite })
        Test-That $g "no game lost since $day ($($then.Count) then, $($now.Count) now)" (-not $gone) ('gone, unless you removed them: ' + ($gone.Title -join ', ')) 'look'
        Test-That $g "no playtime lost since $day" (-not $less) ('less than before: ' + ($less.Title -join ', ')) 'look'
        Test-That $g "no favorite lost since $day" (-not $fav) ('no longer, unless you changed them: ' + ($fav.Title -join ', ')) 'look'
    }
    $bad = @(Get-ChildItem "$data\damaged" -File -ErrorAction SilentlyContinue)
    Test-That $g 'no file was ever found damaged' (-not $bad) (($bad | ForEach-Object { $_.Name }) -join "`n") 'look'
    if (Test-Path "$data\log.txt") {
        $log = (Read-Text "$data\log.txt") -split "`r?`n"
        $from = 0; for ($i = 0; $i -lt $log.Count; $i++) { if ($log[$i] -match ' G-Port ([\d.]+) on: ' -and $Matches[1] -ne $key.DisplayVersion) { $from = $i + 1 } }
        $log = @($log | Select-Object -Skip $from)
        $starts = @($log -match ' G-Port [\d.]+ on: ').Count
        $fatal = @($log -match '^\S+ \S+ FATAL '); $errors = @($log -match '^\S+ \S+ ERROR ')
        Test-That $g "$($key.DisplayVersion) was opened ($starts times)" ($starts -gt 0) 'open it once, then test again' 'look'
        Test-That $g 'it never crashed' (-not $fatal) ($fatal -join "`n")
        Test-That $g 'its log has no errors' (-not $errors) (($errors | Select-Object -Last 8) -join "`n") 'look'
    }
}

# ---- Report ----
$fail = @($results | Where-Object { $_.State -eq 'FAIL' }).Count; $look = @($results | Where-Object { $_.State -eq 'look' }).Count
$word = if ($fail) { "$fail failed" } elseif ($look) { "Passed, $look to look at" } else { 'Everything passed' }
$took = [int]$clock.Elapsed.TotalSeconds
function ConvertTo-Safe($s) { [Net.WebUtility]::HtmlEncode("$s") }
$h = New-Object Text.StringBuilder
[void]$h.Append("<!DOCTYPE html><html lang=en><meta charset=utf-8><meta name=viewport content='width=device-width'><title>G-Port test: $word</title><style>
body{font:15px/1.5 'Segoe UI',sans-serif;background:#0d1117;color:#e6e9ef;max-width:1100px;margin:32px auto;padding:0 20px}h1{margin:0;font-size:30px}h2{font-size:19px;margin:36px 0 8px}
table{border-collapse:collapse;width:100%;margin:8px 0}td,th{text-align:left;padding:5px 12px 5px 0;border-bottom:1px solid #1d232d;font-weight:400}th{color:#a4adbb}
.ok{color:#5fd38a}.look{color:#f2c14e}.FAIL{color:#ff6b6b}p{color:#a4adbb;margin:4px 0}ul{list-style:none;padding:0;margin:6px 0}li{padding:3px 0}li b{display:inline-block;width:52px}pre{margin:2px 0 8px 52px;white-space:pre-wrap;color:#c5ccd8}
details{border-top:1px solid #262d38;padding:8px 0}summary{cursor:pointer}.pics{display:grid;grid-template-columns:repeat(auto-fill,minmax(240px,1fr));gap:12px;margin:10px 0}.pics a{color:#a4adbb;text-decoration:none;font-size:13px}.pics img{width:100%;border-radius:6px;display:block}</style>
<h1 class=$(if ($fail) { 'FAIL' } elseif ($look) { 'look' } else { 'ok' })>$word</h1><p>G-Port $version, $((Get-Date).ToString('yyyy-MM-dd HH:mm')), $($results.Count) checks in $took seconds$(if ($Installed) { ', only the installed copy' })</p>")
function Add-Lines($rows) {
    [void]$h.Append('<ul>')
    foreach ($r in $rows) { [void]$h.Append("<li><b class=$($r.State)>$($r.State)</b>$(ConvertTo-Safe $r.What)$(if ($r.More) { '<pre>' + (ConvertTo-Safe $r.More) + '</pre>' })") }
    [void]$h.Append('</ul>')
}
$notes = @($results | Where-Object { $_.State -ne 'ok' } | Sort-Object { $_.State -ne 'FAIL' })
if ($notes) { [void]$h.Append('<h2>What needs you</h2>'); foreach ($x in $notes | Group-Object Group) { [void]$h.Append("<p>$(ConvertTo-Safe $x.Name)</p>"); Add-Lines $x.Group } }
if ($numbers.Count) {
    [void]$h.Append('<h2>Speed and memory</h2><p>Lower is better. At 60 frames a second a frame takes 16.7 ms.</p><table><tr><th>What<th>Now<th>Last time')
    foreach ($x in $numbers) { [void]$h.Append("<tr><td>$(ConvertTo-Safe $x.Name)<td class=$(if ($x.Worse) { 'look' })>$($x.Value) $($x.Unit)<td>$(if ($null -ne $x.Before) { $x.Before } else { '-' })") }
    [void]$h.Append('</table>')
}
[void]$h.Append('<h2>All checks</h2>')
foreach ($x in $results | Group-Object Group) {
    $s = if (@($x.Group.State) -contains 'FAIL') { 'FAIL' } elseif (@($x.Group.State) -contains 'look') { 'look' } else { 'ok' }
    [void]$h.Append("<details><summary><b class=$s>$s</b> $(ConvertTo-Safe $x.Name) ($($x.Count))</summary>"); Add-Lines $x.Group; [void]$h.Append('</details>')
}
if ($shots.Count) {
    [void]$h.Append('<h2>Pictures</h2><p>A test cannot see whether a page looks right. Look for text that is cut off or in the wrong place; click for full size.</p>')
    foreach ($x in $shots | Group-Object Group | Sort-Object Name) {
        [void]$h.Append("<details><summary>$(ConvertTo-Safe $x.Name)</summary><div class=pics>")
        foreach ($p in $x.Group) { [void]$h.Append("<a href='$($p.File)' target=_blank><img loading=lazy src='$($p.File)' alt=''>$(ConvertTo-Safe $p.Name)</a>") }
        [void]$h.Append('</div></details>')
    }
}
$page = Join-Path $Out 'Report.html'
[IO.File]::WriteAllText($page, $h.ToString(), (New-Object Text.UTF8Encoding($false)))
Write-Host "`n$word. $($results.Count) checks in $took seconds." -ForegroundColor $(if ($fail) { 'Red' } elseif ($look) { 'Yellow' } else { 'Green' })
Write-Host "Report: $page"
if (-not $NoOpen) { Invoke-Item -LiteralPath $page }
exit $fail
