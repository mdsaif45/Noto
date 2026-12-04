#Requires -Version 7.0
<#
.SYNOPSIS
  Self-test of Assert-ReleaseReady.ps1: SemVer precedence, the CHANGELOG section, and the rules against a throw-away git repository.

.DESCRIPTION
  Needs pwsh and git only (no Noto assembly). Exits 1 on the first failed check. CI's docs job runs it.

.EXAMPLE
  pwsh -NoProfile -File tools/packaging/Test-ReleaseReady.ps1
#>
$ErrorActionPreference = 'Stop'
$script = Join-Path $PSScriptRoot 'Assert-ReleaseReady.ps1'
. $script

$checks = 0
function Check([string] $Name, [bool] $Ok) {
    $script:checks++
    if (-not $Ok) { Write-Host "FAIL: $Name"; exit 1 }
}

# Precedence: each row is lower than the next (SemVer 2.0.0 section 11, plus Noto's identifiers).
$order = '0.4.0-alpha.1', '0.4.0-beta.1', '0.4.0-beta.2', '0.4.0-beta.10', '0.4.0-rc.1', '0.4.0', '0.4.1', '0.10.0', '1.0.0-rc.1', '1.0.0'
for ($i = 0; $i -lt $order.Count; $i++) {
    Check "$($order[$i]) = itself" ((Compare-SemVer $order[$i] $order[$i]) -eq 0)
    for ($j = $i + 1; $j -lt $order.Count; $j++) {
        Check "$($order[$i]) < $($order[$j])" ((Compare-SemVer $order[$i] $order[$j]) -eq -1)
        Check "$($order[$j]) > $($order[$i])" ((Compare-SemVer $order[$j] $order[$i]) -eq 1)
    }
}
Check '1.0.0-1 < 1.0.0-alpha (a number is below a word)' ((Compare-SemVer '1.0.0-1' '1.0.0-alpha') -eq -1)
Check '1.0.0-alpha < 1.0.0-alpha.1 (the shorter list is lower)' ((Compare-SemVer '1.0.0-alpha' '1.0.0-alpha.1') -eq -1)

# R1: the release version pattern.
foreach ($good in '0.4.0', '10.20.30', '0.4.0-alpha.1', '0.4.0-beta.12', '0.4.0-rc.3') { Check "accepts $good" ($good -cmatch $ReleaseVersionPattern) }
foreach ($bad in '0.4', 'v0.4.0', '0.4.0-beta', '0.4.0-beta.0', '0.4.0-beta.01', '0.4.0-dev.1', '0.4.0-beta.1.2', '01.4.0', '0.4.0+build', '0.4.0 ', "0.4.0`n", '0.4.0-BETA.1', "0.4.0-beta.1`n") { Check "rejects '$bad'" ($bad -cnotmatch $ReleaseVersionPattern) }

# The CHANGELOG section: fixed-string heading, ends at the next heading or the link list.
$changelog = @(
    '# Changelog', '', '## [Unreleased]', '', '- next', '',
    '## [0.4.0-rc.1] - 2026-12-01', '', 'rc text', '',
    '## [0.4.0] - 2026-12-05', '', '### Added', '', '- the thing (#1)', '',
    '## [0.4x0] - 2026-11-01', '', 'wrong text', '',
    '[Unreleased]: https://example.invalid/compare/v0.4.0...main'
)
$section = Get-ChangelogSection $changelog '0.4.0'
Check 'section date' ($section.Date -eq '2026-12-05')
Check 'section body' ($section.Body -eq "### Added`n`n- the thing (#1)")
Check 'a dot is not a wildcard' ($null -eq (Get-ChangelogSection $changelog '0.4.1') -and (Get-ChangelogSection $changelog '0.4x0').Body -eq 'wrong text')
Check 'a pre-release is its own heading' ((Get-ChangelogSection $changelog '0.4.0-rc.1').Body -eq 'rc text')
Check 'the last section stops at the links' ((Get-ChangelogSection @('## [1.0.0] - 2026-01-01', 'text', '[1.0.0]: https://example.invalid') '1.0.0').Body -eq 'text')
Check 'a heading on the last line is an empty section' ((Get-ChangelogSection @('## [1.0.0] - 2026-01-01') '1.0.0').Body -eq '')

