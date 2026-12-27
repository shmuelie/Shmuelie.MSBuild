// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using System.Text;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Build.Framework;
using MSBuildTask = Microsoft.Build.Utilities.Task;

namespace Shmuelie.MSBuild.MsixPackaging.Tasks;

/// <summary>
/// Generates a Windows App Installer (<c>.appinstaller</c>) XML file supporting
/// both the 2018 and 2021 schemas, dependencies, optional/related packages,
/// background update settings, force downgrade, activation prompts, and repair URIs.
/// </summary>
public sealed class GenerateMsixAppInstaller : MSBuildTask
{
    internal const string AppxNamespace = "http://schemas.microsoft.com/appx/manifest/foundation/windows10";
    internal const string AppInstallerNamespace2018 = "http://schemas.microsoft.com/appx/appinstaller/2018";
    internal const string AppInstallerNamespace2021 = "http://schemas.microsoft.com/appx/appinstaller/2021";

    /// <summary>
    /// Gets or sets the path to the merged <c>AppxManifest.xml</c>.
    /// </summary>
    [Required]
    public string ManifestPath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the destination path for the generated <c>.appinstaller</c> file.
    /// </summary>
    [Required]
    public string OutputPath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the hosted URI of the <c>.appinstaller</c> file.
    /// </summary>
    [Required]
    public string AppInstallerUri { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the optional explicit hosted URI of the <c>.msix</c> or <c>.msixbundle</c>.
    /// Derived from <see cref="AppInstallerUri"/> and <see cref="PackageFileName"/> when empty.
    /// </summary>
    public string? PackageUri { get; set; }

    /// <summary>
    /// Gets or sets the primary package or bundle file name (used to derive <see cref="PackageUri"/> when omitted).
    /// </summary>
    public string? PackageFileName { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the primary artifact is a bundle (<c>&lt;MainBundle&gt;</c>) rather than a single package (<c>&lt;MainPackage&gt;</c>).
    /// </summary>
    public bool IsBundle { get; set; }

    /// <summary>
    /// Gets or sets the App Installer XML schema version: <c>auto</c> (default), <c>2018</c>, or <c>2021</c>.
    /// </summary>
    public string SchemaVersion { get; set; } = "auto";

    /// <summary>
    /// Gets or sets a value indicating whether to emit <c>&lt;OnLaunch&gt;</c> inside <c>&lt;UpdateSettings&gt;</c> (default <see langword="true"/>).
    /// </summary>
    public bool OnLaunchEnabled { get; set; } = true;

    /// <summary>
    /// Gets or sets hours between update checks on launch (<c>0</c> checks on every launch).
    /// </summary>
    public string HoursBetweenUpdateChecks { get; set; } = "0";

    /// <summary>
    /// Gets or sets a value indicating whether <c>&lt;OnLaunch ShowPrompt="true" /&gt;</c> is emitted.
    /// </summary>
    public bool ShowPrompt { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether <c>&lt;OnLaunch UpdateBlocksActivation="true" /&gt;</c> is emitted (requires <see cref="ShowPrompt"/>).
    /// </summary>
    public bool UpdateBlocksActivation { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether <c>&lt;AutomaticBackgroundTask /&gt;</c> is emitted inside <c>&lt;UpdateSettings&gt;</c>.
    /// </summary>
    public bool AutomaticBackgroundTask { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether <c>&lt;ForceUpdateFromAnyVersion&gt;true&lt;/ForceUpdateFromAnyVersion&gt;</c> is emitted inside <c>&lt;UpdateSettings&gt;</c>.
    /// </summary>
    public bool ForceUpdateFromAnyVersion { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether resolved framework dependencies are emitted under <c>&lt;Dependencies&gt;</c>.
    /// </summary>
    public bool IncludeDependencies { get; set; } = true;

    /// <summary>
    /// Gets or sets resolved framework dependency items (<c>Name</c>, <c>Publisher</c>, <c>MinVersion</c>, <c>ProcessorArchitecture</c>, <c>Uri</c>/<c>PackageFileName</c>).
    /// </summary>
    public ITaskItem[]? Dependencies { get; set; }

    /// <summary>
    /// Gets or sets resolved optional package items (<c>Name</c>, <c>Publisher</c>, <c>Version</c>, <c>ProcessorArchitecture</c>, <c>IsBundle</c>, <c>Uri</c>).
    /// </summary>
    public ITaskItem[]? OptionalPackages { get; set; }

    /// <summary>
    /// Gets or sets resolved related package items (<c>Name</c>, <c>Publisher</c>, <c>Version</c>, <c>ProcessorArchitecture</c>, <c>IsBundle</c>, <c>Uri</c>).
    /// </summary>
    public ITaskItem[]? RelatedPackages { get; set; }

    /// <summary>
    /// Gets or sets repair URI items (<c>Identity</c> = URI) emitted under <c>&lt;RepairUris&gt;</c> (2021 schema).
    /// </summary>
    public ITaskItem[]? RepairUris { get; set; }

    /// <summary>
    /// Gets the resolved XML namespace written to the generated <c>.appinstaller</c> root element.
    /// </summary>
    [Output]
    public string EffectiveNamespace { get; private set; } = AppInstallerNamespace2018;

    /// <inheritdoc />
    public override bool Execute()
    {
        if (string.IsNullOrWhiteSpace(AppInstallerUri))
        {
            Log.LogError("MsixAppInstallerUri must be set to the URL where the .appinstaller file will be hosted.");
            return false;
        }

        if (!File.Exists(ManifestPath))
        {
            Log.LogError("Merged manifest not found at {0}", ManifestPath);
            return false;
        }

        if (UpdateBlocksActivation && !ShowPrompt)
        {
            Log.LogError("MsixAppInstallerUpdateBlocksActivation=true requires MsixAppInstallerShowPrompt=true.");
            return false;
        }

        if (!ReadManifestIdentity(ManifestPath, out string name, out string publisher, out string version, out string arch))
        {
            Log.LogError("Could not read Identity attributes from manifest '{0}'.", ManifestPath);
            return false;
        }

        string trimmedAppInstallerUri = AppInstallerUri.Trim();
        int lastSlash = trimmedAppInstallerUri.LastIndexOf('/');
        string baseUri = lastSlash > 0 ? trimmedAppInstallerUri.Substring(0, lastSlash) : trimmedAppInstallerUri;
        string effectivePackageUri = !string.IsNullOrWhiteSpace(PackageUri)
            ? PackageUri!.Trim()
            : $"{baseUri}/{PackageFileName}";

        bool hasRepairUris = RepairUris is { Length: > 0 } && RepairUris.Any(u => !string.IsNullOrWhiteSpace(u.ItemSpec));
        bool requires2021 = hasRepairUris || ShowPrompt || UpdateBlocksActivation;

        string requestedSchema = (SchemaVersion ?? "auto").Trim();
        string nsUri;
        if (string.Equals(requestedSchema, "2021", StringComparison.OrdinalIgnoreCase))
        {
            nsUri = AppInstallerNamespace2021;
        }
        else if (string.Equals(requestedSchema, "2018", StringComparison.OrdinalIgnoreCase))
        {
            if (hasRepairUris)
            {
                Log.LogError("MsixAppInstallerRepairUri requires App Installer schema 2021 (set MsixAppInstallerSchemaVersion=auto or 2021).");
                return false;
            }

            nsUri = AppInstallerNamespace2018;
        }
        else if (string.Equals(requestedSchema, "auto", StringComparison.OrdinalIgnoreCase) || requestedSchema.Length == 0)
        {
            nsUri = requires2021 ? AppInstallerNamespace2021 : AppInstallerNamespace2018;
        }
        else
        {
            Log.LogError("Unsupported MsixAppInstallerSchemaVersion '{0}'. Valid values are 'auto', '2018', or '2021'.", SchemaVersion);
            return false;
        }

        EffectiveNamespace = nsUri;
        XNamespace ns = nsUri;

        XElement root = new XElement(
            ns + "AppInstaller",
            new XAttribute("Version", version),
            new XAttribute("Uri", trimmedAppInstallerUri));

        if (IsBundle)
        {
            root.Add(new XElement(
                ns + "MainBundle",
                new XAttribute("Name", name),
                new XAttribute("Publisher", publisher),
                new XAttribute("Version", version),
                new XAttribute("Uri", effectivePackageUri)));
        }
        else
        {
            root.Add(new XElement(
                ns + "MainPackage",
                new XAttribute("Name", name),
                new XAttribute("Publisher", publisher),
                new XAttribute("Version", version),
                new XAttribute("ProcessorArchitecture", arch),
                new XAttribute("Uri", effectivePackageUri)));
        }

        if (IncludeDependencies && Dependencies is { Length: > 0 })
        {
            List<XElement> depElements = [];
            foreach (ITaskItem dep in Dependencies)
            {
                string depUri = dep.GetMetadata("Uri")?.Trim() ?? string.Empty;
                string depFile = dep.GetMetadata("PackageFileName")?.Trim() ?? string.Empty;
                string depArch = dep.GetMetadata("ProcessorArchitecture")?.Trim() ?? string.Empty;
                if (depUri.Length == 0 && depFile.Length > 0)
                {
                    depUri = $"{baseUri}/Dependencies/{(depArch.Length > 0 ? depArch : "neutral")}/{depFile}";
                }

                if (depUri.Length == 0)
                {
                    continue;
                }

                XElement depEl = new XElement(
                    ns + "Package",
                    new XAttribute("Name", dep.GetMetadata("Name")),
                    new XAttribute("Publisher", dep.GetMetadata("Publisher")),
                    new XAttribute("Version", dep.GetMetadata("MinVersion")));
                if (depArch.Length > 0)
                {
                    depEl.Add(new XAttribute("ProcessorArchitecture", depArch));
                }

                depEl.Add(new XAttribute("Uri", depUri));
                depElements.Add(depEl);
            }

            if (depElements.Count > 0)
            {
                root.Add(new XElement(ns + "Dependencies", depElements));
            }
        }

        AddPackageGroup(root, ns, "OptionalPackages", OptionalPackages, baseUri);
        AddPackageGroup(root, ns, "RelatedPackages", RelatedPackages, baseUri);

        XElement updateSettings = new XElement(ns + "UpdateSettings");
        if (OnLaunchEnabled)
        {
            string hours = string.IsNullOrWhiteSpace(HoursBetweenUpdateChecks) ? "0" : HoursBetweenUpdateChecks.Trim();
            XElement onLaunch = new XElement(ns + "OnLaunch", new XAttribute("HoursBetweenUpdateChecks", hours));
            if (ShowPrompt)
            {
                onLaunch.Add(new XAttribute("ShowPrompt", "true"));
            }

            if (UpdateBlocksActivation)
            {
                onLaunch.Add(new XAttribute("UpdateBlocksActivation", "true"));
            }

            updateSettings.Add(onLaunch);
        }

        if (AutomaticBackgroundTask)
        {
            updateSettings.Add(new XElement(ns + "AutomaticBackgroundTask"));
        }

        if (ForceUpdateFromAnyVersion)
        {
            updateSettings.Add(new XElement(ns + "ForceUpdateFromAnyVersion", "true"));
        }

        if (updateSettings.HasElements)
        {
            root.Add(updateSettings);
        }

        if (hasRepairUris)
        {
            List<XElement> repairElements = RepairUris!
                .Select(u => u.ItemSpec?.Trim() ?? string.Empty)
                .Where(u => u.Length > 0)
                .Select(u => new XElement(ns + "RepairUri", new XAttribute("Uri", u)))
                .ToList();
            if (repairElements.Count > 0)
            {
                root.Add(new XElement(ns + "RepairUris", repairElements));
            }
        }

        string? outDir = Path.GetDirectoryName(OutputPath);
        if (!string.IsNullOrEmpty(outDir))
        {
            Directory.CreateDirectory(outDir);
        }

        XmlWriterSettings writerSettings = new XmlWriterSettings
        {
            Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            Indent = true,
            IndentChars = "  ",
            OmitXmlDeclaration = false,
        };

        XDocument doc = new XDocument(new XDeclaration("1.0", "utf-8", null), root);
        using (XmlWriter writer = XmlWriter.Create(OutputPath, writerSettings))
        {
            doc.Save(writer);
        }

        Log.LogMessage(MessageImportance.High, "  App Installer file created ({0}): {1}", nsUri, OutputPath);
        return true;
    }

    private static void AddPackageGroup(XElement root, XNamespace ns, string groupElementName, ITaskItem[]? items, string baseUri)
    {
        if (items is null || items.Length == 0)
        {
            return;
        }

        List<XElement> elements = [];
        foreach (ITaskItem item in items)
        {
            string pkgName = item.GetMetadata("Name")?.Trim() ?? string.Empty;
            string pkgPublisher = item.GetMetadata("Publisher")?.Trim() ?? string.Empty;
            string pkgVersion = item.GetMetadata("Version")?.Trim() ?? string.Empty;
            string pkgArch = item.GetMetadata("ProcessorArchitecture")?.Trim() ?? string.Empty;
            bool isBundle = string.Equals(item.GetMetadata("IsBundle")?.Trim(), "true", StringComparison.OrdinalIgnoreCase);
            string pkgUri = item.GetMetadata("Uri")?.Trim() ?? string.Empty;
            string pkgFile = item.GetMetadata("PackageFileName")?.Trim() ?? string.Empty;

            if (pkgUri.Length == 0 && pkgFile.Length > 0)
            {
                pkgUri = $"{baseUri}/{pkgFile}";
            }

            if (pkgName.Length == 0 || pkgPublisher.Length == 0 || pkgVersion.Length == 0 || pkgUri.Length == 0)
            {
                continue;
            }

            XElement el = new XElement(
                ns + (isBundle ? "Bundle" : "Package"),
                new XAttribute("Name", pkgName),
                new XAttribute("Publisher", pkgPublisher),
                new XAttribute("Version", pkgVersion));

            if (!isBundle && pkgArch.Length > 0)
            {
                el.Add(new XAttribute("ProcessorArchitecture", pkgArch));
            }

            el.Add(new XAttribute("Uri", pkgUri));
            elements.Add(el);
        }

        if (elements.Count > 0)
        {
            root.Add(new XElement(ns + groupElementName, elements));
        }
    }

    private static bool ReadManifestIdentity(string manifestPath, out string name, out string publisher, out string version, out string architecture)
    {
        name = string.Empty;
        publisher = string.Empty;
        version = string.Empty;
        architecture = "x64";

        XmlReaderSettings settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit };
        using XmlReader reader = XmlReader.Create(manifestPath, settings);
        XDocument doc = XDocument.Load(reader);
        XNamespace appx = AppxNamespace;
        XElement? identity = doc.Descendants(appx + "Identity").FirstOrDefault();
        if (identity is null)
        {
            return false;
        }

        name = identity.Attribute("Name")?.Value?.Trim() ?? string.Empty;
        publisher = identity.Attribute("Publisher")?.Value?.Trim() ?? string.Empty;
        version = identity.Attribute("Version")?.Value?.Trim() ?? string.Empty;
        string? arch = identity.Attribute("ProcessorArchitecture")?.Value?.Trim();
        if (!string.IsNullOrEmpty(arch))
        {
            architecture = arch!;
        }

        return name.Length > 0 && publisher.Length > 0 && version.Length > 0;
    }
}