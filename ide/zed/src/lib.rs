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

#[derive(Debug, Clone, PartialEq, Eq)]
pub struct MsBuildDiagnostic {
    pub file: String,
    pub line: u32,
    pub column: u32,
    pub severity: String,
    pub code: String,
    pub message: String,
}

pub fn build_task_templates(project_path: &str, configuration: &str) -> Vec<serde_json::Value> {
    let entries: &[(&str, Option<&str>, &[&str])] = &[
        ("MSIX: Build MSIX", None, &[]),
        ("MSIX: Deploy", Some("Deploy"), &[]),
        ("MSIX: Register Layout", Some("RegisterMsixLayout"), &[]),
        ("MSIX: Install MSIX", Some("InstallMsix"), &[]),
        ("MSIX: Uninstall MSIX", Some("UninstallMsix"), &[]),
        ("MSIX: Launch Packaged App", Some("LaunchMsix"), &[]),
        (
            "MSIX: Build Multi-Arch Bundle",
            Some("BundleMsix"),
            &["-p:MsixBundleEnabled=true"],
        ),
        ("MSIX: Clean Layout", Some("Clean"), &[]),
    ];

    entries
        .iter()
        .map(|(label, target, extra)| {
            let mut args: Vec<String> = vec![
                "msbuild".to_string(),
                project_path.to_string(),
                "-nologo".to_string(),
                "-v:minimal".to_string(),
                format!("-p:Configuration={configuration}"),
            ];
            if let Some(t) = target {
                args.push(format!("-t:{t}"));
            }
            for flag in *extra {
                args.push((*flag).to_string());
            }
            serde_json::json!({
                "label": label,
                "command": "dotnet",
                "args": args
            })
        })
        .collect()
}

pub fn build_debug_configuration(
    project_path: &str,
    configuration: &str,
    process_name: &str,
) -> serde_json::Value {
    serde_json::json!({
        "label": format!("MSIX: Deploy Layout & Attach ({process_name})"),
        "adapter": "netcoredbg",
        "request": "attach",
        "build": {
            "command": "dotnet",
            "args": [
                "msbuild",
                project_path,
                "-nologo",
                "-t:Deploy;LaunchMsix",
                format!("-p:Configuration={configuration}"),
                "-p:MsixDeployOnBuild=true",
                "-p:MsixDeployMode=layout"
            ]
        },
        "processName": process_name
    })
}

pub fn parse_msbuild_diagnostic(line: &str) -> Option<MsBuildDiagnostic> {
    let trimmed = line.trim();
    let open_paren = trimmed.find('(')?;
    let close_paren = trimmed[open_paren + 1..].find("):")? + open_paren + 1;
    let file = trimmed[..open_paren].trim().to_string();
    if file.is_empty() {
        return None;
    }

    let coords = &trimmed[open_paren + 1..close_paren];
    let mut parts = coords.split(',');
    let line_num: u32 = parts.next()?.trim().parse().ok()?;
    let col_num: u32 = parts.next().and_then(|c| c.trim().parse().ok()).unwrap_or(1);

    let rest = trimmed[close_paren + 2..].trim();
    let (severity, after_sev) = if let Some(r) = rest.strip_prefix("error ") {
        ("error", r.trim())
    } else if let Some(r) = rest.strip_prefix("warning ") {
        ("warning", r.trim())
    } else {
        return None;
    };

    let colon = after_sev.find(':')?;
    let code = after_sev[..colon].trim().to_string();
    if code.is_empty() {
        return None;
    }

    let mut message = after_sev[colon + 1..].trim().to_string();
    if let Some(bracket_idx) = message.rfind(" [") {
        if message.ends_with(']') {
            message.truncate(bracket_idx);
        }
    }

    Some(MsBuildDiagnostic {
        file,
        line: line_num,
        column: col_num,
        severity: severity.to_string(),
        code,
        message,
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

    #[test]
    fn task_and_debug_templates_parse_and_cover_lifecycle_targets() {
        let tasks: serde_json::Value =
            serde_json::from_str(include_str!("../tasks.json")).expect("valid tasks.json");
        assert_eq!(tasks.as_array().expect("tasks array").len(), 8);

        let debug: serde_json::Value =
            serde_json::from_str(include_str!("../debug.json")).expect("valid debug.json");
        assert_eq!(debug.as_array().expect("debug array").len(), 1);

        let generated = build_task_templates("Demo.msbuildproj", "Release");
        assert_eq!(generated.len(), 8);
        assert!(generated[6]["args"]
            .as_array()
            .unwrap()
            .contains(&serde_json::json!("-p:MsixBundleEnabled=true")));

        let dbg = build_debug_configuration("Demo.msbuildproj", "Debug", "Demo.exe");
        assert_eq!(dbg["processName"], serde_json::json!("Demo.exe"));
    }

    #[test]
    fn parses_shmx_and_msbuild_diagnostics() {
        let diag = parse_msbuild_diagnostic(
            "  C:\\repo\\App\\AppxFragment.xml(3,5): error SHMX1009: Duplicate Application Id: 'App1' [C:\\repo\\Pkg.msbuildproj]",
        )
        .expect("parsed diagnostic");

        assert_eq!(diag.file, "C:\\repo\\App\\AppxFragment.xml");
        assert_eq!(diag.line, 3);
        assert_eq!(diag.column, 5);
        assert_eq!(diag.severity, "error");
        assert_eq!(diag.code, "SHMX1009");
        assert_eq!(diag.message, "Duplicate Application Id: 'App1'");
    }
}
