# CmplPiler Improvement Suggestions

This document tracks identified architectural, functional, and developer experience improvements for CmplPiler.

---

## 1. Core Engine & Direct Compilation

- [x] **1.A: Flexible Source Matching (Multi-extension & Globs)**
  - *Current State*: Resolved. Added `sources` list to `CmplProfile` and `cmpl.schema.json`. Supports explicit files, relative paths, and globs (`*.cpp`, `*.c`, `**/*.cpp`) with automatic backwards-compatible fallback.
  - *Improvement*: Added `sources` list to `CmplProfile` and `cmpl.schema.json`. If omitted, default to `["*.cpp"]` for backwards compatibility. Support relative paths and globs.

- [x] **1.B: Quote Custom Compiler Paths**
  - *Current State*: Resolved. Compiler paths containing spaces are automatically enclosed in quotes in `CommandGenerator.GenerateDirectTask`.
  - *Improvement*: Ensure any compiler path with spaces or custom paths are properly quoted when constructing the command line.

- [x] **1.C: Profile-Level Environment Variables**
  - *Current State*: Resolved. `environment` map is now supported at profile level in `CmplProfile` and `cmpl.schema.json`, merging with and overriding project-level environment during variable expansion and process execution.
  - *Improvement*: Allow `environment` in `CmplProfile`. Merge/override project-level variables with profile-level variables during variable expansion and process execution.

- [x] **1.D: Response File (`@args.rsp`) Support for Direct Builds**
  - *Current State*: Resolved. Added `use_response_file` option to `CmplProfile` and `cmpl.schema.json`, plus auto-switching when direct toolchain arguments exceed 2,048 characters. `BuildRunner` writes the `.rsp` file prior to execution.
  - *Improvement*: Generate a compiler response file (`.rsp`) when arguments exceed command-line limits or by default during direct builds.

---

## 2. CLI & Build Lifecycle

- [x] **2.A: Preserve Process Exit Codes**
  - *Current State*: Resolved. `CliRunner` returns the actual exit code returned by `BuildRunner.RunAsync` instead of collapsing all non-zero exit codes to `1`.
  - *Improvement*: Forward the actual exit code from the underlying build process so CI pipelines can distinguish specific failure codes.

- [x] **2.B: Add a `--clean` Flag & Clean Hook**
  - *Current State*: Resolved. Added `--clean` CLI flag (including `--clean --dry-run` and `--all --clean`), `BuildRunner.CleanAsync`, root/base-directory deletion safeguards, and optional `clean` shell hook list in `CmplProfile` and `cmpl.schema.json`.
  - *Improvement*: Support `cmpl <file> --clean` to remove `output_dir` (or execute a `clean` task list if specified).

- [x] **2.C: Build Elapsed Timer**
  - *Current State*: Resolved. `CliRunner` tracks total duration with `Stopwatch` and renders formatted elapsed time inside build success and failure result banners.
  - *Improvement*: Track duration using `Stopwatch` and display formatted execution time in build result cards.

- [x] **2.D: Respect `NO_COLOR` / Non-TTY Environments**
  - *Current State*: Resolved. `CliRunner` suppresses ANSI escape sequences when `Console.IsOutputRedirected` is true or `NO_COLOR` is set, and initializes UTF-8 output encoding before printing `--help`.
  - *Improvement*: Check `Console.IsOutputRedirected` and `NO_COLOR` environment variable before emitting ANSI color/bold escape codes.

---

## 3. Graphical User Interface (GUI)

- [x] **3.A: Dry-Run Mode in GUI**
  - *Current State*: Resolved. Added a "Dry Run" button and `Build → Dry Run` (`Ctrl+Shift+B`) menu item that previews generated commands (including `depends_on` order) without executing them, alongside `Clean` and `Reload` (`F5`) actions.

- [x] **3.B: Elapsed Timer & Status Bar**
  - *Current State*: Resolved. Added a `StatusStrip` showing live operation state (`Idle`, `Building`, `Cleaning`, `Succeeded`, `Failed`, `Cancelled`) and a ticking `Stopwatch`-driven elapsed timer.

- [x] **3.C: Remember Recent Projects**
  - *Current State*: Resolved. Added `RecentProjectsStore` persisting up to 10 recent `.cmpl` files under `%LocalAppData%/CmplCompiler/recent-projects.json`, exposed in `File → Recent Projects` (plus drag-and-drop `.cmpl` loading).

- [x] **3.D: Output Auto-Scroll Control**
  - *Current State*: Resolved. Added a synchronized `Auto-scroll` checkbox and `View → Auto-Scroll Output` menu item that preserves scroll offset when disabled.

---

## 4. Testability & CI/CD

- [x] **4.A: Automated Unit & Integration Test Suite**
  - *Current State*: Resolved. Added `CmplPiler.Tests` (xUnit) covering `CmplParser`, `CommandGenerator`, `BuildRunner`, and `CliRunner`, executed in CI.
  - Introduce `CmplPiler.Tests` using xUnit to test parsing, validation invariants, variable expansion precedence, and task generation.

- [x] **4.B: Schema Drift Verification in CI**
  - *Current State*: Resolved. Added `Schema Sync` job in `.github/workflows/build.yml` checking both `editors/vscode-cmpl/schemas/cmpl.schema.json` and `editors/zed-cmpl/schemas/cmpl.schema.json` against root `cmpl.schema.json`.
  - Add a workflow check to ensure bundled editor schemas stay in sync with root `cmpl.schema.json`.

- [x] **4.C: Add macOS to CI Build Matrix**
  - *Current State*: Resolved. Added `macos-latest` alongside `ubuntu-latest` and `windows-latest` in `.github/workflows/build.yml`, with `paths-ignore` on `push` for doc/editor-only commits and PR Conventional Commit title checks in `.github/workflows/pr-checks.yml`.
  - Add `macos-latest` to `.github/workflows/build.yml` to verify cross-platform building on Apple Silicon.
