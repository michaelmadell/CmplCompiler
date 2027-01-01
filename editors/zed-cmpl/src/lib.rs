use std::env;
use std::fs;
use std::path::Path;
use zed_extension_api::{
    self as zed,
    serde_json::{self, Value},
    settings::LspSettings,
    LanguageServerId, Result,
};

const SERVER_FILE_NAME: &str = "cmpl-language-server.cjs";
const SERVER_BUNDLE: &str = include_str!("../server/server.cjs");

struct CmplExtension {
    server_script_path: Option<String>,
}

impl CmplExtension {
    fn is_windows() -> bool {
        matches!(zed::current_platform().0, zed::Os::Windows)
    }

    fn ensure_server_script(&mut self) -> Result<String> {
        if let Some(path) = &self.server_script_path {
            if fs::metadata(SERVER_FILE_NAME).is_ok_and(|stat| stat.is_file()) {
                return Ok(path.clone());
            }
        }

        let needs_write = match fs::read_to_string(SERVER_FILE_NAME) {
            Ok(existing) => existing != SERVER_BUNDLE,
            Err(_) => true,
        };
        if needs_write {
            fs::write(SERVER_FILE_NAME, SERVER_BUNDLE)
                .map_err(|err| format!("failed to write bundled cmpl-language-server: {err}"))?;
        }

        let host_path = work_dir_host_path(SERVER_FILE_NAME, Self::is_windows())?;
        self.server_script_path = Some(host_path.clone());
        Ok(host_path)
    }
}

impl zed::Extension for CmplExtension {
    fn new() -> Self {
        Self {
            server_script_path: None,
        }
    }

    fn language_server_command(
        &mut self,
        language_server_id: &LanguageServerId,
        worktree: &zed::Worktree,
    ) -> Result<zed::Command> {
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

        let server_path = self.ensure_server_script()?;
        Ok(zed::Command {
            command: zed::node_binary_path()?,
            args: vec![server_path, "--stdio".to_string()],
            env: Default::default(),
        })
    }

    fn language_server_initialization_options(
        &mut self,
        language_server_id: &LanguageServerId,
        worktree: &zed::Worktree,
    ) -> Result<Option<Value>> {
        let lsp_settings = LspSettings::for_worktree(language_server_id.as_ref(), worktree).ok();
        let init = lsp_settings
            .as_ref()
            .and_then(|s| s.initialization_options.clone())
            .or_else(|| lsp_settings.and_then(|s| s.settings));
        Ok(init)
    }

    fn language_server_workspace_configuration(
        &mut self,
        language_server_id: &LanguageServerId,
        worktree: &zed::Worktree,
    ) -> Result<Option<Value>> {
        let user_settings = LspSettings::for_worktree(language_server_id.as_ref(), worktree)
            .ok()
            .and_then(|lsp_settings| lsp_settings.settings);

        Ok(Some(build_workspace_configuration(user_settings)))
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

fn build_workspace_configuration(user_settings: Option<Value>) -> Value {
    let mut cmpl_settings = serde_json::json!({
        "diagnostics": {
            "enable": true
        }
    });

    if let Some(settings) = user_settings {
        merge_json(&mut cmpl_settings, settings);
    }

    serde_json::json!({ "cmpl": cmpl_settings })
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
        let path = Path::new(
            "/C:/Users/Alice/AppData/Local/Zed/extensions/work/cmpl/cmpl-language-server.cjs",
        );
        assert_eq!(
            normalize_host_path(path, true),
            "C:/Users/Alice/AppData/Local/Zed/extensions/work/cmpl/cmpl-language-server.cjs"
        );
    }

    #[test]
    fn preserves_unix_leading_slash() {
        let path = Path::new(
            "/Users/alice/Library/Application Support/Zed/work/cmpl/cmpl-language-server.cjs",
        );
        assert_eq!(
            normalize_host_path(path, false),
            "/Users/alice/Library/Application Support/Zed/work/cmpl/cmpl-language-server.cjs"
        );
    }

    #[test]
    fn merges_user_settings_under_cmpl_section() {
        let merged = build_workspace_configuration(Some(serde_json::json!({
            "diagnostics": {
                "enable": false
            }
        })));

        assert_eq!(
            merged["cmpl"]["diagnostics"]["enable"],
            serde_json::json!(false)
        );
    }

    #[test]
    fn bundles_non_empty_language_server_script() {
        assert!(!SERVER_BUNDLE.is_empty());
        assert!(SERVER_BUNDLE.contains("cmpl-language-server"));
    }
}
