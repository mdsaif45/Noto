# Releasing Noto

**Status:** follows [ADR-024](../decisions/ADR-024-release-process.md) (Accepted, 2026-12-04; amended 2026-12-27). **Date:** 2026-12-27.

This is the runbook: the steps and the commands. The reasons, the stage definitions and the gates table are in ADR-024; this file does not repeat them. Run every `git` and `gh` command in Git Bash.

```text
PRs -> main -> release PR (CHANGELOG) -> merge -> Actions > Release (main) -> DRAFT + tag -> smoke test -> publish (--latest=true|false)
                                                                              |
                                                          fails after tagging: delete draft + tag, fix, run again
```

Who: the **owner** decides, tests the draft and publishes. The lead agent may run the steps at the owner's request. Nobody tags by hand (one recorded exception: ADR-024 D2).

## Versions and stages (short)

**The normal release is a stable one.** A beta or an rc is published only when people outside the project are asked to test it; with no rc, the rc gates are run on the stable's draft (ADR-024, amendment of 2026-12-27).

| You want | Version | Published? |
|---|---|---|
| An internal build | `X.Y.Z-alpha.N` | No. Never a GitHub release. Steps in [Alpha](#alpha) |
| A published pre-release for testers | `X.Y.Z-beta.N` | Yes, pre-release |
| A frozen candidate | `X.Y.Z-rc.N` | Yes, pre-release |
| The release | `X.Y.Z` | Yes; *Latest* when cut from `main` (set at publish, step 8) |

The version must match `^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(-(alpha|beta|rc)\.[1-9][0-9]*)?\z` and be greater than every existing `v*` tag. An alpha matches it but the workflow refuses it: an alpha is a build, not a release. The gates for each stage: [ADR-024, R8](../decisions/ADR-024-release-process.md#r8-gates-by-stage).

## Alpha

No release, no tag, no CHANGELOG section.

```bash
# either a local build ...
pwsh tools/packaging/New-Release.ps1 -Version 0.5.0-alpha.1
# ... or the workflow artifact: Actions > Build artifacts > Run workflow, version 0.5.0-alpha.1
```

The result is in `artifacts/release/` (local) or in the run's `noto-windows` artifact. Delete it when you are done.

## Cutting a beta, an rc or a stable

Replace `X.Y.Z[-stage.N]` with the version, for example `0.3.0`. The version's *Release vX.Y.Z* issue carries its checklist.

1. **Check the stage's gates** in [ADR-024, R8](../decisions/ADR-024-release-process.md#r8-gates-by-stage). Run what is not a CI check (harness on the build, campaign, accessibility checklist, install checks) and keep the results for step 3.
   - For a **stable** after an rc, the last rc's product code must be unchanged:
     ```bash
     git diff --stat vX.Y.Z-rc.N origin/main -- src
     ```
     No output means unchanged.
2. **Open the release PR from a branch off `main`** (`docs/release-X.Y.Z`):
   ```bash
   git fetch origin
   git switch -c docs/release-X.Y.Z origin/main
   ```
3. **Edit `CHANGELOG.md`** in that PR (the release PR checklist below). For a **stable** after betas or rcs, `[Unreleased]` is empty: fold the bullets of the `[X.Y.Z-beta.N]` and `[X.Y.Z-rc.N]` sections under `## [X.Y.Z] - YYYY-MM-DD`, and delete those headings and their link lines (their tags keep them). Open the PR with `.github/pull_request_template.md`, paste the checklist into *Testing*, and fill it in.
4. **Merge the release PR** when CI is green. Wait for CI on the merge commit on `main`.
5. **Dispatch the workflow on `main`:**
   ```bash
   gh workflow run release.yml --ref main -f version=X.Y.Z
   gh run list --workflow=release.yml --limit 1
   gh run watch          # pick the run
   ```
   The workflow validates (ref, version, precedence, tag, commit on `main`, CHANGELOG heading and date, CI), builds, installs the result on the new build machine over the latest release (`Test-Install.ps1`), creates the **annotated tag** `vX.Y.Z` on that commit and a **draft** release. It does not publish.
6. **Check the draft** (list below).
7. **Smoke-test the installer** from the draft on a Windows machine (it is unsigned: SmartScreen and Smart App Control may warn or block; ADR-008). Install, start, make a note, quit, start again. With no rc, run the rc gates on this draft too. Then **write the release page** from [the template](release-page-template.md) and put it on the draft:
   ```bash
   gh release edit vX.Y.Z --notes-file page.md
   ```
8. **Publish within 3 days,** or delete the draft and the tag (below). The owner sets *Latest* in the same command, because GitHub ignores it on a draft and publishing a draft makes it *Latest* by default:
   ```bash
   gh release edit vX.Y.Z --draft=false --latest=<true|false>
   ```
   `--latest=true` only for a stable cut from `main`; `--latest=false` for a pre-release and for a hotfix. The run's summary prints the command with the right value. The tag already exists, so publishing creates and moves nothing.
9. **Check the result:**
   ```bash
   gh release list --limit 5
   git fetch --tags && git merge-base --is-ancestor vX.Y.Z origin/main && echo "tag is on main"
   ```
   The newest stable has *Latest*; a pre-release has *Pre-release*. The CHANGELOG's `[X.Y.Z]` link opens.
10. **For a stable, close the milestone** (named as the tag, `vX.Y.Z`) and the release's issue. What is still open moves to the next version or to *Backlog*.

## The release PR checklist

Paste into the release PR. Every box is ticked by the person who did it, with the evidence (a run URL, a record, a SHA).

```markdown
Release: X.Y.Z[-stage.N]   Commit built: (the merge commit, filled in after merge)

CHANGELOG.md
- [ ] `[Unreleased]` content moved under `## [X.Y.Z] - YYYY-MM-DD` (ISO date of the planned cut; the workflow accepts a date up to one day ahead of UTC, for time zones, and no later)
- [ ] (stable) the section is the whole milestone's notes: the bullets of every `[X.Y.Z-beta.N]` and `[X.Y.Z-rc.N]` section folded in, and those headings and their link lines removed (the tags keep them)
- [ ] a new, empty `## [Unreleased]` above it
- [ ] compare links at the end of the file: `[Unreleased]` compares `vX.Y.Z...main`; `[X.Y.Z-stage.N]` compares the previous tag (any stage) to its tag; `[X.Y.Z]` of a stable compares the previous **stable** tag to `vX.Y.Z` (the first release: the `releases/tag/` link)
- [ ] if a minor was skipped: the section says so ("0.3.0 was not released; its changes are in 0.4.0"); the workflow does not check this
- [ ] breaking changes (data format, behaviour) are called out
- [ ] known problems are listed (beta, rc, stable)

Gates for the stage (ADR-024, R8), with the evidence
- [ ] merged on `main`; CI green on the commit
- [ ] unit and guard tests pass
- [ ] runtime harness passed on the released build, for each area changed since the previous release
- [ ] (rc, stable) full desktop campaign and the RC accessibility checklist, on the exact build
- [ ] (rc, stable) upgrade with an existing database; uninstall keeps the data; clean Windows 10 22H2 and 11 24H2 installs
- [ ] signing: signed, or the owner's recorded *unsigned* decision (the notes say so)
- [ ] (stable) product code is the last rc's: `git diff --stat vX.Y.Z-rc.N <commit> -- src` is empty

Other
- [ ] version is greater than every existing `v*` tag; the tag `vX.Y.Z` does not exist
- [ ] roadmap or plan document for the milestone updated, if it names the release
```

## What to check on the draft

Open the draft (Releases page, or `gh release view vX.Y.Z --web`).

- [ ] **Title** is `Noto vX.Y.Z[-stage.N]`; the **tag** is `vX.Y.Z[-stage.N]` and the target is the commit you meant (`git rev-parse vX.Y.Z^{commit}`, the same as the CHANGELOG commit on `main`).
- [ ] The tag is **annotated:** `git cat-file -t vX.Y.Z` prints `tag`.
- [ ] **Pre-release** is ticked for a version with `-`, and not ticked for one without. A draft shows no *Latest*: you set it at publish (step 8).
- [ ] **Notes** are the CHANGELOG section, then the fixed footer (unsigned, SmartScreen / Smart App Control, checksums).
- [ ] **Seven assets**, none missing, none empty: `Noto.App-win-Setup.exe`, `Noto.App-X.Y.Z[-stage.N]-full.nupkg`, `RELEASES`, `releases.win.json`, `assets.win.json`, `Noto-X.Y.Z[-stage.N]-win-x64-portable.zip`, `SHA256SUMS.txt`.
- [ ] **Checksums match:**
  ```bash
  mkdir -p /tmp/noto-check && cd /tmp/noto-check
  gh release download vX.Y.Z --dir .
  sha256sum -c SHA256SUMS.txt
  ```
  If `gh release download` cannot find a draft by tag, download the assets from the draft's page.
- [ ] The portable zip unpacks and `Noto.exe` starts.
- [ ] Nothing in the notes claims an update check or automatic updates (there is none in v0.x).

If anything is wrong, **delete the draft and the tag** (below), fix, and run again. Do not edit an asset in place.

## Publish, or delete

**Publish** (step 8): `gh release edit vX.Y.Z --draft=false --latest=<true|false>`. Within 3 days of the run. If you use the *Publish release* button instead, its *Set as the latest release* box must say the same.

**Delete a draft that is not going to be published,** and its tag:

```bash
gh release delete vX.Y.Z --cleanup-tag --yes
```

If `gh` does not find the draft by tag, find it by id and delete the two pieces:

```bash
gh api repos/mdsaif45/Noto/releases --jq '.[] | select(.draft) | {id, name, tag_name}'
gh api -X DELETE repos/mdsaif45/Noto/releases/<id>
git push origin :refs/tags/vX.Y.Z
```

A **published** release is not deleted to correct it: cut the next version. (The one exception was `v0.4.0-beta.1`, deleted by the owner on 2026-12-27: ADR-024, its amendment.)

## If the workflow fails

| Where it failed | State | Do |
|---|---|---|
| Before the tag (validation, build) | Nothing created | Read the run's error. Fix the cause (CHANGELOG, a failing check, the version) in a PR to `main`, merge, dispatch again. The same version can be used. |
| After the tag, before the draft | A tag, no draft | If the cause is transient (a network error): *Re-run failed jobs* on the run. The tag step keeps a tag already at the validated commit. Otherwise delete the tag (`git push origin :refs/tags/vX.Y.Z`), fix the cause and dispatch again. |
| After the draft was created | A tag and a draft | Delete both (above). Fix the cause. Dispatch again. |

Do not move a tag, and do not leave a half-made draft: a new dispatch refuses a version whose tag exists.

## Hotfix of a published version

For a defect in a published version when `main` has moved on. Example: `0.2.1` for `v0.2.0`.

1. **Fix it on `main` first,** through a PR as usual, and note the commit(s).
2. **Make the line branch from the tag** (once per minor):
   ```bash
   git fetch --tags origin
   git switch -c release/0.2 v0.2.0
   git push -u origin release/0.2
   ```
3. **Bring the release machinery to the line,** once, in a PR into `release/0.2`: the branch starts from an old tag, and the workflow that runs is the branch's own file.
   ```bash
   git switch -c docs/release-machinery-0.2 release/0.2
   git checkout origin/main -- .github/workflows tools/packaging
   ```
4. **Bring the fix to the line:** a PR into `release/0.2` that cherry-picks the commit(s) (`git cherry-pick -x <sha>`), with the harness for the area run on the build.
5. **Release PR into `release/0.2`:** `CHANGELOG.md` gets `## [0.2.1] - YYYY-MM-DD` with the fix. A second PR to `main` carries the same section into `main`'s CHANGELOG under the right place, so `main` names every version cut.
6. **Run CI on the branch.** CI does not run on `release/*` by itself, and the workflow requires both CI checks to be green on the commit. After the release PR is merged, dispatch CI on the line and wait for green:
   ```bash
   gh workflow run ci.yml --ref release/0.2
   gh run watch          # pick the run
   ```
7. **Dispatch from the line:**
   ```bash
   gh workflow run release.yml --ref release/0.2 -f version=0.2.1
   ```
   The workflow requires the branch's major.minor to match, the commit to descend from `v0.2.0`, and the version to be greater than every `v0.2.*` tag. It creates the draft with `--latest=false`.
8. Check, smoke-test and publish as in steps 6 to 9 above, with `--latest=false`: a hotfix of an older line is never *Latest*.

## The gates

The table is [ADR-024, R8](../decisions/ADR-024-release-process.md#r8-gates-by-stage). It is not copied here, so there is one copy to keep right.

## What this runbook does not do

- No update check, and no claim of one: Noto has none in v0.x (ADR-024, R9).
- No branch clean-up. See ADR-024, R7 and D4 (the owner turns on *Automatically delete head branches*).
