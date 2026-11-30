# Code signing: cost, lead time and the unsigned fallback

Research for [#5](https://github.com/mdsaif45/Noto/issues/5). Docs only: nothing
here is bought or built. Sources were read on **2026-11-30**; prices and rules
change, so re-check before paying. The earlier summary in
[ADR-008, *Signing*](../decisions/ADR-008-packaging-and-identity.md) (2026-10-13)
still stands; this document extends it with the Velopack flag, the SignPath
terms, distribution through winget, the release-note text and the owner's
checklist.

## 1. Question

What does it cost, and how long does it take, to sign Noto's releases, for a solo
maintainer with a public MIT repository? And if Noto is not signed, can it still
be shipped?

## 2. Where Noto is today

| Fact | Evidence |
| ---- | -------- |
| Unpackaged, self-contained, installed per user by Velopack | ADR-008 |
| v0.1 and v0.2 ship **unsigned** (owner decision, 2026-11-06) | `docs/roadmap/release-v0.1.md`, README *Install* |
| v0.2.0 assets: `Noto.App-win-Setup.exe`, `Noto.App-0.2.0-full.nupkg`, `RELEASES`, `releases.win.json`, `assets.win.json`. **No checksum file.** | `gh release view v0.2.0` |
| The release is created as a draft by `release.yml` (manual dispatch), built by `build.yml` through `tools/packaging/New-Release.ps1` | `.github/workflows/` |
| The script already has a switch: `-SignParams` is passed to `vpk pack --signParams` | `New-Release.ps1`, line 56 |
| The sparse (identity) package is not built yet; it needs signing, the unpackaged exe does not | ADR-008 |

What an unsigned user sees is in section 6.

## 3. What decides the choice

1. **Where the publisher lives.** Microsoft's service is open to individuals only
   in the USA and Canada, to organisations in the USA, Canada, the EU and the UK.
2. **Whose name appears** as publisher in the SmartScreen prompt and in file
   properties.
3. **Whether the sparse package is built.** Only that part makes signing
   mandatory; an unpackaged Noto runs unsigned.
4. **SmartScreen is not bought.** No option gives instant trust (section 5).

## 4. Options

Prices are as published on the dates in the sources column.

| Option | Cost | Lead time | Who qualifies | SmartScreen effect | Fit for a solo maintainer with a GitHub repo |
| ------ | ---- | --------- | ------------- | ------------------ | -------------------------------------------- |
| **Azure Artifact Signing** (formerly Trusted Signing) | About $9.99/month (Basic tier, 5,000 signatures, one profile of each type). Billed in full from the day the account exists, not prorated. Needs a **paid** Azure subscription: free, trial and sponsored ones are refused | Identity validation: "a few business days" (Microsoft). Individuals verify with a government ID, a Verified ID and a face check; three attempts at most; it cannot be expedited | Organisations in USA, Canada, EU, UK. **Individuals in USA and Canada only.** Subject name is the validated legal name; no custom CN or O | Reputation builds over time; no instant trust. A consistent identity lets later releases inherit | **Best fit if the owner is eligible.** No token, signs from GitHub Actions, cheapest. Ruled out if the owner is an individual outside USA or Canada |
| **OV or IV certificate** from a public CA | Microsoft quotes $150 to $300/year. Resellers in 2026 list IV/OV from about $219/year; SSL.com's own IV price was $129/year plus key storage (token $379, or a cloud signing subscription) | Several business days. DigiCert's individual route needs a video call | Anyone, worldwide. IV is the individual form of OV | Same as Artifact Signing | **The fallback when Microsoft's service is closed to the owner.** Cloud HSM signing avoids shipping a token but adds a subscription |
| **EV certificate** | $250 to $690/year depending on seller | Longer validation | Organisations only (no individual EV) | **None.** EV stopped bypassing SmartScreen in 2024 | Not worth it. Needed only for kernel drivers, which Noto is not |
| **SignPath Foundation** (free, open source) | Free | Application and review; acceptance is discretionary | OSI-licensed, actively maintained, **already released**, built by an automated verifiable pipeline | Same as OV (OV-level certificate) | **Possible, with a cost: the certificate names SignPath Foundation, not Noto, as publisher.** Every release needs a manual approval, roles (author, reviewer, approver) and MFA for the team, and a "Code signing policy" section on the home and download pages. A one-person team fills all three roles |
| **Microsoft Store (MSIX)** | Free; Microsoft re-signs | Certification per release | Anyone with a Store account | No SmartScreen warning | A different channel and a different packaging path from ADR-008. A possible later secondary channel |
| **Self-signed** | Free | None | Development only | Behaves as unsigned for public users | Only for building the sparse package on the dev machine |

Sources: [Microsoft Learn, Code signing options](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options) (page updated 2026-11-10);
[Artifact Signing FAQ](https://learn.microsoft.com/en-us/azure/artifact-signing/faq) (updated 2026-11-20);
[Artifact Signing pricing](https://azure.microsoft.com/pricing/details/artifact-signing/) (read 2026-11-30; the page shows tiers and quotas but its base price did not render, so $9.99 is Microsoft Learn's figure and the Azure pricing calculator is the authority);
[SignPath Foundation terms](https://signpath.org/terms) (a draft, read 2026-11-30);
[CA/Browser Forum code signing working group minutes](https://cabforum.org/2026/03/12/2026-03-12-minutes-of-the-code-signing-certificate-working-group/) (2026-03-12);
[SSL.com IV code signing](https://www.ssl.com/products/software-integrity/code-signing/iv/) and [eSigner pricing](https://ssl.com/guide/esigner-pricing-for-code-signing/);
[Sectigo code signing](https://sectigo.com/ssl-certificates-tls/code-signing).

**Hardware and validity rules (all CAs).** Since June 2023 the private key of an
OV or EV certificate must live on a hardware token or an HSM. For certificates
issued from 2026-03-01 the maximum validity is 460 days, so a "multi-year"
purchase means yearly re-issue (DigiCert has stopped selling 2 and 3 year
certificates; Sectigo ships a new token each year). Budget for a renewal every
year, not every three.

## 5. SmartScreen, as Microsoft describes it

Source: [SmartScreen reputation for Windows app developers](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation) (updated 2026-08-17).

- SmartScreen weighs two signals: **publisher reputation** (is it signed, by a
  known certificate) and **file-hash reputation** (has this exact file been run
  by many users without harm).
- **EV certificates no longer give instant reputation.** Microsoft: paying a
  premium for EV only to avoid warnings "is no longer justified".
- A signed first download still shows a warning, with the **publisher name
  displayed**. The prompt stops once the hash has enough history: "several weeks
  and hundreds of clean installs from a wide audience". There is no published
  threshold and no way to submit a file for consumer reputation.
- **Unsigned files restart from zero on every version.** Signed files with the
  same publisher identity can carry reputation between versions.
- Signing with Artifact Signing, OV or SignPath gives the same SmartScreen
  treatment. Microsoft's FAQ suggests submitting a still-flagged signed file to
  [Microsoft Security Intelligence](https://www.microsoft.com/wdsi/filesubmission).
- **Smart App Control** (Windows 11) is separate: when it is on, it blocks
  unsigned executables that lack positive reputation, and there is no per-app
  "Run anyway". It checks every module, not only downloads.

Consequence: signing makes the prompt say *who* published Noto and lets
reputation accumulate; it does not remove the first-weeks warning.

## 6. The unsigned fallback

**What users see today (v0.1, v0.2).**

| Situation | Result |
| --------- | ------ |
| Download `Setup.exe` in a browser, run it | SmartScreen: *Windows protected your PC*, publisher "Unknown". *More info*, then *Run anyway* continues |
| Smart App Control on | Blocked. The only way through is turning Smart App Control off |
| Managed PC with a policy that disables "Run anyway" | Blocked outright |
| Built from source, or a file copied without the internet mark | No prompt |
| Every new release | Starts from zero reputation; the prompt returns |

**Is an unsigned pre-release viable?** For dogfooding and for testers who accept
the prompt on a PC without Smart App Control: yes. As a general public release:
no, some Windows 11 PCs refuse it. This matches ADR-008.

**How to make unsigned shipping honest.**

1. **Publish SHA256 checksums** with every release. v0.2.0 has none. Add a
   `SHA256SUMS.txt` generated in the release job, covering the Setup.exe and the
   nupkg. Users verify with `Get-FileHash .\Noto.App-win-Setup.exe -Algorithm SHA256`.
2. **Say so in the release notes**, before the download list (text below).
3. **Keep the build reproducible and public**: the release workflow is in the
   repository and the draft is created by CI from a tag, so the file a user
   downloads is the file CI built.
4. **Prefer the Microsoft Store only as a later, separate channel** (section 8).

**Release-notes text (copy for each unsigned release).**

> **This installer is not signed yet.** Windows will show *Windows protected your
> PC* the first time you run it. Check the file's SHA256 against
> `SHA256SUMS.txt` on this page, then choose *More info*, then *Run anyway*.
> To check: `Get-FileHash .\Noto.App-win-Setup.exe -Algorithm SHA256`. On a PC
> with Smart App Control turned on, Windows will block it and Noto cannot be
> installed there until it is signed. The warning appears on every new version.
> Noto never uses the network, and the source and the build that produced this
> file are public.

**winget and Scoop with an unsigned installer.**

- winget manifests require the installer's `InstallerSha256`; a mismatch fails
  validation, and `winget hash` computes it
  ([Microsoft Learn, submit your manifest](https://learn.microsoft.com/windows/package-manager/package/repository)).
  Submission validation also runs SmartScreen against the download URL. Whether
  an unsigned installer is accepted was **not confirmed** by any source read:
  treat it as UNKNOWN and test with a draft manifest before promising winget.
- winget downloads and runs the installer itself, so Smart App Control still
  applies to an unsigned file. Distribution through winget does not fix the
  signing problem, and an unsigned package would give some users an install that
  fails.
- Scoop and winget both need a stable, versioned URL and a hash per release; the
  checksum file above serves both. Neither is built yet, and neither is a
  reason to sign early.

## 7. How Velopack signs

Source: [Velopack, Code Signing](https://docs.velopack.io/packaging/signing) (read 2026-11-30).

| Flag | Use |
| ---- | --- |
| `--azureTrustedSignFile <metadata.json>` | Artifact Signing. Needs Velopack 1.3 or later (ADR-008 records Velopack 1.2.161 in use; **check the version before relying on it**). JSON keys: `Endpoint`, `CodeSigningAccountName`, `CertificateProfileName`. Authenticates with `DefaultAzureCredential`; the identity needs the *Artifact Signing Certificate Profile Signer* role. Timestamps with `timestamp.acs.microsoft.com` |
| `--signParams "<signtool args>"` | Any certificate signtool can reach. Omit the `sign` verb; use absolute paths. Already wired as `New-Release.ps1 -SignParams` |
| `--signTemplate "<tool> ... {{file}}"` | Any other tool (AzureSignTool, JSign); `{{file...}}` batches |
| `--signParallel 1` | Sign one file per signtool call instead of 10 |

What gets signed: the app binaries, `Setup.exe` and an MSI if built; files
already signed (third-party DLLs) are left alone. So one `vpk pack` signs
`Noto.exe`, the DLLs Noto ships and the installer. The `.nupkg` and the update
feed are not Authenticode files.

## 8. Recommendation

1. **Now (v0.3 to v0.4 dogfooding):** stay unsigned and unpackaged. Add
   checksums and the release-notes text (section 6). Cost: nothing.
2. **First public release:**
   - If the owner is an **individual in the USA or Canada**, or an organisation
     in the USA, Canada, EU or UK: **Azure Artifact Signing**, about $120/year.
   - Otherwise: an **IV certificate with cloud or token key storage**, about
     $130 to $300/year plus storage, renewed yearly.
   - **SignPath Foundation** only if the owner accepts that users will see
     "SignPath Foundation" as the publisher, and is willing to run the
     approval and policy-page process on every release.
3. **Do not buy EV.**
4. **Sign only when it is needed.** An unpackaged Noto runs unsigned. Signing is
   required for the sparse package (`StartupTask`, notifications, protocol
   activation) and is strongly advisable for any public release, because of
   Smart App Control. If the sparse package stays out of scope, signing is
   about reach, not function.
5. **Re-assess packaging only if the cost becomes a problem:** it is not.
   Even the dearest option (an IV certificate with a token) is a few hundred
   dollars a year, which does not change ADR-008.

## 9. What the owner must do and decide

| # | Owner action or decision | Why |
| - | ------------------------ | --- |
| 1 | **Decide the publisher identity:** an individual under a legal name, or an organisation (a registered company) | It decides which options exist and whose name appears on every prompt |
| 2 | **State the country of residence** | Artifact Signing for individuals is USA and Canada only |
| 3 | Decide whether a **publisher other than the owner's legal name** (SignPath Foundation) is acceptable | It is the only free route |
| 4 | **Identity documents:** a government photo ID with an address, a bank or utility statement if asked, a phone with Microsoft Authenticator (Verified ID and a face check) for Artifact Signing; a video call for some CAs. Do this personally; nothing here can be delegated | Validation cannot be expedited and has three attempts |
| 5 | **Payment:** a paid Azure subscription with a card (Artifact Signing), or a card for the CA. Nothing is bought without the owner | Free and trial Azure subscriptions are refused |
| 6 | Decide **when**: before v1.0, before a public pre-release, or only when the sparse package lands | Lead time is days, so no need to start early; the cost starts the day the account exists |
| 7 | Accept that **SmartScreen warns for weeks** after the first signed release | Reputation cannot be bought |
| 8 | Decide whether **winget and Scoop** are wanted at all in v0.x | They add hash-per-release upkeep and do not bypass Smart App Control |

#5 stays open until the owner decides items 1 to 3.

## 10. What the build must change (checklist, not implemented)

When the owner has chosen an option:

- [ ] Add `SHA256SUMS.txt` to the `release` job in `release.yml` (do this now; it
      helps unsigned releases too) and list it in the release notes.
- [ ] Put the unsigned-release text from section 6 in the release-notes template,
      and remove it for signed releases.
- [ ] Confirm the Velopack version that `New-Release.ps1` installs
      (`vpk --version`) supports `--azureTrustedSignFile`; otherwise use
      `--signParams` with signtool and the Artifact Signing dlib, or upgrade vpk.
- [ ] Azure route: create the subscription, the Artifact Signing account, the
      identity validation and a **Public Trust** certificate profile; create a
      GitHub Actions identity with federated credentials (OIDC) and give it the
      *Artifact Signing Certificate Profile Signer* role; store only the account
      name, profile name, endpoint and tenant/client IDs as repository variables.
      No secret is needed with OIDC.
- [ ] Certificate route: keep the key in a cloud HSM or token reachable from CI;
      store the credentials as GitHub environment secrets, scoped to a `release`
      environment with required reviewers.
- [ ] In `build.yml`, pass the signing arguments to `New-Release.ps1` only when
      the release job runs (never on pull-request builds, which have no secrets).
- [ ] Sign **all** shipped executables and DLLs, the installer and, later, the
      sparse package; sign nothing after signing (modifying a signed file breaks
      the signature).
- [ ] Add a verification step: `signtool verify /pa /v` (or
      `Get-AuthenticodeSignature`) on `Noto.exe` and `Noto.App-win-Setup.exe`,
      failing the build if either is unsigned when signing is on.
- [ ] Keep the draft-release gate: a human checks the signature and publishes.
- [ ] Keep one signing identity for the life of the project (changing it resets
      the publisher signal).
- [ ] Re-run the installer check (`Invoke-Install.ps1`) on a clean Windows 11
      machine with Smart App Control on, after the owner permits desktop testing.
- [ ] Update ADR-008 *Signing* with the chosen option and the date, update the
      README *Install* text, and put the renewal date (certificate expiry or
      identity-validation expiry) in the release checklist.

## 11. Open items

| Item | State |
| ---- | ----- |
| Azure Artifact Signing exact monthly price | **UNKNOWN from the pricing page** (figure not rendered); $9.99 per Microsoft Learn |
| Whether winget accepts an unsigned installer | **UNKNOWN**; test with a draft manifest |
| Whether Velopack 1.2.161 has `--azureTrustedSignFile` | **UNKNOWN**; the documentation says 1.3 and later for cross-platform signing |
| Whether SignPath's free tier signs MSIX | **UNKNOWN** (sparse package only) |
| The owner's country and legal form | **Owner input** |
