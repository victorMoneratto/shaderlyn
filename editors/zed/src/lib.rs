use zed_extension_api::{
    self as zed, serde_json, settings::LspSettings, LanguageServerId, Result, Worktree,
};

const SERVER_ID: &str = "shaderlyn";
const BINARY_NAME: &str = "shaderlyn-lsp";
const DEFAULT_LOCALE: &str = "en";

struct ShaderlynExtension;

impl zed::Extension for ShaderlynExtension {
    fn new() -> Self {
        Self
    }

    fn language_server_command(
        &mut self,
        language_server_id: &LanguageServerId,
        worktree: &Worktree,
    ) -> Result<zed::Command> {
        let server_id = language_server_id.as_ref();
        let lsp_settings = LspSettings::for_worktree(server_id, worktree).ok();
        let binary = lsp_settings.and_then(|s| s.binary);

        let configured_path = binary.as_ref().and_then(|b| b.path.clone());
        let args = binary
            .as_ref()
            .and_then(|b| b.arguments.clone())
            .unwrap_or_default();
        let env = binary
            .and_then(|b| b.env)
            .map(|map| map.into_iter().collect())
            .unwrap_or_else(|| worktree.shell_env());

        let command = resolve_binary_path(configured_path, || worktree.which(BINARY_NAME))?;

        Ok(zed::Command { command, args, env })
    }

    fn language_server_initialization_options(
        &mut self,
        language_server_id: &LanguageServerId,
        worktree: &Worktree,
    ) -> Result<Option<serde_json::Value>> {
        let user_options = LspSettings::for_worktree(language_server_id.as_ref(), worktree)
            .ok()
            .and_then(|s| s.initialization_options);

        Ok(Some(merge_initialization_options(user_options)))
    }

    fn language_server_workspace_configuration(
        &mut self,
        language_server_id: &LanguageServerId,
        worktree: &Worktree,
    ) -> Result<Option<serde_json::Value>> {
        let settings = LspSettings::for_worktree(language_server_id.as_ref(), worktree)
            .ok()
            .and_then(|s| s.settings);

        Ok(settings)
    }
}

fn resolve_binary_path<F>(configured_path: Option<String>, find_on_path: F) -> Result<String>
where
    F: FnOnce() -> Option<String>,
{
    if let Some(path) = configured_path {
        if !path.trim().is_empty() {
            return Ok(path);
        }
    }

    find_on_path().ok_or_else(|| {
        format!(
            "{BINARY_NAME} was not found on PATH. Add {BINARY_NAME} to PATH or set lsp.{SERVER_ID}.binary.path in Zed settings.json."
        )
    })
}

fn merge_initialization_options(user_options: Option<serde_json::Value>) -> serde_json::Value {
    match user_options {
        Some(serde_json::Value::Object(mut map)) => {
            if !map.contains_key("locale") {
                map.insert(
                    "locale".to_string(),
                    serde_json::Value::String(DEFAULT_LOCALE.to_string()),
                );
            }
            serde_json::Value::Object(map)
        }
        Some(other) => other,
        None => serde_json::json!({
            "locale": DEFAULT_LOCALE,
        }),
    }
}

zed::register_extension!(ShaderlynExtension);

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn defaults_locale_to_english_when_no_options_configured() {
        let options = merge_initialization_options(None);
        assert_eq!(options, serde_json::json!({ "locale": "en" }));
    }

    #[test]
    fn injects_english_locale_when_object_omits_locale() {
        let options = merge_initialization_options(Some(serde_json::json!({
            "inactiveRegions": true
        })));
        assert_eq!(
            options,
            serde_json::json!({
                "inactiveRegions": true,
                "locale": "en"
            })
        );
    }

    #[test]
    fn preserves_explicit_user_locale() {
        let options = merge_initialization_options(Some(serde_json::json!({
            "locale": "ja"
        })));
        assert_eq!(options, serde_json::json!({ "locale": "ja" }));
    }

    #[test]
    fn prefers_configured_binary_path_over_path_lookup() {
        let resolved = resolve_binary_path(
            Some("C:\\tools\\shaderlyn-lsp.exe".to_string()),
            || Some("C:\\other\\shaderlyn-lsp.exe".to_string()),
        )
        .unwrap();
        assert_eq!(resolved, "C:\\tools\\shaderlyn-lsp.exe");
    }

    #[test]
    fn falls_back_to_path_when_configured_path_is_empty() {
        let resolved = resolve_binary_path(Some("   ".to_string()), || {
            Some("/usr/local/bin/shaderlyn-lsp".to_string())
        })
        .unwrap();
        assert_eq!(resolved, "/usr/local/bin/shaderlyn-lsp");
    }

    #[test]
    fn returns_actionable_error_when_binary_is_missing() {
        let err = resolve_binary_path(None, || None).unwrap_err();
        assert!(err.contains("shaderlyn-lsp"));
        assert!(err.contains("lsp.shaderlyn.binary.path"));
    }
}
