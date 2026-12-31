# CMPL for Zed

Zero-config editor support for [`.cmpl`](https://github.com/michaelmadell/cmplcompiler)
build-orchestrator files in the [Zed](https://zed.dev) editor.

`.cmpl` files are declarative YAML validated against `cmpl.schema.json`. This
extension registers `.cmpl` as the **CMPL** language in Zed and launches
[`yaml-language-server`](https://github.com/redhat-developer/yaml-language-server)
pre-configured with the bundled official CMPL JSON schema. You get:

- **Syntax highlighting** — full YAML Tree-sitter highlighting, bracket
  matching, indentation, and symbol outline (reusing Zed's native YAML grammar).
- **Validation** — inline diagnostics for invalid `build_system`, `arch`, or
  `build_type` values, missing required fields (`project_name`, profile
  `name`/`build_system`/`source_dir`), and wrong value types.
- **Autocomplete** — suggestions for every key and enum value as you type.
- **Hover docs** — inline descriptions for each field straight from the schema.
- **File icon theme** — ships **CMPL Icons (Dark)** and **CMPL Icons (Light)**
  with dedicated `.cmpl` SVG file icons, selectable via
  `icon theme selector: toggle`.

No settings to configure — open any `.cmpl` file and it works out of the box.

## Installing locally (Dev Extension)

1. Install the Rust toolchain with the WebAssembly target:
   ```sh
   rustup target add wasm32-wasip2
   ```
2. Open Zed and run **Extensions: Install Dev Extension** from the Command
   Palette (`Ctrl+Shift+P` / `Cmd+Shift+P`).
3. Select the `editors/zed-cmpl` directory from this repository.

Zed compiles the extension to WebAssembly automatically and activates it on
`*.cmpl` files.

## Optional settings

You can pass additional `yaml-language-server` settings or point at a custom
`yaml-language-server` binary in your Zed `settings.json` under
`lsp.cmpl-language-server`:

```json
{
  "lsp": {
    "cmpl-language-server": {
      "settings": {
        "yaml": {
          "format": {
            "enable": true,
            "singleQuote": false
          }
        }
      }
    }
  }
}
```

Your settings are merged on top of the extension's defaults, keeping the
bundled CMPL schema active.

## Syncing the schema

The canonical schema lives at `cmpl.schema.json` in the repository root. After
updating it, resync the copy bundled into this extension:

```sh
node editors/zed-cmpl/scripts/sync-schema.mjs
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
