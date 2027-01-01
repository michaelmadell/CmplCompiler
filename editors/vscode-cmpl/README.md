# CMPL Build Files

Zero-config editor support for [`.cmpl`](https://github.com/michaelmadell/cmplcompiler)
build-orchestrator files in Visual Studio Code — powered by the dedicated
**`cmpl-language-server`** (no third-party YAML extension required).

You get:

- **Syntax highlighting & native `.cmpl` icon** — registers `.cmpl` as the
  **CMPL** language with YAML highlighting, `# ` comment toggling, auto-closing
  brackets, and a crisp monochrome `.cmpl` language icon (plus the optional
  **CMPL File Icons** theme).
- **Rich Markdown hover tooltips** — structured docs with required/optional
  badges, valid values, defaults, `extends` inheritance rules, YAML examples,
  per-value tooltips for enums and toolchains (`msvc`, `gcc`, `clang`), **live
  `${VAR}` value resolution**, and **resolved profile summary cards** when
  hovering `extends`, `depends_on`, or `name`.
- **Navigation** — Go to Definition, Find References, Document Highlights, and
  Document Symbols/Outline across profile names (`name`, `extends`,
  `depends_on`) and environment variables (`environment` & `${VAR}`).
- **Context-aware autocomplete** — keys, enum values, built-in toolchains,
  dynamic profile names in `extends`/`depends_on`, and `${VAR}` tokens inside
  strings.
- **CMPL-aware diagnostics** — YAML syntax errors, inheritance-aware required
  fields, duplicate profile names, unknown/circular `extends` and `depends_on`,
  type mismatches, and unknown-key typo warnings.

No settings to configure — open any `.cmpl` file and it works out of the box.

## Settings & Commands

- `cmpl.diagnostics.enable` (default `true`): Toggle live validation diagnostics.
- `cmpl.trace.server` (default `"off"`): Trace LSP traffic in the Output panel.
- **CMPL: Restart Language Server** (`cmpl.restartServer`): Restart the server.

## Building from source

```sh
cd editors/cmpl-language-server
npm install && npm run verify

cd ../vscode-cmpl
npm install && npm run package
```

## License

MIT
