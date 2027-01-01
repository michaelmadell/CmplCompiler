# Contributing & Git Workflow

This guide covers branching, commit conventions, local verification, and
pull-request checks for **CmplCompiler**.

## Branching strategy

Keep `master` always releasable. Create a short-lived branch from `master` for
every change, named `<type>/<short-slug>`:

- `feat/<topic>` — new features (e.g. `feat/profile-inheritance`)
- `fix/<topic>` — bug fixes (e.g. `fix/vswhere-build-tools`)
- `test/<topic>` — test additions or improvements
- `docs/<topic>` — documentation updates
- `chore/<topic>` — maintenance, dependencies, tooling
- `ci/<topic>` — GitHub Actions or release pipeline updates

```sh
git checkout master
git pull --ff-only
git checkout -b fix/my-change
```

Delete branches after their Pull Request is merged.

## Commit messages (Conventional Commits)

Use [Conventional Commits](https://www.conventionalcommits.org/) for both
commits and Pull Request titles:

```
<type>[optional (scope)]: <short imperative description>
```

Allowed types:

| Type | When to use |
| --- | --- |
| `feat` | New user-facing feature |
| `fix` | Bug fix |
| `test` | Adding or fixing automated tests |
| `docs` | Documentation only (`README.md`, `CONTRIBUTING.md`, etc.) |
| `chore` | Repo maintenance, dependencies, formatting |
| `ci` | GitHub Actions workflows or build scripts |
| `refactor` | Code restructuring with no behavior change |
| `perf` | Performance improvement |
| `build` | Build system, packaging, or installer changes |

Examples:

- `fix(runner): drain stdout and stderr before returning exit code`
- `feat(cli): preserve child process exit codes and respect NO_COLOR`
- `test(parser): add unit tests for schema validation and variable precedence`
- `ci: add macOS matrix, xUnit tests, and schema sync checks`
- `docs: add CONTRIBUTING.md and PR template`

## Local verification before opening a PR

```sh
# Build and run unit/integration tests
dotnet test CmplPiler.slnx --configuration Release

# If cmpl.schema.json changed, resync editor extension schemas
node editors/vscode-cmpl/scripts/sync-schema.mjs
node editors/zed-cmpl/scripts/sync-schema.mjs
```

If you changed `editors/zed-cmpl/`:

```sh
cd editors/zed-cmpl
cargo fmt --check
cargo test
cargo clippy --target wasm32-wasip2 --all-targets -- -D warnings
cargo build --release --target wasm32-wasip2
```

## Protecting `master` on GitHub (Recommended Ruleset)

To ensure PRs cannot be merged until tests and PR title checks pass, configure a
Branch Ruleset in GitHub under **Settings → Rules → Rulesets → New branch
ruleset**:

1. **Target branch:** Default branch (`master`).
2. Enable **Restrict deletions** and **Block force pushes**.
3. Enable **Require a pull request before merging** (for solo repos, set
   *Required approvals* to `0` so you can merge your own PRs once CI is green).
4. Enable **Require status checks to pass** and add:
   - `Conventional PR Title`
   - `Schema Sync`
   - `Build & Test (ubuntu-latest)`
   - `Build & Test (windows-latest)`
   - `Build & Test (macos-latest)`
5. Under **Settings → General → Pull Requests**, enable **Allow squash
   merging** with default commit message set to **Pull request title** (so every
   merged PR lands on `master` as a clean Conventional Commit).

## Cutting a release

Releases are automated by [`.github/workflows/release.yml`](.github/workflows/release.yml)
and driven directly by SemVer git tags (`vX.Y.Z` or pre-releases like
`vX.Y.Z-rc.1`):

```sh
git checkout master
git pull --ff-only
git tag -a v1.1.0 -m "v1.1.0"
git push origin v1.1.0
```

Pushing a `v*` tag automatically:

1. Runs the full xUnit test suite and editor schema-sync verification.
2. Injects the tag version into `dotnet publish` and Inno Setup (`ISCC.exe`)
   so binaries, `cmpl --version`, and the Windows installer all match the tag.
3. Publishes a GitHub Release with auto-generated release notes,
   `SHA256SUMS.txt`, and deliverables for:
   - Windows x64 (`cmpl-<ver>-win-x64.zip` + `CmplCompiler-<ver>-x64-Setup.exe`)
   - Linux x64 & arm64 (`cmpl-<ver>-linux-{x64,arm64}.tar.gz`)
   - macOS Apple Silicon & Intel (`cmpl-<ver>-macos-{arm64,x64}.tar.gz`)
   - Editor extensions (`cmpl-language-<ver>.vsix` for VS Code & `cmpl-zed-extension-<ver>.tar.gz` for Zed)

You can also test the full packaging pipeline without publishing a release via
**Actions → Release → Run workflow** (`workflow_dispatch`).

## Publishing editor extensions to marketplaces

### Visual Studio Marketplace & Open VSX (VS Code)

Visual Studio Marketplace publishing uses **OIDC Trusted Publishing** (no
`VSCE_PAT` secret required). Configure a Trusted Publishing policy in the
Visual Studio Marketplace Publisher Management portal pointing at:

- **Repository owner:** `michaelmadell`
- **Repository:** `CmplCompiler`
- **Workflow:** `vscode-extension.yml`
- **Environment:** *(leave empty)*

Optionally add `OVSX_PAT` under **Settings → Secrets and variables → Actions**
to also publish to Open VSX, then push a `vscode-ext-v*` tag matching
`editors/vscode-cmpl/package.json`:

```sh
git tag -a vscode-ext-v0.2.0 -m "vscode-ext-v0.2.0"
git push origin vscode-ext-v0.2.0
```

[`.github/workflows/vscode-extension.yml`](.github/workflows/vscode-extension.yml)
verifies `cmpl-language-server`, packages the `.vsix` in an isolated build job,
and publishes it via `vsce publish --oidc --packagePath` (plus Open VSX if
`OVSX_PAT` is set).

### Zed Extension Registry

Fork and clone [`zed-industries/extensions`](https://github.com/zed-industries/extensions),
then add this repository as a submodule pointing at `editors/zed-cmpl`:

```sh
git submodule add https://github.com/michaelmadell/cmplcompiler.git extensions/cmpl
```

Add the entry to `extensions.toml` (matching `editors/zed-cmpl/extension.toml`):

```toml
[cmpl]
submodule = "extensions/cmpl"
path = "editors/zed-cmpl"
version = "0.1.0"
```

Run `pnpm sort-extensions`, commit, and open a PR against
`zed-industries/extensions`.
