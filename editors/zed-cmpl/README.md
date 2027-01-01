# CMPL for Zed

Zero-config editor support for [`.cmpl`](https://github.com/michaelmadell/cmplcompiler)
build-orchestrator files in the [Zed](https://zed.dev) editor.

This extension registers `.cmpl` as the **CMPL** language (reusing Zed's native
YAML Tree-sitter grammar) and runs the dedicated, bundled
**`cmpl-language-server`** directly via Zed's managed Node runtime — no npm
downloads or external extensions required. You get:

- **Syntax highlighting & outline** — full YAML Tree-sitter highlighting,
  bracket matching, indentation, and symbol outline.
- **Rich Markdown hover tooltips** — structured docs with required/optional
  badges, valid values, defaults, `extends` inheritance rules, YAML examples,
  per-value tooltips for enums and toolchains (`msvc`, `gcc`, `clang`), **live
  `${VAR}` value resolution**, and **resolved profile summary cards** when
  hovering `extends`, `depends_on`, or `name`.
- **Navigation** — Go to Definition, Find References, and Document Highlights
  across profile names (`name`, `extends`, `depends_on`) and environment
  variables (`environment` & `${VAR}` tokens).
- **Context-aware autocomplete** — keys, enum values, built-in toolchains,
  dynamic profile names for `extends`/`depends_on`, and `${VAR}` completions.
- **CMPL-aware diagnostics** — YAML syntax errors, inheritance-aware required
  fields, duplicate profile names, unknown/circular `extends` and `depends_on`,
  type mismatches, and unknown-key typo warnings.
- **File icon theme** — ships **CMPL Icons (Dark)** and **CMPL Icons (Light)**
  with monochrome `.cmpl` SVG icons, selectable via
  `icon theme selector: toggle`.

## Installing locally (Dev Extension)

1. Install the Rust toolchain with the WebAssembly target:
   ```sh
   rustup target add wasm32-wasip2
   ```
2. Open Zed and run **Extensions: Install Dev Extension** from the Command
   Palette (`Ctrl+Shift+P` / `Cmd+Shift+P`).
3. Select the `editors/zed-cmpl` directory from this repository.

## Optional settings

Disable diagnostics or override the server binary in Zed's `settings.json`
under `lsp.cmpl-language-server`:

```json
{
  "lsp": {
    "cmpl-language-server": {
      "settings": {
        "diagnostics": {
          "enable": true
        }
      }
    }
  }
}
```

## Updating the bundled language server

The shared server lives in [`editors/cmpl-language-server/`](../cmpl-language-server/).
After editing it, rebuild and resync `server/server.cjs`:

```sh
cd editors/cmpl-language-server
npm run verify
```

## Publishing to the Zed Extension Registry

Because this extension lives in a subdirectory (`editors/zed-cmpl`), register it
in [`zed-industries/extensions`](https://github.com/zed-industries/extensions)
as a submodule with the `path` field in `extensions.toml`:

```toml
[cmpl]
submodule = "extensions/cmpl"
path = "editors/zed-cmpl"
version = "0.1.0"
```

## License

MIT
