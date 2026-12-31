use std::env;
use std::fs;
use std::path::Path;
use zed_extension_api::{
    self as zed,
    serde_json::{self, Value},
    settings::LspSettings,
    LanguageServerId, Result,
};

const PACKAGE_NAME: &str = "yaml-language-server";
const SERVER_SCRIPT_REL_PATH: &str = "node_modules/yaml-language-server/bin/yaml-language-server";
const SCHEMA_FILE_NAME: &str = "cmpl.schema.json";
const CMPL_SCHEMA_JSON: &str = include_str!("../schemas/cmpl.schema.json");

struct CmplExtension {
    did_find_server: bool,
    schema_uri: Option<String>,
}

impl CmplExtension {
    fn server_exists(&self) -> bool {
        fs::metadata(SERVER_SCRIPT_REL_PATH).is_ok_and(|stat| stat.is_file())
    }

    fn is_windows() -> bool {
        matches!(zed::current_platform().0, zed::Os::Windows)
    }

    fn ensure_server_script(&mut self, language_server_id: &LanguageServerId) -> Result<String> {
        let server_exists = self.server_exists();
        if self.did_find_server && server_exists {
            return work_dir_host_path(SERVER_SCRIPT_REL_PATH, Self::is_windows());
        }

        zed::set_language_server_installation_status(
            language_server_id,
            &zed::LanguageServerInstallationStatus::CheckingForUpdate,
        );

        match zed::npm_package_latest_version(PACKAGE_NAME) {
            Ok(version) => {
                let installed_version = zed::npm_package_installed_version(PACKAGE_NAME)?;
                if !server_exists || installed_version.as_deref() != Some(version.as_str()) {
                    zed::set_language_server_installation_status(
                        language_server_id,
                        &zed::LanguageServerInstallationStatus::Downloading,
                    );
                    if let Err(err) = zed::npm_install_package(PACKAGE_NAME, &version) {
                        if !self.server_exists() {
                            return Err(err);
                        }
                    }
                }
            }
            Err(err) => {
                if !server_exists {
                    return Err(err);
                }
            }
        }

        if !self.server_exists() {
            return Err(format!(
                "installed npm package '{PACKAGE_NAME}' did not contain '{SERVER_SCRIPT_REL_PATH}'"
            ));
        }

        self.did_find_server = true;
        work_dir_host_path(SERVER_SCRIPT_REL_PATH, Self::is_windows())
    }

    fn ensure_schema_uri(&mut self) -> Result<String> {
        if let Some(uri) = &self.schema_uri {
            if fs::metadata(SCHEMA_FILE_NAME).is_ok_and(|stat| stat.is_file()) {
                return Ok(uri.clone());
            }
        }

        let needs_write = match fs::read_to_string(SCHEMA_FILE_NAME) {
            Ok(existing) => existing != CMPL_SCHEMA_JSON,
            Err(_) => true,
        };
        if needs_write {
            fs::write(SCHEMA_FILE_NAME, CMPL_SCHEMA_JSON)
                .map_err(|err| format!("failed to write bundled CMPL schema: {err}"))?;
        }

        let host_path = work_dir_host_path(SCHEMA_FILE_NAME, Self::is_windows())?;
        let uri = host_path_to_file_uri(&host_path, Self::is_windows());
        self.schema_uri = Some(uri.clone());
        Ok(uri)
    }
}

impl zed::Extension for CmplExtension {
    fn new() -> Self {
        Self {
            did_find_server: false,
            schema_uri: None,
        }
    }

    fn language_server_command(
        &mut self,
        language_server_id: &LanguageServerId,
        worktree: &zed::Worktree,
    ) -> Result<zed::Command> {
        // Ensure the bundled schema is materialized on disk before the LSP asks for config.
        let _ = self.ensure_schema_uri();

        let binary_settings = LspSettings::for_worktree(language_server_id.as_ref(), worktree)
            .ok()
            .and_then(|lsp_settings| lsp_settings.binary);

        if let Some(binary) = binary_settings {
            if let Some(path) = binary.path {
                return Ok(zed::Command {
                    command: path,
                    args: binary
                        .arguments
                        .unwrap_or_else(|| vec!["--stdio".to_string()]),
                    env: binary
                        .env
                        .map(|env| env.into_iter().collect())
                        .unwrap_or_default(),
                });
            }
        }

        let server_path = self.ensure_server_script(language_server_id)?;
        Ok(zed::Command {
            command: zed::node_binary_path()?,
            args: vec![server_path, "--stdio".to_string()],
            env: Default::default(),
        })
    }

    fn language_server_workspace_configuration(
        &mut self,
        language_server_id: &LanguageServerId,
        worktree: &zed::Worktree,
    ) -> Result<Option<Value>> {
        let schema_uri = self.ensure_schema_uri()?;
        let user_settings = LspSettings::for_worktree(language_server_id.as_ref(), worktree)
            .ok()
            .and_then(|lsp_settings| lsp_settings.settings);

        Ok(Some(build_workspace_configuration(
            &schema_uri,
            user_settings,
        )))
    }
}

