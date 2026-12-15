#Requires -Version 7.0
<#
.SYNOPSIS
  Checks that a release can be cut from the current checkout (release process, R1, R3 and R5), and writes its notes.

.DESCRIPTION
  Run by .github/workflows/release.yml in a full clone (fetch-depth 0, tags included), with the commit to release checked out.
  Throws, naming the first rule broken; otherwise prints OK.

    version  R1: X.Y.Z, X.Y.Z-beta.N or X.Y.Z-rc.N, N a positive integer without a leading zero. X.Y.Z-alpha.N is a valid
             version but not a release: an alpha is a build, so this script refuses it.
    ref      refs/heads/main, or refs/heads/release/<major>.<minor> (a hotfix, R3). Nothing else.
    tag      v<version> does not exist yet.
    order    On main the version is greater, by SemVer 2.0.0 precedence, than every existing v* tag. On a release branch it
             is greater than every tag of its own <major>.<minor> line, the branch names that line, and the commit
             descends from that line's newest tag.
    commit   On main the commit is in origin/main's history.
    notes    CHANGELOG.md has '## [<version>] - YYYY-MM-DD' with a real date that is not in the future, and text under it.
             (For a stable version the text is the whole milestone's; the release PR folds the pre-releases in. This script
             cannot see that and only requires text.)

  Dot-sourcing this file only defines the functions (tools/packaging/Test-ReleaseReady.ps1 does that).

.PARAMETER NotesOut
  Writes the CHANGELOG text under the version's heading to this file (the release notes).

.PARAMETER Today
  The date the CHANGELOG date is compared with (yyyy-MM-dd); today in UTC by default. One day ahead is accepted, for time
  zones: the cut date is written where the owner is, which can be a day ahead of UTC.

.EXAMPLE
  pwsh -NoProfile -File tools/packaging/Assert-ReleaseReady.ps1 -Version 0.4.0 -Ref refs/heads/main -NotesOut notes.md
#>
[CmdletBinding()]
param(
    [string] $Version,
    [string] $Ref,
    [string] $ChangelogPath = 'CHANGELOG.md',
    [string] $NotesOut,
    [string] $Today = [datetime]::UtcNow.ToString('yyyy-MM-dd')
)

$ReleaseVersionPattern = '^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(-(alpha|beta|rc)\.[1-9][0-9]*)?\z'

# A SemVer 2.0.0 version (no build metadata, no leading v) as Major/Minor/Patch/Pre, or $null. Wider than R1's pattern: it
# also reads tags from before R1.
function ConvertTo-SemVer([string] $Text) {
    if ($Text -notmatch '^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(?:-([0-9A-Za-z-]+(?:\.[0-9A-Za-z-]+)*))?\z') { return $null }
    [pscustomobject]@{
        Major = [bigint]$Matches[1]; Minor = [bigint]$Matches[2]; Patch = [bigint]$Matches[3]
        Pre   = if ($Matches[4]) { $Matches[4].Split('.') } else { @() }
    }
}

# -1, 0 or 1: SemVer 2.0.0 section 11. A release is above any pre-release of the same X.Y.Z; pre-release identifiers
# compare one by one, numbers as numbers (beta.2 < beta.10), a number below a word, words in ASCII order (beta < rc),
# and the shorter list below the longer when all it has is equal.
function Compare-SemVer([string] $Left, [string] $Right) {
    $a = ConvertTo-SemVer $Left
    $b = ConvertTo-SemVer $Right
    if (-not $a -or -not $b) { throw "Not a semantic version: '$(if (-not $a) { $Left } else { $Right })'." }
    foreach ($part in 'Major', 'Minor', 'Patch') {
        if ($a.$part -ne $b.$part) { return $(if ($a.$part -lt $b.$part) { -1 } else { 1 }) }
    }
    if (-not $a.Pre.Count -and -not $b.Pre.Count) { return 0 }
    if (-not $a.Pre.Count) { return 1 }
    if (-not $b.Pre.Count) { return -1 }
    for ($i = 0; $i -lt [Math]::Min($a.Pre.Count, $b.Pre.Count); $i++) {
        $x = $a.Pre[$i]; $y = $b.Pre[$i]
        $xNumeric = $x -match '^[0-9]+\z'; $yNumeric = $y -match '^[0-9]+\z'
        if ($xNumeric -and $yNumeric) {
            if ([bigint]$x -ne [bigint]$y) { return $(if ([bigint]$x -lt [bigint]$y) { -1 } else { 1 }) }
        }
        elseif ($xNumeric) { return -1 }
        elseif ($yNumeric) { return 1 }
        elseif ($x -ne $y) { return [Math]::Sign([string]::CompareOrdinal($x, $y)) }
    }
    [Math]::Sign($a.Pre.Count - $b.Pre.Count)
}

