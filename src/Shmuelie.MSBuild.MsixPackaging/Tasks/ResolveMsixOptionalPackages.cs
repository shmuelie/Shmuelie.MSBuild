// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using MSBuildTask = Microsoft.Build.Utilities.Task;

namespace Shmuelie.MSBuild.MsixPackaging.Tasks;

/// <summary>
/// Resolves optional, related, and modification MSIX/APPX packages or bundles,
/// reading their manifest identities, validating main-package dependency compatibility,
/// and staging them for deployment, Store upload validation, and <c>.appinstaller</c> emission.
/// </summary>
public sealed class ResolveMsixOptionalPackages : MSBuildTask
{
    private const string AppxNamespace = "http://schemas.microsoft.com/appx/manifest/foundation/windows10";
    private const string BundleNamespace = "http://schemas.microsoft.com/appx/2013/bundle";

    /// <summary>
    /// Gets or sets the path to the main package's merged <c>AppxManifest.xml</c> for main-package dependency validation.
    /// </summary>
    public string? MainManifestPath { get; set; }

    /// <summary>
    /// Gets or sets optional package items (<c>.msix</c>, <c>.appx</c>, <c>.msixbundle</c>, <c>.appxbundle</c>, or metadata-only items with <c>Name</c>/<c>Publisher</c>/<c>Version</c>/<c>Uri</c>).
    /// </summary>
    public ITaskItem[]? OptionalPackages { get; set; }

    /// <summary>
    /// Gets or sets related package items for <c>.appinstaller</c> <c>&lt;RelatedPackages&gt;</c> and optional staging.
    /// </summary>
    public ITaskItem[]? RelatedPackages { get; set; }

    /// <summary>
    /// Gets or sets modification package items (<c>.msix</c> / <c>.appx</c>).
    /// </summary>
    public ITaskItem[]? ModificationPackages { get; set; }

    /// <summary>
    /// Gets or sets an optional staging directory where resolved package files are copied.
    /// </summary>
    public string? StagingOutputDir { get; set; }

    /// <summary>
    /// Gets the resolved optional package items with normalized identity metadata.
    /// </summary>
    [Output]
    public ITaskItem[] ResolvedOptionalPackages { get; private set; } = [];

    /// <summary>
    /// Gets the resolved related package items with normalized identity metadata.
    /// </summary>
    [Output]
    public ITaskItem[] ResolvedRelatedPackages { get; private set; } = [];

    /// <summary>
    /// Gets the resolved modification package items with normalized identity metadata.
    /// </summary>
    [Output]
    public ITaskItem[] ResolvedModificationPackages { get; private set; } = [];

    /// <summary>
    /// Gets all staged package files copied into <see cref="StagingOutputDir"/>.
    /// </summary>
    [Output]
    public ITaskItem[] StagedFiles { get; private set; } = [];

    /// <inheritdoc />
    public override bool Execute()
    {
        string? mainName = null;
        string? mainPublisher = null;
        if (!string.IsNullOrWhiteSpace(MainManifestPath) && File.Exists(MainManifestPath))
        {
            TryReadMainIdentity(MainManifestPath!, out mainName, out mainPublisher);
        }

        List<ITaskItem> staged = [];
        ResolvedOptionalPackages = ResolveGroup(OptionalPackages, "Optional", mainName, mainPublisher, staged);
        ResolvedRelatedPackages = ResolveGroup(RelatedPackages, "Related", mainName, mainPublisher, staged);
        ResolvedModificationPackages = ResolveGroup(ModificationPackages, "Modification", mainName, mainPublisher, staged);
        StagedFiles = staged.ToArray();

        return !Log.HasLoggedErrors;
    }

