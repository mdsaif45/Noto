# ADR-024 — The release process: versions, stages, gates, and what the workflow enforces

**Status:** Proposed
**Date:** 2026-12-04
**Related:**
- ADR-008 (packaging: Velopack, self-contained, signing and the owner's decision to ship unsigned), ADR-002 (local-first: no network in the product, so no update check)
- [docs/project/releasing.md](../project/releasing.md) (the runbook that carries this out), [CHANGELOG.md](../../CHANGELOG.md), [rc-accessibility-checklist.md](../roadmap/rc-accessibility-checklist.md), the per-version plans [release-v0.1.md](../roadmap/release-v0.1.md) to [release-v0.3.md](../roadmap/release-v0.3.md)

---

## Context

Noto is a C#/.NET 9 WinUI 3 notes drawer in `mdsaif45/Noto`, built by one owner with AI agents. It has made three releases and tags, each by hand, and there is no written policy for any of them. What is observed on 2026-12-04:

1. **`release.yml` runs from any branch.** Actions › Release accepts any ref. `v0.4.0-beta.1` was tagged on `2a474e6`, a commit of the branch `release/0.4.0-beta.1`, which has 68 commits that are not on `main`. The tag is not in `main`'s history, and the build cannot be reproduced from `main`.
2. **Tags appear when someone clicks Publish.** The workflow creates a draft with `gh release create` and no tag; GitHub names the draft `untagged-<hash>` and creates the tag only on Publish. The draft `v0.1.0` (created 2026-11-06, target `f429bd7`) has been untagged for a month. `CHANGELOG.md` links `[0.1.0]` to a tag that does not exist.
3. **A version's CHANGELOG section was written on the release branch only.** `main`'s CHANGELOG has everything since `v0.2.0` under `[Unreleased]` and no `[0.4.0]`.
4. **The workflow checks too little of the CHANGELOG.** It greps for a `## [x.y.z]` heading. It does not check the date, and does not check that the heading is on `main`.
5. **`prerelease` is a hand-set input** (default true). A stable version can be marked pre-release and a beta can be marked stable. *Latest* is whatever GitHub decides.
6. **The assets lack checksums and a portable form.** There is no `SHA256SUMS.txt` and no portable zip. A user cannot check a download.
7. **There is no written policy** for versions, stages, gates, tagging or who does what. There are per-version checklists ([release-v0.1.md](../roadmap/release-v0.1.md), [release-v0.2-checklist.md](../roadmap/release-v0.2-checklist.md)) and nothing general.
8. **The sequence is broken.** `v0.1.0` is a draft, `v0.2.0` is published, v0.3 was never cut, and `v0.4.0-beta.1` was cut from a branch. 184 commits separate `v0.2.0` from `main`, all of them under `[Unreleased]`.
9. **200 stale remote branches.** The repository setting *Automatically delete head branches* is off.

The workflow today (`release.yml`) validates the version format, that the tag is free and that a CHANGELOG heading exists; builds with the reusable `build.yml`; and creates a draft with the installer, the package and Velopack's feed. It has `contents: write` for the whole workflow.

## Problem

1. Which versions and stages does Noto have, and what must be true before each is published?
2. From which commit is a release cut, and who creates the tag?
3. What does the release workflow itself enforce, and what is left to a person?
4. How is the existing history (defects 2, 8) set right without rewriting it silently?

## Decision

### R1. Versioning

- **Semantic Versioning 2.0.0.** While Noto is `0.x`, a minor version may break the data format or behaviour. The CHANGELOG already says so, and a breaking change is called out in it.
- **Tag = `v` + version:** `v0.4.0`, `v0.4.0-beta.1`, `v0.4.0-rc.1`.
- **Pre-release identifiers are exactly `alpha.N`, `beta.N` or `rc.N`,** N a positive integer with no leading zero. Nothing else (`beta`, `beta.0`, `rc.01`, `preview.1`) is a Noto version. The full pattern is `^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)(-(alpha|beta|rc)\.[1-9][0-9]*)?$`.
- **Skipping a minor is allowed only if the CHANGELOG says so** in the next version's section, in words such as: "0.3.0 was not released; its changes are in 0.4.0".
- **A published tag is never moved and never reused** once its release has been published. (Before publishing, a failed cut is undone; see R4.)

### R2. Stages

| Stage | Version | Published? | Meaning |
|---|---|---|---|
| **alpha** | `X.Y.Z-alpha.N` | **No.** Never a GitHub release | An internal build for the owner: workflow artifacts or a local `New-Release.ps1`. It may carry any state of `main` or a branch. It needs no tag. |
| **beta** | `X.Y.Z-beta.N` | Yes, as a pre-release | The milestone's feature work is merged on `main`; CI is green; the unit and guard tests pass; the runtime harness has passed for each area changed since the previous release, **on the released build**; known problems are listed in the release notes. |
| **rc** | `X.Y.Z-rc.N` | Yes, as a pre-release | The product code is frozen: after an rc, only docs, CI, test and harness changes land. The full desktop campaign and the RC accessibility checklist run on **the exact rc build** and are recorded. |
| **stable** | `X.Y.Z` | Yes, as the release | The last rc promoted **unchanged in product code**: rebuilt from `main` with only the version differing. Signing follows ADR-008: until a certificate exists, the owner's recorded decision *unsigned* applies and the release notes say so. |

An rc that needs a product-code change is not promoted: the fix lands on `main` and the next rc (`rc.N+1`) is cut.

### R3. Source of truth

- **A release is cut only from a commit on `main`**, the tip at the time.
- **The tag is an annotated tag on that commit, created by the release workflow,** never by clicking Publish. Publishing a draft whose tag already exists creates nothing and moves nothing.
- **Exception, hotfix:** a fix to a published version may be cut from a branch `release/<major>.<minor>`, created from that version's tag (`release/0.2` from `v0.2.0`). The workflow accepts `main` and `release/*` refs only. For `release/*` it requires the commit to descend from the version's previous tag (see R5). The fix lands on `main` first, or at the same time (runbook, *Hotfix*), so the line does not lose it.

### R4. Order of work

```text
PRs merge to main
  -> release PR on main: CHANGELOG [Unreleased] -> ## [X.Y.Z] - YYYY-MM-DD; new empty [Unreleased]; compare links; checklist ticked
  -> merge
  -> owner (or the lead agent at the owner's request): Actions > Release > Run on main, version X.Y.Z
  -> workflow validates, builds, tags (annotated), creates a DRAFT release
  -> owner smoke-tests the draft's installer, then publishes (or deletes the draft and the tag)
```

- **All changes reach `main` through PRs.** That includes the CHANGELOG, so the file on `main` always names every version that was cut.
- **The release PR** moves the CHANGELOG's `[Unreleased]` content under `## [X.Y.Z] - YYYY-MM-DD` (ISO date: the planned cut date), leaves an empty `[Unreleased]`, updates the compare links at the end of the file, and ticks the release checklist (runbook).
- **A draft is transient:** it is published or deleted within **3 days**. No draft stays for weeks.
- **A pre-release is never *Latest*.**
- **A cut that fails after the tag exists is undone before another is tried:** the draft and the tag are deleted (runbook). A version number is not consumed by a draft that never shipped.

### R5. What the release workflow enforces

`release.yml` is dispatched with **one input, `version`.** The `prerelease` input is removed.

**It refuses to start, or stops before any tag exists, unless all of these hold:**

| # | Check | Rule |
|---|---|---|
| 1 | **Ref** | The ref is `main` or `release/*`. Any other branch or tag stops the run. |
| 2 | **Version format** | `version` matches the R1 pattern. |
| 3 | **Precedence** | The version is greater, by SemVer precedence, than every existing `v*` tag (for a `release/<major>.<minor>` ref, than every existing tag of that major.minor; see the note below). `0.4.0-rc.1` > `0.4.0-beta.2` > `0.4.0-beta.1`, and `0.4.0` > every `0.4.0-*`. |
| 4 | **Tag free** | The tag `v<version>` does not exist on the remote. |
| 5 | **Commit on the allowed line** | For `refs/heads/main`: the commit is an ancestor of `origin/main` (`git merge-base --is-ancestor <sha> origin/main`). For `release/<major>.<minor>`: the version's major.minor equals the branch's, and the commit descends from the version's previous tag, the highest existing `v<major>.<minor>.*` tag. |
| 6 | **CHANGELOG** | At that commit, `CHANGELOG.md` has a heading `## [<version>] - YYYY-MM-DD`, the date is a valid calendar date and **not in the future**. |
| 7 | **CI green** | The CI check suite on that commit has completed and succeeded. On `release/*`, where CI does not run today, the workflow says so and skips the check; the owner then records a local `dotnet test` result in the release PR. |

The checks 2 to 6 are in **`tools/packaging/Assert-ReleaseReady.ps1`**, so they can be unit-tested. Check 7 is a step of the workflow.

**Then it:**
1. builds with the existing reusable `build.yml`, which also produces the portable zip and `SHA256SUMS.txt` (R6);
2. creates the **annotated** tag at that commit with `git tag -a v<version> -m "Noto <version>"` and pushes it;
3. runs `gh release create v<version> --verify-tag --draft`, title `Noto v<version>`, with notes from the CHANGELOG section plus a fixed footer (the build is unsigned, so SmartScreen and Smart App Control may block or warn; how to check the download against the checksums);
4. derives **prerelease** from the version: a version with `-` is a pre-release; a version without it is not. The release is marked `--latest` only when it is not a pre-release (and `--latest=false` for a pre-release). A hotfix of an older line is not *Latest* either: *Latest* is the highest stable version;
5. attaches `Noto.App-win-Setup.exe`, `Noto.App-<version>-full.nupkg`, `RELEASES`, `releases.win.json`, `assets.win.json` (the Velopack feed), `Noto-<version>-win-x64-portable.zip` and `SHA256SUMS.txt` (the SHA-256 of every other attached file).

It runs in a **concurrency group**, so two releases cannot run at once, and it has **`contents: write` on the release job only**; the other jobs are read-only.

> **Note, hotfix precedence.** "Greater than every existing tag" cannot hold for a hotfix: `0.2.1` is lower than `0.4.0-beta.1`. For a `release/*` ref the comparison is against the tags of the same major.minor.

**What the workflow does not enforce.** These are the owner's, recorded in the release PR (runbook):
- the harness, the campaign, the accessibility checklist and the install gates (R8);
- that the notes list known problems;
- the smoke test of the draft and the decision to publish;
- the 3-day limit on a draft;
- whether the stage was chosen correctly (that an rc is frozen, that a stable is the rc unchanged).

### R6. The build produces the portable zip and the checksums

`build.yml` uploads, in the same artifact as the installer, `Noto-<version>-win-x64-portable.zip` (a zip of the self-contained publish folder, `artifacts/publish/win-x64`, which `New-Release.ps1` leaves after packing with `vpk --noPortable`) and `SHA256SUMS.txt`. Running `New-Release.ps1` locally keeps the same outputs as before. The portable zip is for people who cannot or will not run the installer; it has no uninstaller, and no data of Noto's is in it.

### R7. GitHub hygiene (recommended; not applied by this ADR)

- Turn on *Automatically delete head branches*; delete merged branches (defect 9).
- Keep one milestone per minor (`v0.4`).
- *Latest* is the newest stable release.
- Release titles are `Noto v<version>`.

### R8. Gates, by stage

`yes` = required and recorded before publishing. `-` = not required. A gate that is not a CI check is recorded in the release PR's checklist, with the build SHA and, for a person's check, the Windows version.

| Gate | beta | rc | stable |
|---|---|---|---|
| Merged on `main` (R3) | yes | yes | yes |
| CI green on the commit | yes | yes | yes |
| Unit and guard tests pass | yes | yes | yes |
| Runtime harness passed on the released build, for each area changed since the previous release | yes | yes (all areas: see next row) | yes (the rc's record stands, R2) |
| Full desktop campaign on the exact build | - | yes | the rc's record stands; product code unchanged |
| RC accessibility checklist ([rc-accessibility-checklist.md](../roadmap/rc-accessibility-checklist.md)) | - | yes | the rc's record stands |
| Upgrade with an existing database (`Invoke-Install.ps1`) | - | yes | yes |
| Uninstall keeps the data (`Invoke-Install.ps1`) | - | yes | yes |
| Clean Windows 10 22H2 install | - | yes | yes |
| Clean Windows 11 24H2 install | - | yes | yes |
| Signing | - (unsigned) | - (unsigned) | per ADR-008: signed, or the owner's recorded *unsigned* decision, stated in the notes |
| CHANGELOG section dated (R5 #6) | yes | yes | yes |
| Release notes list known problems | yes | yes | yes |

The first four rows of a stable are an rc's record carried forward **only if** the stable's product code is the rc's (R2). The build for a stable is rebuilt from `main`; the CHANGELOG, docs and CI may differ.

### R9. No update check in v0.x

Noto has no in-app update check in v0.x (`App.xaml.cs` says so, and ADR-002's "no network" holds). The Velopack feed files are attached to a release so that a later slice can read them. Nothing says that Noto updates itself.

### R10. Where this starts, and what is open

See the next two sections.

## Where this starts

Facts as of 2026-12-04. None of them is rewritten by this ADR.

| Version | State | Notes |
|---|---|---|
| `v0.1.0` | A **draft**, never published, no tag | Created 2026-11-06, target `f429bd7` (on `main`); its product code is that of `70f5897` (on `feat/packaging`, not on `main`), the build the campaign ran on. The CHANGELOG `[0.1.0]` link points to a tag that does not exist. |
| `v0.2.0` | The first published release, **unsigned** | Tag `1a60096` is on `main`. Latest. |
| v0.3 | **Never cut** | Its plan, [release-v0.3.md](../roadmap/release-v0.3.md), exists; its changes are in `[Unreleased]`. |
| `v0.4.0-beta.1` | Published pre-release, 2026-12-04, **cut from a branch** | Tag on `2a474e6`, branch `release/0.4.0-beta.1`, 68 commits not on `main`. It is to be superseded. |

The next stable, `v0.4.0`, is the first release cut under this ADR. Until the owner accepts this ADR, the workflow and the runbook describe the intended process and the old behaviour is not changed in anyone's name.

## Open decisions

The owner decides. Each has a recommendation and its reason.

| # | Decision | Recommendation | Reason |
|---|---|---|---|
| **D1** | `v0.4.0-beta.1`: **delete** it (release, tag, branch `release/0.4.0-beta.1`) and cut beta.1 again from `main` once the UI PRs are on `main`, or **keep** it and supersede it with `beta.2` | **Delete and re-cut**, if the owner knows nobody else installed it; otherwise keep it and cut `beta.2`. | Defect 1: the tag is not in `main`'s history and its build cannot be reproduced. It is a pre-release published today, with no support promise. Deleting it and cutting `beta.1` from `main` makes every tag reachable from `main` and the sequence read as it says. The cost is one tag name pointing at different bytes, which matters only if someone has the first build. |
| **D2** | The `v0.1.0` draft: **delete** it, or **publish** it with the tag on its target | **Publish it, once, after creating the tag by hand** (`git tag -a v0.1.0 f429bd7 -m "Noto 0.1.0"`, pushed), marked not *Latest*, its notes saying v0.2.0 replaces it. | The CHANGELOG, `release-v0.1.md` and the README already treat 0.1.0 as released on 2026-11-06, the installer is the build the campaign ran on, and the target is a commit on `main`. The sequence `v0.1.0, v0.2.0` becomes whole and the dead link is fixed. Tagging on `70f5897` would put the tag off `main` again (it is on `feat/packaging`). This is the only tag not made by the workflow (R3), recorded here. |
| **D3** | v0.3: **fold** it into 0.4.0, or **cut** 0.3.0 | **Fold.** The `[0.4.0]` section says "0.3.0 was not released; its changes are in 0.4.0" (R1). | A 0.3.0 cut now would be today's `main`, which already holds 0.4 work, so it would not be the v0.3 the plan describes. The milestone and the plan document keep their names. |
| **D4** | Turn on *Automatically delete head branches* | **Yes**, and delete the merged branches. | It is one switch. 200 stale branches hide the ones that matter. A PR's branch can be restored from the PR page. Tags and `release/*` branches are not PR heads and are not touched. |

## Consequences

### Positive
- Every tag is on `main` (or a `release/*` line that descends from a tag), so a release can be rebuilt from its tag.
- A tag exists before anyone can publish; a published release always has a live tag and a CHANGELOG section on `main`.
- A pre-release cannot be marked stable and a stable cannot be marked pre-release.
- A user can check a download against `SHA256SUMS.txt`, and has a portable zip.
- Stages and gates are written once, and the runbook turns them into steps.

### Negative
- **More steps for a release:** a release PR before the run. That is the price of defects 3 and 4.
- **The gates are manual.** The workflow cannot see the harness, the campaign or the accessibility check; it relies on the owner recording them. It enforces the form of a release, not its quality.
- **Hotfix CI is not automatic.** CI does not run on `release/*` today.
- **Unsigned builds** still warn on first run (ADR-008); the footer says so.
- **A failed cut after tagging needs a manual clean-up** (delete tag and draft). It is rare and written in the runbook.

### Rules, binding
1. A release is cut by Actions › Release from `main` (or `release/*` for a hotfix), never by hand and never from another ref.
2. The tag is annotated, made by the workflow, and never moved or reused once published.
3. The CHANGELOG section for a version is on `main` before the version is cut.
4. A pre-release is never *Latest*; *prerelease* follows the version.
5. A draft is published or deleted within 3 days.
6. An alpha is never a GitHub release.
7. No claim that Noto updates itself (R9).

### Testing requirements
- [ ] `Assert-ReleaseReady.ps1` has unit tests, run in CI: valid and invalid versions (each R1 case above), precedence including pre-release order and a hotfix line, an existing tag, a missing heading, a bad date, a future date, a commit that is not on `main`, a `release/*` commit that does not descend from the previous tag.
- [ ] `release.yml` is read, not run, in review: the trigger has only `version`; the permissions are `contents: read` at the top and `contents: write` on the release job; the concurrency group exists; `--verify-tag --draft` and the `--latest` rule are as in R5.
- [ ] A first run of the workflow for a pre-release is the test of the workflow itself: the draft is inspected against the runbook's list (names, sizes, `SHA256SUMS.txt`, notes, footer) before anything is published.

## Alternatives rejected

| Option | Why |
|---|---|
| **Tag on publish** (as today) | Defect 2: a draft has no tag, and a click, not a rule, decides what the tag points to. It cannot check that the commit is on `main`. |
| **A release branch for every release** | A branch that lives for one cut, for a solo owner, is the source of defect 1. Releases come from `main`; a `release/<major>.<minor>` branch exists only to fix a published version. |
| **Calendar versioning** | Noto's data format and behaviour can break at a minor; the number must say that, and SemVer's `0.x` rule does. |
| **A release on every merge** | Noto is a desktop app with an unsigned installer and a manual gate for each stage; a draft per merge would be 184 drafts. The gates (R8) need a person. |
| **Velopack channels now** | Channels exist for an in-app update check, which v0.x does not have (R9). The pre-release identifiers carry the stage until a later slice adds the check; then channels are reconsidered. |
| **Tagging by hand** | Not reviewable and not checked. The workflow tags so that the tag is checked before it exists. |
| **Keep the `prerelease` input** | Defect 5: a human choice that the version already states. |

## Future reconsideration criteria

- An in-app update check is added: reconsider Velopack channels and the feed (R9).
- A certificate exists: signing moves from the owner's *unsigned* decision to a gate (ADR-008).
- More than one person cuts releases: reconsider a protected-tag rule and required reviewers on the release environment.
- Releases become frequent enough that the release PR is the bottleneck: reconsider generating the CHANGELOG move.