fn work_dir_host_path(relative_path: &str, is_windows: bool) -> Result<String> {
    let current_dir = env::current_dir()
        .map_err(|err| format!("failed to resolve extension directory: {err}"))?;
    Ok(normalize_host_path(
        &current_dir.join(relative_path),
        is_windows,
    ))
}

fn normalize_host_path(path: &Path, is_windows: bool) -> String {
    let raw = path.to_string_lossy().replace('\\', "/");
    if is_windows {
        // Zed's WASI runtime on Windows can prepend a leading '/' before drive letters
        // (e.g., "/C:/Users/..."). Strip it so Node.js receives a valid Windows path.
        if let Some(rest) = raw.strip_prefix('/') {
            let bytes = rest.as_bytes();
            if bytes.len() >= 2 && bytes[0].is_ascii_alphabetic() && bytes[1] == b':' {
                return rest.to_string();
            }
        }
    }
    raw
}

fn host_path_to_file_uri(host_path: &str, is_windows: bool) -> String {
    let normalized = host_path.replace('\\', "/");
    let encoded = percent_encode_path(&normalized);
    if is_windows {
        let trimmed = encoded.trim_start_matches('/');
        format!("file:///{trimmed}")
    } else if encoded.starts_with('/') {
        format!("file://{encoded}")
    } else {
        format!("file:///{encoded}")
    }
}

fn percent_encode_path(path: &str) -> String {
    let mut out = String::with_capacity(path.len());
    for byte in path.bytes() {
        match byte {
            b'A'..=b'Z' | b'a'..=b'z' | b'0'..=b'9' | b'-' | b'_' | b'.' | b'~' | b'/' | b':' => {
                out.push(byte as char)
            }
            _ => {
                out.push('%');
                out.push(hex_upper(byte >> 4));
                out.push(hex_upper(byte & 0x0f));
            }
        }
    }
    out
}

fn hex_upper(nibble: u8) -> char {
    match nibble {
        0..=9 => (b'0' + nibble) as char,
        10..=15 => (b'A' + (nibble - 10)) as char,
        _ => unreachable!(),
    }
}

fn build_workspace_configuration(schema_uri: &str, user_settings: Option<Value>) -> Value {
    let mut config = serde_json::json!({
        "yaml": {
            "validate": true,
            "hover": true,
            "completion": true,
            "schemaStore": {
                "enable": false,
                "url": ""
            },
            "schemas": {
                schema_uri: ["*.cmpl", "**/*.cmpl"]
            }
        }
    });

    if let Some(settings) = user_settings {
        merge_json(&mut config, settings);
    }

    config
}

fn merge_json(target: &mut Value, overlay: Value) {
    match (target, overlay) {
        (Value::Object(target_map), Value::Object(overlay_map)) => {
            for (key, value) in overlay_map {
                match target_map.get_mut(&key) {
                    Some(existing) => merge_json(existing, value),
                    None => {
                        target_map.insert(key, value);
                    }
                }
            }
        }
        (target_slot, overlay_value) => {
            *target_slot = overlay_value;
        }
    }
}

zed::register_extension!(CmplExtension);

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn normalizes_windows_wasi_leading_slash() {
        let path =
            Path::new("/C:/Users/Alice/AppData/Local/Zed/extensions/work/cmpl/cmpl.schema.json");
        assert_eq!(
            normalize_host_path(path, true),
            "C:/Users/Alice/AppData/Local/Zed/extensions/work/cmpl/cmpl.schema.json"
        );
    }

    #[test]
    fn preserves_unix_leading_slash() {
        let path =
            Path::new("/Users/alice/Library/Application Support/Zed/work/cmpl/cmpl.schema.json");
        assert_eq!(
            normalize_host_path(path, false),
            "/Users/alice/Library/Application Support/Zed/work/cmpl/cmpl.schema.json"
        );
    }

    #[test]
    fn formats_windows_and_unix_file_uris_with_spaces() {
        assert_eq!(
            host_path_to_file_uri("C:/Users/Jane Doe/Zed/cmpl.schema.json", true),
            "file:///C:/Users/Jane%20Doe/Zed/cmpl.schema.json"
        );
        assert_eq!(
            host_path_to_file_uri(
                "/Users/jane/Application Support/Zed/cmpl.schema.json",
                false
            ),
            "file:///Users/jane/Application%20Support/Zed/cmpl.schema.json"
        );
    }

    #[test]
    fn merges_user_settings_while_keeping_cmpl_schema() {
        let merged = build_workspace_configuration(
            "file:///tmp/cmpl.schema.json",
            Some(serde_json::json!({
                "yaml": {
                    "format": {
                        "enable": true,
                        "singleQuote": true
                    }
                }
            })),
        );

        assert_eq!(
            merged["yaml"]["schemas"]["file:///tmp/cmpl.schema.json"],
            serde_json::json!(["*.cmpl", "**/*.cmpl"])
        );
        assert_eq!(
            merged["yaml"]["format"]["singleQuote"],
            serde_json::json!(true)
        );
        assert_eq!(merged["yaml"]["validate"], serde_json::json!(true));
    }
}
