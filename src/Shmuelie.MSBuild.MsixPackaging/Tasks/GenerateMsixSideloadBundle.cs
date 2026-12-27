// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using System.Net;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using MSBuildTask = Microsoft.Build.Utilities.Task;

namespace Shmuelie.MSBuild.MsixPackaging.Tasks;

/// <summary>
/// Produces a self-contained sideload distribution directory containing the
/// signed package/bundle, exported public <c>.cer</c> certificate, staged
/// <c>Dependencies\</c> folder, PowerShell <c>Install.ps1</c>, and optional
/// <c>index.html</c> web install page.
/// </summary>
public sealed class GenerateMsixSideloadBundle : MSBuildTask
{
    private const string AppxNamespace = "http://schemas.microsoft.com/appx/manifest/foundation/windows10";

    /// <summary>
    /// Gets or sets the primary <c>.msix</c> or <c>.msixbundle</c> package path to include.
    /// </summary>
    public string? PackagePath { get; set; }

    /// <summary>
    /// Gets or sets the merged <c>AppxManifest.xml</c> used to read display metadata for <c>index.html</c> and <c>Install.ps1</c>.
    /// </summary>
    [Required]
    public string ManifestPath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the destination sideload bundle directory.
    /// </summary>
    [Required]
    public string OutputDirectory { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the optional exported public <c>.cer</c> certificate path.
    /// </summary>
    public string? CertificatePath { get; set; }

    /// <summary>
    /// Gets or sets the optional <c>Dependencies\</c> directory containing framework packages.
    /// </summary>
    public string? DependenciesDir { get; set; }

    /// <summary>
    /// Gets or sets the optional <c>.appinstaller</c> file path to include.
    /// </summary>
    public string? AppInstallerPath { get; set; }

    /// <summary>
    /// Gets or sets the hosted <c>.appinstaller</c> URL used for the <c>ms-appinstaller:?source=...</c> link in <c>index.html</c>.
    /// </summary>
    public string? AppInstallerUri { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to emit <c>Install.ps1</c> (default <see langword="true"/>).
    /// </summary>
    public bool GenerateInstallScript { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether to emit <c>index.html</c> (default <see langword="true"/> when <see cref="AppInstallerUri"/> is set).
    /// </summary>
    public bool GenerateIndexHtml { get; set; } = true;

    /// <summary>
    /// Gets the files written to <see cref="OutputDirectory"/>.
    /// </summary>
    [Output]
    public ITaskItem[] GeneratedFiles { get; private set; } = [];

    /// <summary>
    /// Gets the display name read from the manifest.
    /// </summary>
    [Output]
    public string DisplayName { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the publisher display name read from the manifest.
    /// </summary>
    [Output]
    public string PublisherDisplayName { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the package version read from the manifest.
    /// </summary>
    [Output]
    public string Version { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the package architecture read from the manifest.
    /// </summary>
    [Output]
    public string Architecture { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the minimum required Windows version read from <c>TargetDeviceFamily/@MinVersion</c>.
    /// </summary>
    [Output]
    public string RequiredOsVersion { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the relative logo path read from <c>Properties/Logo</c>.
    /// </summary>
    [Output]
    public string LogoPath { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the filename of the copied package, if present.
    /// </summary>
    [Output]
    public string CopiedPackageFileName { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the filename of the copied public certificate, if present.
    /// </summary>
    [Output]
    public string CopiedCertificateFileName { get; private set; } = string.Empty;

    /// <inheritdoc />
    public override bool Execute()
    {
        if (!File.Exists(ManifestPath))
        {
            Log.LogError("Manifest not found: '{0}'.", ManifestPath);
            return false;
        }

        ReadManifestSummary(
            ManifestPath,
            out string identityName,
            out string version,
            out string displayName,
            out string publisherDisplayName,
            out string architecture,
            out string requiredOs,
            out string logoPath);

        DisplayName = displayName;
        PublisherDisplayName = publisherDisplayName;
        Version = version;
        Architecture = architecture;
        RequiredOsVersion = requiredOs;
        LogoPath = logoPath;

        Directory.CreateDirectory(OutputDirectory);

        List<ITaskItem> written = new List<ITaskItem>();
        string? copiedPackageName = null;
        string? copiedCertName = null;

        if (!string.IsNullOrWhiteSpace(PackagePath) && File.Exists(PackagePath))
        {
            copiedPackageName = Path.GetFileName(PackagePath)!;
            CopiedPackageFileName = copiedPackageName;
            string destPkg = Path.Combine(OutputDirectory, copiedPackageName);
            File.Copy(PackagePath!, destPkg, overwrite: true);
            written.Add(new TaskItem(destPkg));
        }

        if (!string.IsNullOrWhiteSpace(CertificatePath) && File.Exists(CertificatePath))
        {
            copiedCertName = Path.GetFileName(CertificatePath)!;
            CopiedCertificateFileName = copiedCertName;
            string destCer = Path.Combine(OutputDirectory, copiedCertName);
            File.Copy(CertificatePath!, destCer, overwrite: true);
            written.Add(new TaskItem(destCer));
        }

        if (!string.IsNullOrWhiteSpace(AppInstallerPath) && File.Exists(AppInstallerPath))
        {
            string destAppInst = Path.Combine(OutputDirectory, Path.GetFileName(AppInstallerPath)!);
            File.Copy(AppInstallerPath!, destAppInst, overwrite: true);
            written.Add(new TaskItem(destAppInst));
        }

        if (!string.IsNullOrWhiteSpace(DependenciesDir) && Directory.Exists(DependenciesDir))
        {
            string destDepsRoot = Path.Combine(OutputDirectory, "Dependencies");
            foreach (string srcFile in Directory.EnumerateFiles(DependenciesDir!, "*", SearchOption.AllDirectories))
            {
                string rel = srcFile.Substring(DependenciesDir!.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Length)
                    .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string dstFile = Path.Combine(destDepsRoot, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(dstFile)!);
                File.Copy(srcFile, dstFile, overwrite: true);
                written.Add(new TaskItem(dstFile));
            }
        }

        if (GenerateInstallScript)
        {
            string scriptPath = Path.Combine(OutputDirectory, "Install.ps1");
            File.WriteAllText(scriptPath, BuildInstallScript(copiedPackageName ?? $"{identityName}.msix", copiedCertName), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            written.Add(new TaskItem(scriptPath));
        }

        if (GenerateIndexHtml && !string.IsNullOrWhiteSpace(AppInstallerUri))
        {
            string htmlPath = Path.Combine(OutputDirectory, "index.html");
            File.WriteAllText(
                htmlPath,
                BuildIndexHtml(displayName, publisherDisplayName, version, AppInstallerUri!.Trim(), copiedPackageName, copiedCertName),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            written.Add(new TaskItem(htmlPath));
        }

        GeneratedFiles = written.ToArray();
        Log.LogMessage(MessageImportance.High, "  Generated sideload bundle ({0} file(s)): {1}", written.Count, OutputDirectory);
        return true;
    }

    internal static string BuildInstallScript(string packageFileName, string? certificateFileName)
    {
        string certLine = string.IsNullOrEmpty(certificateFileName)
            ? "# No public certificate file was bundled."
            : $$"""
              $certFile = Join-Path $PSScriptRoot '{{certificateFileName}}'
              if ($InstallCertificate -and (Test-Path -LiteralPath $certFile)) {
                  Write-Host "Importing signing certificate into LocalMachine\TrustedPeople..."
                  Import-Certificate -FilePath $certFile -CertStoreLocation 'Cert:\LocalMachine\TrustedPeople' | Out-Null
              }
              """;

        return $$"""
            <#
            .SYNOPSIS
                Installs {{packageFileName}} and any staged architecture-matched MSIX dependencies.
            #>
            [CmdletBinding()]
            param(
                [switch]$InstallCertificate,
                [switch]$ForceApplicationShutdown
            )

            $ErrorActionPreference = 'Stop'

            {{certLine}}

            $packagePath = Join-Path $PSScriptRoot '{{packageFileName}}'
            if (-not (Test-Path -LiteralPath $packagePath)) {
                throw "Package file not found: $packagePath"
            }

            $arch = switch ($env:PROCESSOR_ARCHITECTURE.ToLowerInvariant()) {
                'amd64' { 'x64' }
                'arm64' { 'arm64' }
                default { 'x86' }
            }

            $deps = @()
            $depsArchDir = Join-Path $PSScriptRoot 'Dependencies' $arch
            if (Test-Path -LiteralPath $depsArchDir) {
                $deps += Get-ChildItem -LiteralPath $depsArchDir -File |
                    Where-Object { $_.Extension -in '.msix', '.appx' } |
                    Select-Object -ExpandProperty FullName
            }

            $params = @{ Path = $packagePath }
            if ($deps.Count -gt 0) { $params.DependencyPath = $deps }
            if ($ForceApplicationShutdown) { $params.ForceApplicationShutdown = $true }

            Write-Host "Installing $packagePath..."
            Add-AppxPackage @params
            Write-Host "Installation complete."
            """;
    }

    internal static string BuildIndexHtml(
        string displayName,
        string publisherDisplayName,
        string version,
        string appInstallerUri,
        string? packageFileName,
        string? certificateFileName)
    {
        string safeTitle = WebUtility.HtmlEncode(displayName);
        string safePublisher = WebUtility.HtmlEncode(publisherDisplayName);
        string safeVersion = WebUtility.HtmlEncode(version);
        string safeInstallHref = WebUtility.HtmlEncode("ms-appinstaller:?source=" + Uri.EscapeDataString(appInstallerUri));

        StringBuilder extras = new StringBuilder();
        if (!string.IsNullOrEmpty(packageFileName))
        {
            string safePkg = WebUtility.HtmlEncode(packageFileName!);
            extras.AppendLine($"      <li><a href=\"{safePkg}\">Direct package download ({safePkg})</a></li>");
        }

        if (!string.IsNullOrEmpty(certificateFileName))
        {
            string safeCer = WebUtility.HtmlEncode(certificateFileName!);
            extras.AppendLine($"      <li><a href=\"{safeCer}\">Signing certificate ({safeCer})</a></li>");
        }

        return $$"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
              <meta charset="utf-8" />
              <meta name="viewport" content="width=device-width, initial-scale=1" />
              <title>{{safeTitle}}</title>
              <style>
                body { font-family: 'Segoe UI', system-ui, sans-serif; max-width: 640px; margin: 4rem auto; padding: 0 1.5rem; color: #1b1b1b; }
                .btn { display: inline-block; padding: 0.75rem 1.5rem; background: #0f4c81; color: #fff; text-decoration: none; border-radius: 6px; font-weight: 600; }
                .meta { color: #555; margin-bottom: 1.5rem; }
              </style>
            </head>
            <body>
              <h1>{{safeTitle}}</h1>
              <p class="meta">Publisher: {{safePublisher}} &middot; Version: {{safeVersion}}</p>
              <p><a class="btn" href="{{safeInstallHref}}">Install with App Installer</a></p>
              <ul>
            {{extras}}  </ul>
            </body>
            </html>
            """;
    }

    private static void ReadManifestSummary(
        string manifestPath,
        out string name,
        out string version,
        out string displayName,
        out string publisherDisplayName,
        out string architecture,
        out string requiredOs,
        out string logoPath)
    {
        XmlReaderSettings settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit };
        using XmlReader reader = XmlReader.Create(manifestPath, settings);
        XDocument doc = XDocument.Load(reader);
        XNamespace appx = AppxNamespace;

        XElement? identity = doc.Descendants(appx + "Identity").FirstOrDefault();
        XElement? props = doc.Descendants(appx + "Properties").FirstOrDefault();
        XElement? tdf = doc.Descendants(appx + "TargetDeviceFamily").FirstOrDefault();

        name = identity?.Attribute("Name")?.Value?.Trim() ?? "Package";
        version = identity?.Attribute("Version")?.Value?.Trim() ?? "1.0.0.0";
        architecture = identity?.Attribute("ProcessorArchitecture")?.Value?.Trim() ?? "x64";
        displayName = props?.Element(appx + "DisplayName")?.Value?.Trim() ?? name;
        publisherDisplayName = props?.Element(appx + "PublisherDisplayName")?.Value?.Trim() ?? string.Empty;
        logoPath = props?.Element(appx + "Logo")?.Value?.Trim() ?? string.Empty;
        requiredOs = tdf?.Attribute("MinVersion")?.Value?.Trim() ?? "10.0.17763.0";
    }
}