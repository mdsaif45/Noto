# The release page

Copy what is under the line, fill it in, and put it on the draft before publishing ([releasing.md](releasing.md), step 7;
[ADR-024](../decisions/ADR-024-release-process.md), R4). It is for the person who downloads Noto, not for the people who build it.

- **One sentence first:** what this version gives them. No list of features.
- **Highlights:** at most ten, grouped when there are more than four. What they can do now, not how it was built.
- Leave a part out when it has nothing to say. *Install or upgrade* and *Known issues* are always there.
- Issue numbers only under *Known issues*.
- The checksums are in `SHA256SUMS.txt` on the draft.

---

**One sentence.**

## Highlights

- **What it is**: what it does for you.

## Fixed

- What works now.

## Known issues

- What does not, and what to do instead (#0).

## Install or upgrade

Run `Noto.App-win-Setup.exe`, over an older version if you have one; your notes are kept. It needs 64-bit Windows 11 and no administrator rights. Noto is not code-signed, so Windows may show *Windows protected your PC*: choose **More info**, then **Run anyway**. A PC with Smart App Control turned on blocks it. Noto never uses the network, so it does not update itself.

The portable zip runs from any folder without installing.

<details>
<summary>Check your download (SHA-256)</summary>

| File | SHA-256 |
| --- | --- |
| `Noto.App-win-Setup.exe` | `` |
| `Noto-X.Y.Z-win-x64-portable.zip` | `` |

The other files are the installer's own package and index. You do not need them.

</details>

**Everything in this version:** [CHANGELOG, X.Y.Z](https://github.com/mdsaif45/Noto/blob/main/CHANGELOG.md) · [all code changes](https://github.com/mdsaif45/Noto/compare/vA.B.C...vX.Y.Z)