    internal static bool TryReadPackageOrBundleIdentity(
        string archivePath,
        out string name,
        out string publisher,
        out string version,
        out string architecture,
        out bool isBundle,
        out string? mainPackageDependencyName)
    {
        name = string.Empty;
        publisher = string.Empty;
        version = string.Empty;
        architecture = string.Empty;
        isBundle = false;
        mainPackageDependencyName = null;

        try
        {
            using ZipArchive zip = ZipFile.OpenRead(archivePath);
            ZipArchiveEntry? bundleEntry = zip.Entries.FirstOrDefault(e =>
                string.Equals(e.FullName, "AppxMetadata/AppxBundleManifest.xml", StringComparison.OrdinalIgnoreCase)
                || string.Equals(e.FullName, "AppxMetadata\\AppxBundleManifest.xml", StringComparison.OrdinalIgnoreCase));

            XmlReaderSettings settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit };

            if (bundleEntry is not null)
            {
                isBundle = true;
                using Stream s = bundleEntry.Open();
                using XmlReader r = XmlReader.Create(s, settings);
                XDocument doc = XDocument.Load(r);
                XNamespace bns = BundleNamespace;
                XElement? id = doc.Descendants(bns + "Identity").FirstOrDefault()
                    ?? doc.Descendants().FirstOrDefault(e => string.Equals(e.Name.LocalName, "Identity", StringComparison.Ordinal));
                if (id is null)
                {
                    return false;
                }

                name = id.Attribute("Name")?.Value?.Trim() ?? string.Empty;
                publisher = id.Attribute("Publisher")?.Value?.Trim() ?? string.Empty;
                version = id.Attribute("Version")?.Value?.Trim() ?? string.Empty;
                return name.Length > 0 && publisher.Length > 0 && version.Length > 0;
            }

            ZipArchiveEntry? manifestEntry = zip.Entries.FirstOrDefault(e =>
                string.Equals(e.FullName, "AppxManifest.xml", StringComparison.OrdinalIgnoreCase));
            if (manifestEntry is null)
            {
                return false;
            }

            using (Stream s = manifestEntry.Open())
            using (XmlReader r = XmlReader.Create(s, settings))
            {
                XDocument doc = XDocument.Load(r);
                XNamespace appx = AppxNamespace;
                XElement? id = doc.Descendants(appx + "Identity").FirstOrDefault()
                    ?? doc.Descendants().FirstOrDefault(e => string.Equals(e.Name.LocalName, "Identity", StringComparison.Ordinal));
                if (id is null)
                {
                    return false;
                }

                name = id.Attribute("Name")?.Value?.Trim() ?? string.Empty;
                publisher = id.Attribute("Publisher")?.Value?.Trim() ?? string.Empty;
                version = id.Attribute("Version")?.Value?.Trim() ?? string.Empty;
                architecture = id.Attribute("ProcessorArchitecture")?.Value?.Trim() ?? string.Empty;

                XElement? mainDep = doc.Descendants()
                    .FirstOrDefault(e => string.Equals(e.Name.LocalName, "MainPackageDependency", StringComparison.Ordinal));
                mainPackageDependencyName = mainDep?.Attribute("Name")?.Value?.Trim();

                return name.Length > 0 && publisher.Length > 0 && version.Length > 0;
            }
        }
        catch (Exception)
        {
            return false;
        }
    }

    private ITaskItem[] ResolveGroup(
        ITaskItem[]? items,
        string kind,
        string? mainName,
        string? mainPublisher,
        List<ITaskItem> staged)
    {
        if (items is null || items.Length == 0)
        {
            return [];
        }

        List<ITaskItem> resolved = [];
        foreach (ITaskItem item in items)
        {
            string spec = item.ItemSpec?.Trim() ?? string.Empty;
            if (spec.Length == 0)
            {
                continue;
            }

            string uri = item.GetMetadata("Uri")?.Trim() ?? string.Empty;
            string name = item.GetMetadata("Name")?.Trim() ?? string.Empty;
            string publisher = item.GetMetadata("Publisher")?.Trim() ?? string.Empty;
            string version = item.GetMetadata("Version")?.Trim() ?? string.Empty;
            string arch = item.GetMetadata("ProcessorArchitecture")?.Trim() ?? string.Empty;
            bool isBundle = string.Equals(item.GetMetadata("IsBundle")?.Trim(), "true", StringComparison.OrdinalIgnoreCase);
            string? packagePath = null;
            string? mainDepName = null;

            if (File.Exists(spec))
            {
                packagePath = Path.GetFullPath(spec);
                if (!TryReadPackageOrBundleIdentity(
                    packagePath,
                    out string readName,
                    out string readPub,
                    out string readVer,
                    out string readArch,
                    out bool readBundle,
                    out mainDepName))
                {
                    Log.LogError("{0} package '{1}' is not a valid MSIX/APPX package or bundle.", kind, spec);
                    continue;
                }

                if (name.Length == 0)
                {
                    name = readName;
                }

                if (publisher.Length == 0)
                {
                    publisher = readPub;
                }

                if (version.Length == 0)
                {
                    version = readVer;
                }

                if (arch.Length == 0)
                {
                    arch = readArch;
                }

                isBundle = readBundle;
            }
            else if (name.Length == 0 || publisher.Length == 0 || version.Length == 0)
            {
                Log.LogError(
                    "{0} package '{1}' was not found on disk and does not specify Name, Publisher, and Version metadata.",
                    kind,
                    spec);
                continue;
            }

            if ((string.Equals(kind, "Optional", StringComparison.Ordinal) || string.Equals(kind, "Modification", StringComparison.Ordinal))
                && !string.IsNullOrEmpty(mainName)
                && !string.IsNullOrEmpty(mainDepName)
                && !string.Equals(mainDepName, mainName, StringComparison.OrdinalIgnoreCase))
            {
                Log.LogError(
                    "{0} package '{1}' declares MainPackageDependency '{2}', which does not match main package '{3}'.",
                    kind,
                    name,
                    mainDepName!,
                    mainName!);
                continue;
            }

            if (string.Equals(kind, "Optional", StringComparison.Ordinal)
                && !string.IsNullOrEmpty(mainPublisher)
                && !string.Equals(publisher, mainPublisher, StringComparison.OrdinalIgnoreCase))
            {
                Log.LogWarning(
                    "Optional package '{0}' publisher '{1}' differs from main package publisher '{2}'. Store-related optional packages typically share the main package publisher.",
                    name,
                    publisher,
                    mainPublisher!);
            }

            string? stagedPath = null;
            if (packagePath is not null && !string.IsNullOrWhiteSpace(StagingOutputDir))
            {
                Directory.CreateDirectory(StagingOutputDir!);
                stagedPath = Path.Combine(StagingOutputDir!, Path.GetFileName(packagePath));
                File.Copy(packagePath, stagedPath, overwrite: true);
                staged.Add(new TaskItem(stagedPath));
            }

            TaskItem output = new TaskItem(packagePath ?? name);
            output.SetMetadata("Kind", kind);
            output.SetMetadata("Name", name);
            output.SetMetadata("Publisher", publisher);
            output.SetMetadata("Version", version);
            output.SetMetadata("ProcessorArchitecture", arch);
            output.SetMetadata("IsBundle", isBundle ? "true" : "false");
            if (uri.Length > 0)
            {
                output.SetMetadata("Uri", uri);
            }

            if (packagePath is not null)
            {
                output.SetMetadata("PackagePath", packagePath);
                output.SetMetadata("PackageFileName", Path.GetFileName(packagePath));
            }

            if (stagedPath is not null)
            {
                output.SetMetadata("StagedPath", stagedPath);
            }

            resolved.Add(output);
        }

        return resolved.ToArray();
    }

    private static void TryReadMainIdentity(string manifestPath, out string? name, out string? publisher)
    {
        name = null;
        publisher = null;
        try
        {
            XmlReaderSettings settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit };
            using XmlReader reader = XmlReader.Create(manifestPath, settings);
            XDocument doc = XDocument.Load(reader);
            XNamespace appx = AppxNamespace;
            XElement? id = doc.Descendants(appx + "Identity").FirstOrDefault();
            name = id?.Attribute("Name")?.Value?.Trim();
            publisher = id?.Attribute("Publisher")?.Value?.Trim();
        }
        catch (Exception)
        {
            // Ignore malformed manifest here; ValidateAppxManifest reports it.
        }
    }
}