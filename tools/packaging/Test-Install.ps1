#Requires -Version 7.4
<#
.SYNOPSIS
  Installs Noto on a computer that has never had it, upgrades it from an older version with a note in it, starts it and
  uninstalls it (ADR-008, ADR-024 R8). Made for a build machine, which is new every time.

.DESCRIPTION
  It uses the real places (%LOCALAPPDATA%\Noto.App and %LOCALAPPDATA%\Noto), so it refuses to run where a Noto is or its notes are.
    1  the older installer, silent; Noto starts and makes its database; a note is added
    2  the new installer, silent, while that Noto is open: it ends, the version is the new one, the note is there
    3  the new Noto starts, stays, and still has the note
    4  uninstall: the program, the Apps entry and the shortcut are gone; the notes are not
  A build machine runs everything as administrator, which Noto refuses (ADR-013) and nobody needs. So there it makes an ordinary
  user first, one who never had Noto, and does all of it as that user.
  On a person's desktop, Invoke-Install.ps1 does this and more in a folder of its own.

.EXAMPLE
  pwsh -NoProfile -File tools/packaging/Test-Install.ps1 -Setup artifacts/release/Noto.App-win-Setup.exe -From old/Noto.App-win-Setup.exe
#>
param([Parameter(Mandatory)] [string] $Setup, [Parameter(Mandatory)] [string] $From)
$ErrorActionPreference = 'Stop'
$Setup = (Resolve-Path $Setup).Path; $From = (Resolve-Path $From).Path

if (([Security.Principal.WindowsPrincipal] [Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    if (-not $env:GITHUB_ACTIONS) { throw 'Run this as an ordinary user. Only on a build machine does it make one.' }
    $public = New-Item -ItemType Directory -Force (Join-Path $env:PUBLIC 'noto-install')
    Copy-Item $PSCommandPath (Join-Path $public 'test.ps1'); Copy-Item $Setup (Join-Path $public 'new.exe'); Copy-Item $From (Join-Path $public 'old.exe')
    $password = ConvertTo-SecureString "Aa1!$([guid]::NewGuid())" -AsPlainText -Force
    $null = New-LocalUser 'noto-person' -Password $password -Description 'Never had Noto'
    Add-LocalGroupMember -SID 'S-1-5-32-545' -Member 'noto-person'
    $person = [pscredential]::new("$env:COMPUTERNAME\noto-person", $password)
    $log = Join-Path $public 'log.txt'; $errors = Join-Path $public 'errors.txt'
    $run = Start-Process (Get-Process -Id $PID).Path "-NoProfile -File `"$public\test.ps1`" -Setup `"$public\new.exe`" -From `"$public\old.exe`"" -Credential $person -LoadUserProfile -UseNewEnvironment -WorkingDirectory $public -RedirectStandardOutput $log -RedirectStandardError $errors -PassThru
    $null = $run.Handle   # kept, so the exit code can be read
    if (-not $run.WaitForExit(600000)) { Get-Content $log; throw 'it did not finish in 10 minutes' }
    Get-Content $log, $errors
    exit $run.ExitCode
}

$local = [Environment]::GetFolderPath('LocalApplicationData')
Write-Host "as $([Environment]::UserName), in $local"
$app = Join-Path $local 'Noto.App'
$data = Join-Path $local 'Noto'
$entry = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Noto.App'
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'Noto.lnk'
foreach ($path in $app, $data, $entry, $shortcut) { if (Test-Path $path) { throw "Noto is or was on this computer ($path): this is for a computer that never had it." } }

function Assert([bool] $Ok, [string] $What) { if (-not $Ok) { throw "NOT OK: $What" }; Write-Host "  ok  $What" }
function Install([string] $Exe) {
    $p = Start-Process $Exe '--silent' -PassThru
    if (-not $p.WaitForExit(180000)) { throw "$Exe did not finish in 3 minutes" }
    Assert ($p.ExitCode -eq 0) "the installer ends with 0 ($($p.ExitCode))"
}
function Version { ([xml](Get-Content (Join-Path $app 'current\sq.version') -Raw)).package.metadata.version }
function Open-Noto {
    $p = Start-Process (Join-Path $app 'current\Noto.exe') -PassThru
    for ($i = 0; $i -lt 120 -and -not (Test-Path (Join-Path $data 'noto.db')) -and -not $p.HasExited; $i++) { Start-Sleep -Milliseconds 500 }
    Start-Sleep -Seconds 8
    $p.Refresh()
    Assert (-not $p.HasExited) 'Noto starts and stays open'
    # Running is not enough: a message box runs too. Its database is made once it has really started.
    Assert (Test-Path (Join-Path $data 'noto.db')) 'Noto has made its database'
    $p
}
# The build machine's own Python reads the database, so nothing of Noto's is trusted to say its notes are there.
function Database([string] $Code) {
    $script = Join-Path ([IO.Path]::GetTempPath()) 'noto-install-db.py'
    Set-Content -LiteralPath $script -Value "import sqlite3, sys`nc = sqlite3.connect(sys.argv[1], timeout=20)`n$Code`nc.commit()`nc.close()"
    $out = python $script (Join-Path $data 'noto.db')
    if ($LASTEXITCODE) { throw 'the database could not be read' }
    $out
}
$text = 'Kept across the upgrade'
$note = "print(c.execute(`"SELECT COUNT(*) FROM Notes WHERE Content = '$text' AND DeletedAt IS NULL`").fetchone()[0])"

Write-Host "1  a clean install of the older version"
Install $From
$old = Version; Write-Host "      version $old"
$noto = Open-Noto
Database @"
t = '2026-01-01T00:00:00.0000000+00:00'
c.execute("INSERT INTO Folders (Id, Name, SortOrder, CreatedAt, UpdatedAt) VALUES ('01J0000000000000000000F901', 'Work', 1, ?, ?)", (t, t))
c.execute("INSERT INTO Notes (Id, FolderId, Content, SortOrder, CreatedAt, UpdatedAt) VALUES ('01J0000000000000000000N901', '01J0000000000000000000F901', '$text', 1, ?, ?)", (t, t))
"@ | Out-Null
Assert ((Database $note) -eq '1') 'a note is in it'

Write-Host "2  the upgrade, while Noto is open"
Install $Setup
$noto.Refresh()
Assert $noto.HasExited 'the older Noto was ended'
$new = Version; Write-Host "      version $new"
Assert ($new -ne $old) 'the version is the new one'
Assert ((Database $note) -eq '1') 'the note is there'
Assert (Test-Path $entry) 'Settings > Apps lists Noto'
Assert (Test-Path $shortcut) 'the Start menu has Noto'

Write-Host "3  the new version"
$noto = Open-Noto
Assert ((Database $note) -eq '1') 'the note is there after it started'

Write-Host "4  uninstall, while Noto is open"
$p = Start-Process (Join-Path $app 'Update.exe') '--uninstall --silent' -PassThru
if (-not $p.WaitForExit(120000)) { throw 'the uninstall did not finish in 2 minutes' }
Start-Sleep -Seconds 6
$noto.Refresh()
Assert $noto.HasExited 'Noto was ended'
Assert (-not (Test-Path (Join-Path $app 'current'))) 'the program is gone'
Assert (-not (Test-Path $entry)) 'Settings > Apps no longer lists it'
Assert (-not (Test-Path $shortcut)) 'the shortcut is gone'
Assert ((Database $note) -eq '1') 'the notes are kept'
Write-Host "PASS  $old -> $new"
