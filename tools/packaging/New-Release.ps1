#Requires -Version 7.4
<#
.SYNOPSIS
  Builds Noto's installer and release packages (ADR-008): a self-contained publish, packed by Velopack, in Noto's own window.

.DESCRIPTION
  Writes to -Output (default artifacts\release):
    Noto.App-win-Setup.exe        the installer: per user, no administrator, no wizard. One small window (src/Noto.Setup)
                                  shows how far it is and then OK, which starts Noto; inside it is Velopack's own
                                  Setup, which does the installing, silently. Installs to %LOCALAPPDATA%\Noto.App, never %LOCALAPPDATA%\Noto,
                                  which holds the notes (an uninstall removes the install folder, nothing else).
    Noto.App-<version>-full.nupkg the release package an installer of a later version upgrades from
    releases.win.json, assets.win.json
                                  the release feed (no update check reads it in v0.1: Noto has no network access)

  Unsigned unless -SignParams is given (signtool parameters, ADR-008 Signing; signtool must then be on the PATH): Windows SmartScreen then warns on the
  installer's first run ("Windows protected your PC" > More info > Run anyway).

.EXAMPLE
  pwsh -NoProfile -File tools/packaging/New-Release.ps1 -Version 0.1.0
#>
param(
    [Parameter(Mandatory)] [ValidatePattern('^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$')] [string] $Version,
    [string] $Output = 'artifacts/release',
    [string] $SignParams = ''
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
Push-Location $root
try {
    $publish = Join-Path $root 'artifacts/publish/win-x64'
    $out = [IO.Path]::GetFullPath((Join-Path $root $Output))
    foreach ($dir in $publish, $out) { if (Test-Path $dir) { Remove-Item $dir -Recurse -Force } }

    # Self-contained (the project's PublishSelfContained): the .NET runtime and the Windows App SDK ship inside, so
    # nothing has to be installed first. x64, the project's own runtime. Neither is given on the command line, where it
    # would also reach the Noto.UI library, whose resources WinUI then looks for in a folder it never writes (PRI175).
    dotnet publish src/Noto.Windows/Noto.Windows.csproj --configuration Release "-p:Version=$Version" --output $publish -nologo
    if ($LASTEXITCODE) { throw "dotnet publish failed ($LASTEXITCODE)" }
    if (-not (Test-Path (Join-Path $publish 'Noto.exe')) -or -not (Test-Path (Join-Path $publish 'coreclr.dll'))) { throw 'the publish is not a self-contained Noto' }

    dotnet tool restore | Out-Null
    $pack = @(
        'vpk', 'pack',
        '--packId', 'Noto.App', '--packVersion', $Version, '--packDir', $publish, '--mainExe', 'Noto.exe',
        '--packTitle', 'Noto', '--packAuthors', 'Noto',
        '--icon', 'src/Noto.Windows/Assets/Noto.ico',
        '--shortcuts', 'StartMenuRoot', '--noPortable',
        '--runtime', 'win-x64', '--outputDir', $out
    )
    if ($SignParams) { $pack += @('--signParams', $SignParams) }
    dotnet @pack
    if ($LASTEXITCODE) { throw "vpk pack failed ($LASTEXITCODE)" }

    $setup = Join-Path $out 'Noto.App-win-Setup.exe'
    if (-not (Test-Path $setup)) { throw "no installer at $setup" }

    # Noto's own window around it (src/Noto.Setup), under the same name, so the feed and the download page need not know.
    # What an install writes is what is packed and the package itself, which Velopack keeps: the window measures against it.
    $velopack = Join-Path $root 'artifacts/velopack-setup.exe'
    Move-Item $setup $velopack -Force
    $package = Join-Path $out "Noto.App-$Version-full.nupkg"
    $bytes = (Get-ChildItem $publish -Recurse -File | Measure-Object Length -Sum).Sum + (Get-Item $package).Length
    $window = Join-Path $root 'artifacts/setup-window'
    if (Test-Path $window) { Remove-Item $window -Recurse -Force }
    dotnet build src/Noto.Setup/Noto.Setup.csproj --configuration Release "-p:Version=$Version" "-p:SetupPayload=$velopack" "-p:SetupBytes=$bytes" --output $window -nologo
    if ($LASTEXITCODE) { throw "the installer's window did not build ($LASTEXITCODE)" }
    Copy-Item (Join-Path $window 'Noto.Setup.exe') $setup
    if ((Get-Item $setup).Length -le (Get-Item $velopack).Length) { throw 'the installer does not hold Velopack''s Setup' }
    if ($SignParams) {
        Invoke-Expression "signtool sign $SignParams `"$setup`""
        if ($LASTEXITCODE) { throw "signing the installer failed ($LASTEXITCODE)" }
    }
    Get-ChildItem $out -File | ForEach-Object { "{0,-40} {1,8:N1} MB" -f $_.Name, ($_.Length / 1MB) }
}
finally { Pop-Location }
