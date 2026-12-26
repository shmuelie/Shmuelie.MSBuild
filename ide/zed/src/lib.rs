use zed_extension_api::{self as zed, serde_json, Result};

pub const DEFAULT_SCHEMA_BASE_URI: &str =
    "https://shmuelie.github.io/Shmuelie.MSBuild/schemas";

struct MsixPackagingExtension;

impl zed::Extension for MsixPackagingExtension {
    fn new() -> Self {
        Self
    }

    fn language_server_command(
        &mut self,
        _language_server_id: &zed::LanguageServerId,
        worktree: &zed::Worktree,
    ) -> Result<zed::Command> {
        let binary = worktree
            .which("lemminx")
            .or_else(|| worktree.which("lemminx-win32"))
            .or_else(|| worktree.which("lemminx-linux"))
            .or_else(|| worktree.which("lemminx-osx"))
            .ok_or_else(|| {
                "LemMinX language server ('lemminx') was not found on PATH. Install LemMinX to enable MSIX XML IntelliSense.".to_string()
            })?;

        Ok(zed::Command {
            command: binary,
            args: Vec::new(),
            env: worktree.shell_env(),
        })
    }

    fn language_server_workspace_configuration(
        &mut self,
        _language_server_id: &zed::LanguageServerId,
        worktree: &zed::Worktree,
    ) -> Result<Option<serde_json::Value>> {
        let base_uri = resolve_schema_base_uri(worktree.root_path().as_str());
        Ok(Some(build_lemminx_workspace_config(&base_uri)))
    }
}

zed::register_extension!(MsixPackagingExtension);

pub fn resolve_schema_base_uri(worktree_root: &str) -> String {
    let normalized = worktree_root.trim_end_matches(['/', '\\']);
    if normalized.ends_with("Shmuelie.MSBuild")
        || normalized.contains("Shmuelie.MSBuild/")
        || normalized.contains("Shmuelie.MSBuild\\")
    {
        let sep = if normalized.contains('\\') { '\\' } else { '/' };
        return format!(
            "{normalized}{sep}src{sep}Shmuelie.MSBuild.MsixPackaging{sep}schemas"
        );
    }
    DEFAULT_SCHEMA_BASE_URI.to_string()
}

pub fn join_schema_ref(base_uri: &str, file_name: &str) -> String {
    if base_uri.starts_with("http://") || base_uri.starts_with("https://") {
        format!("{}/{}", base_uri.trim_end_matches('/'), file_name)
    } else {
        let sep = if base_uri.contains('\\') { '\\' } else { '/' };
        format!("{}{}{}", base_uri.trim_end_matches(['/', '\\']), sep, file_name)
    }
}

pub fn build_file_associations(schema_base_uri: &str) -> Vec<serde_json::Value> {
    vec![
        serde_json::json!({
            "pattern": "**/AppxFragment.xml",
            "systemId": join_schema_ref(schema_base_uri, "AppxFragment.xsd")
        }),
        serde_json::json!({
            "pattern": "**/*.appxfragment.xml",
            "systemId": join_schema_ref(schema_base_uri, "AppxFragment.xsd")
        }),
        serde_json::json!({
            "pattern": "**/Package.base.appxmanifest",
            "systemId": join_schema_ref(schema_base_uri, "PackageBaseAppxManifest.xsd")
        }),
        serde_json::json!({
            "pattern": "**/*.base.appxmanifest",
            "systemId": join_schema_ref(schema_base_uri, "PackageBaseAppxManifest.xsd")
        }),
        serde_json::json!({
            "pattern": "**/*.msbuildproj",
            "systemId": join_schema_ref(schema_base_uri, "MsixPackaging.Project.xsd")
        }),
    ]
}

pub fn build_lemminx_workspace_config(schema_base_uri: &str) -> serde_json::Value {
    serde_json::json!({
        "xml": {
            "catalogs": [
                join_schema_ref(schema_base_uri, "catalog.xml")
            ],
            "fileAssociations": build_file_associations(schema_base_uri),
            "validation": {
                "enabled": true,
                "schema": {
                    "enabled": "always"
                }
            }
        }
    })
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn builds_all_msix_file_associations() {
        let associations = build_file_associations(DEFAULT_SCHEMA_BASE_URI);
        assert_eq!(associations.len(), 5);
        assert_eq!(
            associations[0]["pattern"],
            serde_json::json!("**/AppxFragment.xml")
        );
        assert_eq!(
            associations[0]["systemId"],
            serde_json::json!("https://shmuelie.github.io/Shmuelie.MSBuild/schemas/AppxFragment.xsd")
        );
        assert_eq!(
            associations[4]["pattern"],
            serde_json::json!("**/*.msbuildproj")
        );
        assert_eq!(
            associations[4]["systemId"],
            serde_json::json!("https://shmuelie.github.io/Shmuelie.MSBuild/schemas/MsixPackaging.Project.xsd")
        );
    }

    #[test]
    fn workspace_config_includes_catalog_and_validation() {
        let config = build_lemminx_workspace_config(DEFAULT_SCHEMA_BASE_URI);
        assert_eq!(
            config["xml"]["catalogs"][0],
            serde_json::json!("https://shmuelie.github.io/Shmuelie.MSBuild/schemas/catalog.xml")
        );
        assert_eq!(config["xml"]["validation"]["enabled"], serde_json::json!(true));
    }

    #[test]
    fn snippets_json_is_valid_and_contains_core_prefixes() {
        let raw = include_str!("../snippets/xml.json");
        let parsed: serde_json::Value = serde_json::from_str(raw).expect("valid snippets JSON");
        let obj = parsed.as_object().expect("top-level JSON object");
        let prefixes: Vec<&str> = obj
            .values()
            .filter_map(|v| v.get("prefix").and_then(|p| p.as_str()))
            .collect();

        for required in [
            "msixproj",
            "msixmanifest",
            "appxfrag",
            "appxfrag-structured",
            "msixref",
            "msixcontent",
        ] {
            assert!(
                prefixes.contains(&required),
                "Missing expected snippet prefix: {required}"
            );
        }
    }
}