# The heading's date and the text under '## [<version>] - <date>', or $null without that heading. The version is matched as
# text, never as a pattern: its dots and plus signs mean nothing special. The text ends at the next '## [' heading or at
# the link list at the file's end.
function Get-ChangelogSection([string[]] $Lines, [string] $Version) {
    $heading = "## [$Version] - "
    $start = [array]::FindIndex($Lines, [Predicate[string]] { param($l) $l.StartsWith($heading, [StringComparison]::Ordinal) })
    if ($start -lt 0) { return $null }
    $body = [Collections.Generic.List[string]]::new()
    foreach ($text in @($Lines | Select-Object -Skip ($start + 1))) {
        if ($text.StartsWith('## [', [StringComparison]::Ordinal) -or $text -match '^\[[^\]]+\]: ') { break }
        $body.Add($text.TrimEnd())
    }
    [pscustomobject]@{ Date = $Lines[$start].Substring($heading.Length).Trim(); Body = ($body -join "`n").Trim() }
}

if ($MyInvocation.InvocationName -eq '.') { return }

$ErrorActionPreference = 'Stop'

function Invoke-Git {
    $output = & git @args 2>&1
    [pscustomobject]@{ Code = $LASTEXITCODE; Output = ($output -join "`n").Trim() }
}

if ($Version -cnotmatch $ReleaseVersionPattern) {
    throw "'$Version' is not a release version: use X.Y.Z, X.Y.Z-beta.N or X.Y.Z-rc.N (N from 1, no leading zero)."
}
if ($Version.Contains('-alpha.')) { throw "'$Version' is an alpha. An alpha is a build, not a release; use Build artifacts (Actions > Build artifacts) or New-Release.ps1." }
$new = ConvertTo-SemVer $Version

# R3: the ref. A hotfix branch names the line it fixes.
$line = $null
if ($Ref -eq 'refs/heads/main') { }
elseif ($Ref -match '^refs/heads/release/([0-9]+)\.([0-9]+)\z') { $line = "$([bigint]$Matches[1]).$([bigint]$Matches[2])" }
else { throw "Releases are cut from refs/heads/main or refs/heads/release/<major>.<minor>, not '$Ref'." }

if ((Invoke-Git rev-parse --is-shallow-repository).Output -eq 'true') { throw 'The clone is shallow: fetch the full history and the tags (fetch-depth 0).' }
$sha = (Invoke-Git rev-parse HEAD).Output

# R5: the tag, and the order against the tags that exist.
$tags = (Invoke-Git tag --list 'v*').Output -split "`n" | Where-Object { $_ }
if ($tags -contains "v$Version") { throw "Tag v$Version already exists." }
$known = foreach ($tag in $tags) {
    if (ConvertTo-SemVer $tag.Substring(1)) { $tag } else { Write-Warning "Ignoring the tag '$tag': not a semantic version." }
}
if ($line) {
    if ("$($new.Major).$($new.Minor)" -ne $line) { throw "$Ref is for $line.x, not $Version." }
    $known = @($known | Where-Object { $v = ConvertTo-SemVer $_.Substring(1); "$($v.Major).$($v.Minor)" -eq $line })
    if (-not $known) { throw "There is no tag of the $line line: a hotfix needs a published version to fix." }
}
$newest = $null
foreach ($tag in $known) {
    if (-not $newest -or (Compare-SemVer $tag.Substring(1) $newest.Substring(1)) -gt 0) { $newest = $tag }
}
if ($newest -and (Compare-SemVer $Version $newest.Substring(1)) -le 0) { throw "$Version is not greater than $newest$(if ($line) { " (newest of $line.x)" } else { ' (newest tag)' })." }

# R3: the commit.
if ($line) {
    if ((Invoke-Git merge-base --is-ancestor "refs/tags/$newest" HEAD).Code -ne 0) { throw "$sha does not descend from $newest." }
}
else {
    if ((Invoke-Git rev-parse --verify --quiet refs/remotes/origin/main).Code -ne 0) { throw 'origin/main is not in this clone.' }
    $ancestry = Invoke-Git merge-base --is-ancestor HEAD origin/main
    if ($ancestry.Code -eq 1) { throw "$sha is not on main: a release is cut from main only." }
    if ($ancestry.Code -ne 0) { throw "git merge-base failed: $($ancestry.Output)" }
    if ((Invoke-Git rev-parse origin/main).Output -ne $sha) { Write-Warning "$sha is not main's tip any more: main has moved since the run started." }
}

# R5: the CHANGELOG.
$section = Get-ChangelogSection (Get-Content -LiteralPath $ChangelogPath) $Version
if (-not $section) { throw "$ChangelogPath has no '## [$Version] - YYYY-MM-DD' heading." }
$date = [datetime]::MinValue
if ($section.Date -notmatch '^[0-9]{4}-[0-9]{2}-[0-9]{2}\z' -or -not [datetime]::TryParseExact($section.Date, 'yyyy-MM-dd', [cultureinfo]::InvariantCulture, 'None', [ref] $date)) {
    throw "The date '$($section.Date)' in the $Version heading is not a yyyy-MM-dd date."
}
if ($date -gt [datetime]::ParseExact($Today, 'yyyy-MM-dd', [cultureinfo]::InvariantCulture).AddDays(1)) { throw "The date $($section.Date) in the $Version heading is in the future (today is $Today UTC)." }
if (-not $section.Body) { throw "The $Version section of $ChangelogPath is empty." }
if ($NotesOut) { [IO.File]::WriteAllText([IO.Path]::GetFullPath($NotesOut, (Get-Location).Path), "$($section.Body)`n", [Text.UTF8Encoding]::new($false)) }

Write-Host "OK: $Version from $Ref at $sha."