# The whole script against a throw-away clone: main has v0.2.0 (on main) and v0.4.0-beta.1 (on a side branch, as it once was).
function Invoke-TestGit { & git -c user.name=test -c user.email=test@example.invalid @args; if ($LASTEXITCODE) { throw "git $args failed" } }
$work = Join-Path ([IO.Path]::GetTempPath()) "noto-release-test-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory $work | Out-Null
Push-Location $work
try {
    Invoke-TestGit init --quiet --bare --initial-branch=main origin.git
    Invoke-TestGit clone --quiet origin.git clone 2>$null
    Set-Location clone
    Invoke-TestGit checkout --quiet -b main
    $today = [datetime]::UtcNow.ToString('yyyy-MM-dd')
    $future = [datetime]::UtcNow.AddDays(3).ToString('yyyy-MM-dd')
    function Commit([string[]] $Lines, [string] $Message) { Set-Content CHANGELOG.md $Lines; Invoke-TestGit add CHANGELOG.md; Invoke-TestGit commit --quiet -m $Message }
    Commit @('## [Unreleased]', '', '## [0.2.0] - 2026-10-01', '', 'two') 'first'
    Invoke-TestGit tag -a v0.2.0 -m 'Noto 0.2.0'
    Invoke-TestGit checkout --quiet -b release/0.4.0-beta.1
    Commit @('## [0.4.0-beta.1] - 2026-11-20', '', 'beta') 'side'
    Invoke-TestGit tag -a v0.4.0-beta.1 -m 'Noto 0.4.0-beta.1'
    Invoke-TestGit checkout --quiet main
    Commit @('## [Unreleased]', '', "## [0.4.0] - $today", '', 'four', '', "## [0.5.0] - $future", '', 'five', '', '## [0.6.0] - 2026-13-45', '', 'six', '', '## [0.7.0] - 2026-10-01', '', '', '## [0.2.0] - 2026-10-01', '', 'two') 'main moves'
    Invoke-TestGit push --quiet origin main
    Invoke-TestGit fetch --quiet --tags

    function Verdict([string] $Version, [string] $Ref = 'refs/heads/main') {
        try { & $script -Version $Version -Ref $Ref -NotesOut ../notes.md *>$null; 'ok' } catch { $_.Exception.Message }
    }
    Check 'releases 0.4.0 from main' ((Verdict '0.4.0') -eq 'ok')
    Check 'the notes are the section' ((Get-Content ../notes.md -Raw) -eq "four`n")
    Check 'refuses an existing tag' ((Verdict '0.2.0').Contains('already exists'))
    Check 'refuses a version below the newest tag' ((Verdict '0.3.0').Contains('not greater than v0.4.0-beta.1'))
    Check 'refuses an alpha: a build, not a release' ((Verdict '0.5.0-alpha.1').Contains('An alpha is a build, not a release; use Build artifacts'))
    Check 'refuses an alpha below the newest tag as an alpha' ((Verdict '0.4.0-alpha.1').Contains('An alpha is a build'))
    Check 'refuses a bad version' ((Verdict '0.4.0-beta').Contains('not a release version'))
    Check 'refuses another branch' ((Verdict '0.4.0' 'refs/heads/feat/x').Contains('not ''refs/heads/feat/x'''))
    Check 'refuses a release branch named for a version' ((Verdict '0.4.0' 'refs/heads/release/0.4.0-beta.1').Contains('refs/heads/main or'))
    Check 'refuses a release branch with a trailing newline' ((Verdict '0.4.0' "refs/heads/release/0.4`n").Contains('refs/heads/main or'))
    Check 'refuses a missing heading' ((Verdict '0.9.0').Contains('no ''## [0.9.0]'))
    Check 'refuses a future date' ((Verdict '0.5.0').Contains('in the future'))
    Check 'refuses an impossible date' ((Verdict '0.6.0').Contains('not a yyyy-MM-dd date'))
    Check 'refuses an empty section' ((Verdict '0.7.0').Contains('empty'))

    # A commit that is not on main: the tag's branch.
    Invoke-TestGit checkout --quiet release/0.4.0-beta.1
    Check 'refuses a commit that is not on main' ((Verdict '0.4.0-beta.2').Contains('is not on main'))

    # A hotfix: release/0.2 descends from v0.2.0 and cannot release a 0.4.x version; a branch that does not descend is refused.
    Invoke-TestGit checkout --quiet -b release/0.2 v0.2.0
    Commit @('## [0.2.1] - 2026-10-02', '', 'fix') 'fix'
    Check 'a hotfix from its release branch' ((Verdict '0.2.1' 'refs/heads/release/0.2') -eq 'ok')
    Check 'a hotfix names its own line' ((Verdict '0.4.1' 'refs/heads/release/0.2').Contains('is for 0.2.x'))
    Invoke-TestGit checkout --quiet --orphan stray
    Commit @('## [0.2.1] - 2026-10-02', '', 'fix') 'unrelated'
    Check 'a hotfix must descend from its line''s newest tag' ((Verdict '0.2.1' 'refs/heads/release/0.2').Contains('does not descend from v0.2.0'))
}
finally {
    Pop-Location
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Host "OK: $checks checks."
