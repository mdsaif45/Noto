using System.Text.RegularExpressions;
using Xunit;

namespace Noto.Windows.Tests;

/// <summary>
/// How a release is cut (ADR-024, R5 and R6), checked in the workflow files and the validation script: only main (or a
/// hotfix branch) releases, the pre-release flag is the version's own, the tag is annotated and made by the workflow on the
/// commit that was validated and built, the release is a draft, Latest is for a stable release cut from main, and the files
/// carry checksums.
/// </summary>
/// <remarks>
/// A workflow cannot be run here. These pin what a change to <c>release.yml</c>, <c>build.yml</c> or
/// <c>Assert-ReleaseReady.ps1</c> must not undo; the script's own rules are run by <c>tools/packaging/Test-ReleaseReady.ps1</c>.
/// </remarks>
public sealed class ReleaseWorkflowGuardTests
{
    private static readonly string Release = YamlCode(File.ReadAllText(SourcePath(".github", "workflows", "release.yml")));
    private static readonly string Build = YamlCode(File.ReadAllText(SourcePath(".github", "workflows", "build.yml")));
    private static readonly string Script = File.ReadAllText(SourcePath("tools", "packaging", "Assert-ReleaseReady.ps1"));
    private static readonly string SelfTest = File.ReadAllText(SourcePath("tools", "packaging", "Test-ReleaseReady.ps1"));
    private static readonly string NewRelease = File.ReadAllText(SourcePath("tools", "packaging", "New-Release.ps1"));

