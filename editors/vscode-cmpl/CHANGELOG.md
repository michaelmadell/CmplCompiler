# Changelog

## 0.2.0

- Replaced the Red Hat YAML extension dependency with the dedicated, bundled
  `cmpl-language-server` (zero external dependencies, instant offline support).
- Registered `.cmpl` as its own first-class `cmpl` language with YAML
  highlighting, `# ` comment configuration, and a native monochrome `.cmpl`
  language icon (plus the optional **CMPL File Icons** theme).
- Added rich Markdown hover tooltips for all keys, enum values, built-in
  toolchains (`msvc`, `gcc`, `clang`), live `${VAR}` resolution, and resolved
  profile summary cards on `extends`, `depends_on`, and `name`.
- Added Go to Definition, Find References, Document Highlights, Document
  Symbols, context-aware completion (including live profile names and `${VAR}`),
  and inheritance-aware CMPL diagnostics.
- Added `cmpl.diagnostics.enable`, `cmpl.trace.server`, and the **CMPL: Restart
  Language Server** command.

## 0.1.0

Initial release.

- Associates `*.cmpl` files with the YAML language for syntax highlighting.
- Bundles the CMPL JSON schema and applies it via the `yamlValidation`
  contribution point, providing validation, autocomplete and hover docs with
  no configuration.
- Depends on the Red Hat YAML extension (installed automatically).
