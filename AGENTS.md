# Noto — AGENTS.md

Windows-native, local-first contextual notes app (`Noto.sln`, .NET / Windows App SDK).

## Solution Map

- `src/Noto.Core/` — domain models and core abstractions
- `src/Noto.UseCases/` — application use cases
- `src/Noto.Infrastructure/` — storage and external integrations
- `src/Noto.Platform.Windows/` — Windows platform services
- `src/Noto.UI/` & `src/Noto.Windows/` — UI and Windows host
- `src/Noto.Setup/` — the installer's window, around Velopack's Setup (ADR-008)
- `tests/` — unit and integration test projects

## Ground Rules

- **Issues first:** GitHub Issues are source of truth; branch as `<type>/issue-<N>-<slug>` and link `Closes #N` in PRs.
- **Vertical slices:** Ship `data -> service -> UI -> tests` for one capability in small, single-concern PRs; no silent scope growth.
- **Code style:** Follow `.editorconfig`.
- **Verify:** Run `dotnet restore`, `dotnet build`, and `dotnet test` before reporting done.
- **Git:** Use Conventional Commits; never add `Co-Authored-By:` trailers.

## References

- [CONTRIBUTING.md](CONTRIBUTING.md) — full workflow, prerequisites, branch/PR rules.
- [docs/product/principles.md](docs/product/principles.md) — product scope and fit bar.
- `docs/architecture/` & `docs/decisions/` — architecture and ADRs.