    [Fact]
    public void Only_main_and_a_release_branch_can_release_and_both_jobs_check_it()
    {
        Assert.Contains("$Ref -eq 'refs/heads/main'", Script, StringComparison.Ordinal);
        Assert.Contains(@"'^refs/heads/release/([0-9]+)\.([0-9]+)\z'", Script, StringComparison.Ordinal);
        Assert.Contains("--is-ancestor HEAD origin/main", Script, StringComparison.Ordinal);
        Assert.Contains("--is-ancestor \"refs/tags/$newest\" HEAD", Script, StringComparison.Ordinal);

        // The ref the run was started on, to the script, in the job that validates and again in the job that tags.
        Assert.Equal(2, Regex.Count(Release, @"REF: \$\{\{ github\.ref \}\}"));
        Assert.Equal(2, Regex.Count(Release, @"Assert-ReleaseReady\.ps1 -Version \$env:VERSION -Ref \$env:REF"));
        Assert.Contains("fetch-depth: 0", Job("validate"), StringComparison.Ordinal);
        Assert.Contains("fetch-tags: true", Job("validate"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_version_pattern_is_the_release_policys_and_the_script_runs_only_when_called()
    {
        Assert.Contains(@"'^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(-(alpha|beta|rc)\.[1-9][0-9]*)?\z'", Script, StringComparison.Ordinal);
        Assert.Contains("$Version -cnotmatch $ReleaseVersionPattern", Script, StringComparison.Ordinal);

        // An alpha passes the pattern and is refused as a release: it is a build.
        Assert.Contains("if ($Version.Contains('-alpha.')) { throw", Script, StringComparison.Ordinal);
        Assert.Contains("An alpha is a build, not a release; use Build artifacts", Script, StringComparison.Ordinal);
        Assert.Contains("An alpha is a build, not a release; use Build artifacts", SelfTest, StringComparison.Ordinal);
        Assert.Contains("$MyInvocation.InvocationName -eq '.'", Script, StringComparison.Ordinal);
        Assert.Contains(". $script", SelfTest, StringComparison.Ordinal);
    }

    [Fact]
    public void The_pre_release_flag_comes_from_the_version_and_nobody_chooses_it()
    {
        string inputs = Release[Release.IndexOf("workflow_dispatch:", StringComparison.Ordinal)..Release.IndexOf("concurrency:", StringComparison.Ordinal)];

        Assert.Matches(@"inputs:\s+version:", inputs);
        Assert.DoesNotContain("prerelease", inputs, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("boolean", inputs, StringComparison.Ordinal);
        Assert.DoesNotContain("inputs.prerelease", Release, StringComparison.Ordinal);
        Assert.Contains("if [[ \"$VERSION\" == *-* ]]; then prerelease=true; else prerelease=false; fi", Release, StringComparison.Ordinal);

        // Latest only for a stable release cut from main; a pre-release and a hotfix are explicitly not Latest.
        Assert.Contains("if [ \"$PRERELEASE\" != true ] && [ \"$GITHUB_REF\" = refs/heads/main ]; then latest=true; else latest=false; fi", Release, StringComparison.Ordinal);
        Assert.Contains("\"--latest=$latest\"", Release, StringComparison.Ordinal);
        Assert.Contains("if [ \"$PRERELEASE\" = true ]; then flags+=(--prerelease); fi", Release, StringComparison.Ordinal);
        Assert.DoesNotContain("flags+=(--latest)", Release, StringComparison.Ordinal);
    }

    [Fact]
    public void The_tag_is_annotated_made_by_the_workflow_before_a_verified_draft_and_never_published_by_it()
    {
        string release = Job("release");

        int tag = Index(release, "git tag -a \"$TAG\" -m \"Noto $VERSION\" \"$SHA\"");
        int push = Index(release, "git push origin \"refs/tags/$TAG\"");
        int create = Index(release, "gh release create \"$TAG\" artifacts/* \"${flags[@]}\"");

        Assert.True(tag < push && push < create);

        // Safe to re-run: a tag already on origin at the validated commit is kept, at another commit the run stops, and the
        // recovery message appears only once the tag is on origin.
        Assert.Contains("git ls-remote origin \"refs/tags/$TAG\" \"refs/tags/$TAG^{}\"", release, StringComparison.Ordinal);
        Assert.Contains("elif [ \"$remote\" = \"$SHA\" ]; then", release, StringComparison.Ordinal);
        Assert.Contains("is already on origin at $remote, not at the validated commit $SHA.", release, StringComparison.Ordinal);
        Assert.Contains("echo \"on_origin=true\" >> \"$GITHUB_OUTPUT\"", release, StringComparison.Ordinal);
        Assert.Contains("if: failure() && steps.tag.outputs.on_origin == 'true'", release, StringComparison.Ordinal);
        Assert.Contains("--verify-tag --draft", release, StringComparison.Ordinal);
        Assert.Contains("--title \"Noto v$VERSION\"", release, StringComparison.Ordinal);
        Assert.Contains("--notes-file notes.md", release, StringComparison.Ordinal);
        Assert.DoesNotContain("--target", Release, StringComparison.Ordinal);

        // The workflow never publishes: "gh release edit ... --draft=false" appears only in the summary line that tells the
        // owner how to publish, never as a command of its own.
        Assert.DoesNotMatch(@"(?m)^\s*gh release edit", Release);
        Assert.Equal(1, Regex.Count(Release, @"--draft=false"));
        Assert.Contains("publish it with: gh release edit $TAG --draft=false --latest=$latest (or delete it) within 3 days.\" >> \"$GITHUB_STEP_SUMMARY\"", Release, StringComparison.Ordinal);
        Assert.DoesNotContain("--generate-notes", Release, StringComparison.Ordinal);
    }

    [Fact]
    public void The_validated_commit_is_the_one_built_and_the_one_tagged()
    {
        Assert.Contains("echo \"sha=$(git rev-parse HEAD)\"", Job("validate"), StringComparison.Ordinal);

        // build.yml builds the commit it is given; release.yml gives it the validated one and tags the same one.
        Assert.Matches(@"uses: \./\.github/workflows/build\.yml\s+with:\s+version: \$\{\{ inputs\.version \}\}\s+ref: \$\{\{ needs\.validate\.outputs\.sha \}\}", Release);
        Assert.Matches(@"workflow_call:\s+inputs:\s+version:\s+type: string\s+required: true\s+ref:", Build);
        Assert.Matches(@"actions/checkout@v\d+\s+with:\s+ref: \$\{\{ inputs\.ref \}\}", Build);
        Assert.Matches(@"actions/checkout@v\d+\s+with:\s+ref: \$\{\{ needs\.validate\.outputs\.sha \}\}\s+fetch-depth: 0", Job("release"));
        Assert.Contains("SHA: ${{ needs.validate.outputs.sha }}", Job("release"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_commits_ci_checks_must_all_be_green()
    {
        string validate = Job("validate");

        Assert.Contains("commits/$SHA/check-runs", validate, StringComparison.Ordinal);
        Assert.Contains("for name in 'Build & test' 'Validate docs & governance'; do", validate, StringComparison.Ordinal);
        Assert.Contains("if [ \"$conclusion\" != success ]; then", validate, StringComparison.Ordinal);

        // The names are the CI workflow's own.
        string ci = File.ReadAllText(SourcePath(".github", "workflows", "ci.yml"));
        Assert.Contains("name: Build & test", ci, StringComparison.Ordinal);
        Assert.Contains("name: Validate docs & governance", ci, StringComparison.Ordinal);

        // A release/* commit has no CI until it is dispatched there; the script's own tests run in the docs job.
        Assert.Matches(@"\n  workflow_dispatch:\n", ci.Replace("\r\n", "\n"));
        Assert.Contains("run: pwsh -NoProfile -File tools/packaging/Test-ReleaseReady.ps1", ci, StringComparison.Ordinal);
    }

    [Fact]
    public void Only_the_release_job_can_write_and_two_releases_cannot_run_at_once()
    {
        Assert.Equal(1, Regex.Count(Release, @"contents: write"));
        Assert.Contains("contents: write", Job("release"), StringComparison.Ordinal);
        Assert.Matches(@"\npermissions:\n  contents: read\n", "\n" + Release);
        Assert.DoesNotContain("write", Job("validate") + Job("build"), StringComparison.Ordinal);
        Assert.Contains("checks: read", Job("validate"), StringComparison.Ordinal);

        Assert.Matches(@"\nconcurrency:\n  group: release\n  cancel-in-progress: false\n", "\n" + Release);
        Assert.DoesNotContain("contents: write", Build, StringComparison.Ordinal);
    }

    [Fact]
    public void The_artifact_holds_the_installer_the_feed_the_portable_zip_and_checksums_and_they_are_checked_before_tagging()
    {
        Assert.Contains("Noto-$env:VERSION-win-x64-portable.zip", Build, StringComparison.Ordinal);
        Assert.Contains("SHA256SUMS.txt", Build, StringComparison.Ordinal);
        Assert.Contains("-Algorithm SHA256", Build, StringComparison.Ordinal);
        Assert.Contains("path: ./artifacts/release", Build, StringComparison.Ordinal);

        // The zip is the publish folder New-Release.ps1 leaves; the zip and the checksums come after it, in the same artifact.
        Assert.Contains("$publish = Join-Path $root 'artifacts/publish/win-x64'", NewRelease, StringComparison.Ordinal);
        Assert.Contains("(Resolve-Path 'artifacts/publish/win-x64')", Build, StringComparison.Ordinal);
        Assert.True(Index(Build, "New-Release.ps1") < Index(Build, "SHA256SUMS.txt"));
        Assert.True(Index(Build, "SHA256SUMS.txt") < Index(Build, "actions/upload-artifact"));

        string release = Job("release");
        foreach (string file in new[] { "Noto.App-win-Setup.exe", "\"Noto.App-$VERSION-full.nupkg\" RELEASES releases.win.json", "assets.win.json", "\"Noto-$VERSION-win-x64-portable.zip\"", "SHA256SUMS.txt" })
        {
            Assert.Contains(file, release, StringComparison.Ordinal);
        }

        Assert.True(Index(release, "sha256sum -c SHA256SUMS.txt") < Index(release, "git tag -a"));
        Assert.Contains("Smart App Control", release, StringComparison.Ordinal);
    }

    [Fact]
    public void The_notes_are_found_by_text_never_by_a_pattern_made_from_the_version()
    {
        Assert.Contains("$l.StartsWith($heading, [StringComparison]::Ordinal)", Script, StringComparison.Ordinal);
        Assert.Contains("$heading = \"## [$Version] - \"", Script, StringComparison.Ordinal);
        Assert.Contains("-NotesOut notes.md", Release, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"\b(awk|grep|sed)\b[^\n]*CHANGELOG", Release);
    }

    [Fact]
    public void No_input_reaches_a_shell_except_through_an_environment_variable_and_every_action_is_a_pinned_major()
    {
        foreach (string text in new[] { Release, Build })
        {
            foreach (string line in text.Split('\n').Where(l => l.Contains("${{ inputs.", StringComparison.Ordinal)))
            {
                // The version as a workflow input or an environment variable; the commit only as a checkout's ref.
                Assert.Matches(@"^\s*((version|VERSION): \$\{\{ inputs\.version \}\}|ref: \$\{\{ inputs\.ref \}\})\s*$", line);
            }
        }

        foreach (Match use in Regex.Matches(Release + Build, @"uses: (\S+)"))
        {
            Assert.Matches(@"^(\./\.github/workflows/build\.yml|actions/[\w-]+@v\d+)$", use.Groups[1].Value);
        }
    }

    private static int Index(string text, string value)
    {
        int index = text.IndexOf(value, StringComparison.Ordinal);
        Assert.True(index >= 0, $"'{value}' was not found.");
        return index;
    }

    /// <summary>One job's text: from its key under <c>jobs:</c> to the next job.</summary>
    private static string Job(string name)
    {
        Match job = Regex.Match(Release, $@"(?ms)^  {name}:\n(.*?)(?=^  \S|\z)");
        Assert.True(job.Success, $"The job '{name}' was not found.");
        return job.Groups[1].Value;
    }

    /// <summary>A workflow without its comment lines (LF endings), so a comment cannot satisfy or fail a guard.</summary>
    private static string YamlCode(string yaml) =>
        string.Join('\n', yaml.Replace("\r\n", "\n").Split('\n').Where(l => !l.TrimStart().StartsWith('#')));

    /// <summary>Walks up to the repository root; a guard that silently skips is worse than none.</summary>
    private static string SourcePath(params string[] parts)
    {
        string relative = Path.Join(parts);

        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            string candidate = Path.Join(directory.FullName, relative);

            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException($"Could not locate {relative} by walking up from {AppContext.BaseDirectory}");
    }
}
