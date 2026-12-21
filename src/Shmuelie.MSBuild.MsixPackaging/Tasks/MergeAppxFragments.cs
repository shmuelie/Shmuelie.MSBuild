// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using System.Text;
using System.Xml;
using Microsoft.Build.Framework;
using MSBuildTask = Microsoft.Build.Utilities.Task;

namespace Shmuelie.MSBuild.MsixPackaging.Tasks;

/// <summary>
/// MSBuild task that merges per-project <c>AppxFragment.xml</c> files into a base
/// <c>AppxManifest</c> template. Supports multiple insertion markers for different
/// manifest sections and optional version and architecture stamping.
/// </summary>
public sealed class MergeAppxFragments : MSBuildTask
{
    internal const string ApplicationsMarker = "<!-- APPX_FRAGMENTS_INSERTED_HERE -->";
    internal const string CapabilitiesMarker = "<!-- APPX_CAPABILITIES_INSERTED_HERE -->";
    internal const string ExtensionsMarker = "<!-- APPX_EXTENSIONS_INSERTED_HERE -->";
    internal const string DependenciesMarker = "<!-- APPX_DEPENDENCIES_INSERTED_HERE -->";

    /// <summary>
    /// Gets or sets the path to the base AppxManifest template containing the fragment marker(s).
    /// </summary>
    [Required]
    public string BaseManifestPath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the paths to <c>AppxFragment.xml</c> files to merge into the manifest.
    /// </summary>
    public ITaskItem[]? FragmentPaths { get; set; }

    /// <summary>
    /// Gets or sets the path where the merged manifest will be written.
    /// </summary>
    [Required]
    public string OutputPath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the primary marker comment to replace in the base manifest (for Application entries).
    /// </summary>
    public string Marker { get; set; } = ApplicationsMarker;

    /// <summary>
    /// Gets or sets the version stamped into the <c>Identity/@Version</c> attribute. Must be four-part numeric.
    /// </summary>
    public string? PackageVersion { get; set; }

    /// <summary>
    /// Gets or sets the architecture stamped into the <c>Identity/@ProcessorArchitecture</c> attribute.
    /// </summary>
    public string? TargetArchitecture { get; set; }

    /// <summary>
    /// Gets or sets the fallback MSBuild version (such as <c>$(VersionPrefix)</c> or <c>$(Version)</c>) used when <see cref="AutoDeriveVersion"/> is enabled and <see cref="PackageVersion"/> is empty.
    /// </summary>
    public string? SourceVersion { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to derive a four-part MSIX version from <see cref="SourceVersion"/> when <see cref="PackageVersion"/> is empty.
    /// </summary>
    public bool AutoDeriveVersion { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to auto-increment the fourth version segment (revision) using <see cref="RevisionFilePath"/>.
    /// </summary>
    public bool AutoIncrementRevision { get; set; }

    /// <summary>
    /// Gets or sets the file path used to persist the auto-incremented revision counter when <see cref="AutoIncrementRevision"/> is enabled.
    /// </summary>
    public string? RevisionFilePath { get; set; }

    /// <summary>
    /// Gets or sets optional token replacement items (<c>Identity</c> = token name, <c>Value</c> metadata = replacement text) substituted for <c>$(Name)</c> and <c>$Name$</c> placeholders in the merged manifest.
    /// </summary>
    public ITaskItem[]? ManifestTokens { get; set; }

    /// <summary>
    /// Gets or sets an optional path to a Visual Studio / Partner Center <c>Package.StoreAssociation.xml</c> file used to stamp Store identity and display metadata.
    /// </summary>
    public string? StoreAssociationPath { get; set; }

    /// <summary>
    /// Gets the resolved four-part package version stamped into the manifest, if any.
    /// </summary>
    [Output]
    public string? EffectivePackageVersion { get; private set; }

    /// <inheritdoc />
    public override bool Execute()
    {
        if (!File.Exists(BaseManifestPath))
        {
            Log.LogError("Base manifest not found: {0}", BaseManifestPath);
            return false;
        }

        string baseContent = File.ReadAllText(BaseManifestPath);
        if (!baseContent.Contains(Marker))
        {
            Log.LogError("Base manifest does not contain the primary marker: {0}", Marker);
            return false;
        }

        StringBuilder applicationFragments = new StringBuilder();
        StringBuilder capabilityFragments = new StringBuilder();
        StringBuilder extensionFragments = new StringBuilder();
        StringBuilder dependencyFragments = new StringBuilder();
        int fragmentCount = 0;

        if (FragmentPaths is { Length: > 0 })
        {
            List<string> sortedPaths = new List<string>(FragmentPaths.Length);
            foreach (ITaskItem item in FragmentPaths)
            {
                sortedPaths.Add(item.ItemSpec);
            }

            sortedPaths.Sort(StringComparer.OrdinalIgnoreCase);

            foreach (string fragmentPath in sortedPaths)
            {
                if (!File.Exists(fragmentPath))
                {
                    Log.LogWarning("Fragment file not found, skipping: {0}", fragmentPath);
                    continue;
                }

                string content = File.ReadAllText(fragmentPath).Trim();
                Log.LogMessage(MessageImportance.High, "  Merging fragment: {0}", fragmentPath);

                if (IsStructuredFragment(content))
                {
                    ParseStructuredFragment(content, fragmentPath, applicationFragments, capabilityFragments, extensionFragments, dependencyFragments);
                }
                else
                {
                    AppendIndented(applicationFragments, content);
                }

                fragmentCount++;
            }
        }

        string merged = baseContent.Replace(Marker, applicationFragments.ToString());

        if (baseContent.Contains(CapabilitiesMarker))
        {
            merged = merged.Replace(CapabilitiesMarker, capabilityFragments.ToString());
        }

        if (baseContent.Contains(ExtensionsMarker))
        {
            merged = merged.Replace(ExtensionsMarker, extensionFragments.ToString());
        }

        if (baseContent.Contains(DependenciesMarker))
        {
            merged = merged.Replace(DependenciesMarker, dependencyFragments.ToString());
        }

        if (ManifestTokens is { Length: > 0 })
        {
            merged = ApplyManifestTokens(merged, ManifestTokens);
        }

        if (!string.IsNullOrWhiteSpace(StoreAssociationPath) && File.Exists(StoreAssociationPath))
        {
            merged = ApplyStoreAssociation(merged, StoreAssociationPath!);
            if (Log.HasLoggedErrors)
            {
                return false;
            }
        }

        string? resolvedVersion = ResolveEffectiveVersion();
        if (Log.HasLoggedErrors)
        {
            return false;
        }

        if (!string.IsNullOrEmpty(resolvedVersion))
        {
            EffectivePackageVersion = resolvedVersion;
            merged = PatchAttribute(merged, "Version", resolvedVersion!);
            Log.LogMessage(MessageImportance.High, "  Stamped version: {0}", resolvedVersion);
        }

        if (!string.IsNullOrEmpty(TargetArchitecture))
        {
            merged = PatchAttribute(merged, "ProcessorArchitecture", TargetArchitecture!);
            Log.LogMessage(MessageImportance.High, "  Stamped architecture: {0}", TargetArchitecture);
        }

        string? outputDir = Path.GetDirectoryName(OutputPath);
        if (!string.IsNullOrEmpty(outputDir) && !Directory.Exists(outputDir))
        {
            Directory.CreateDirectory(outputDir);
        }

        File.WriteAllText(OutputPath, merged);
        Log.LogMessage(MessageImportance.High, "Generated manifest with {0} fragment(s): {1}", fragmentCount, OutputPath);

        return true;
    }

    internal static bool IsStructuredFragment(string content)
    {
        return content.StartsWith("<AppxFragment", StringComparison.OrdinalIgnoreCase);
    }

    internal static void AppendIndented(StringBuilder sb, string content)
    {
        sb.AppendLine();
        sb.Append("    ");
        sb.AppendLine(content.Replace("\n", "\n    "));
    }

    internal static string PatchAttribute(string xml, string attributeName, string value)
    {
        // Intentionally string-based patching to avoid XML round-tripping altering formatting.
        string searchPattern = attributeName + "=\"";
        int idx = xml.IndexOf("<Identity", StringComparison.OrdinalIgnoreCase);
        if (idx < 0)
        {
            return xml;
        }

        int attrIdx = xml.IndexOf(searchPattern, idx, StringComparison.OrdinalIgnoreCase);
        if (attrIdx < 0)
        {
            return xml;
        }

        int valueStart = attrIdx + searchPattern.Length;
        int valueEnd = xml.IndexOf('"', valueStart);
        if (valueEnd < 0)
        {
            return xml;
        }

        return xml.Substring(0, valueStart) + value + xml.Substring(valueEnd);
    }

    internal static bool IsValidMsixVersion(string version)
    {
        string[] parts = version.Split('.');
        if (parts.Length != 4)
        {
            return false;
        }

        foreach (string part in parts)
        {
            if (!ushort.TryParse(part, out _))
            {
                return false;
            }
        }

        return true;
    }

    internal static bool TryNormalizeToFourPartVersion(string? version, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(version))
        {
            return false;
        }

        string trimmed = version!.Trim();
        int suffixIdx = trimmed.IndexOfAny(['-', '+']);
        if (suffixIdx >= 0)
        {
            trimmed = trimmed.Substring(0, suffixIdx);
        }

        string[] parts = trimmed.Split('.');
        if (parts.Length is < 1 or > 4)
        {
            return false;
        }

        ushort[] values = new ushort[4];
        for (int i = 0; i < parts.Length; i++)
        {
            if (!ushort.TryParse(parts[i], out values[i]))
            {
                return false;
            }
        }

        normalized = $"{values[0]}.{values[1]}.{values[2]}.{values[3]}";
        return true;
    }

    internal static string ApplyManifestTokens(string xml, IEnumerable<ITaskItem> tokens)
    {
        string result = xml;
        foreach (ITaskItem token in tokens)
        {
            string key = token.ItemSpec?.Trim() ?? string.Empty;
            if (key.Length == 0)
            {
                continue;
            }

            string value = token.GetMetadata("Value") ?? string.Empty;
            result = result.Replace($"$({key})", value).Replace($"${key}$", value);
        }

        return result;
    }

    internal static string PatchElementInnerText(string xml, string elementName, string value)
    {
        string openTag = $"<{elementName}>";
        string closeTag = $"</{elementName}>";
        int openIdx = xml.IndexOf(openTag, StringComparison.OrdinalIgnoreCase);
        if (openIdx < 0)
        {
            return xml;
        }

        int valueStart = openIdx + openTag.Length;
        int closeIdx = xml.IndexOf(closeTag, valueStart, StringComparison.OrdinalIgnoreCase);
        if (closeIdx < 0)
        {
            return xml;
        }

        string escaped = System.Security.SecurityElement.Escape(value) ?? value;
        return xml.Substring(0, valueStart) + escaped + xml.Substring(closeIdx);
    }

    private string ApplyStoreAssociation(string xml, string storeAssociationPath)
    {
        XmlDocument doc;
        try
        {
            XmlReaderSettings settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit };
            using XmlReader reader = XmlReader.Create(storeAssociationPath, settings);
            doc = new XmlDocument { XmlResolver = null };
            doc.Load(reader);
        }
        catch (XmlException ex)
        {
            Log.LogError("Store association file '{0}' is not well-formed XML: {1}", storeAssociationPath, ex.Message);
            return xml;
        }

        string? identityName = FindFirstElementText(doc, "MainPackageIdentityName");
        string? publisher = FindFirstElementText(doc, "Publisher");
        string? publisherDisplayName = FindFirstElementText(doc, "PublisherDisplayName");
        string? reservedDisplayName = FindFirstElementText(doc, "ReservedName");

        string result = xml;
        if (!string.IsNullOrWhiteSpace(identityName))
        {
            result = PatchAttribute(result, "Name", identityName!);
        }

        if (!string.IsNullOrWhiteSpace(publisher))
        {
            result = PatchAttribute(result, "Publisher", publisher!);
        }

        if (!string.IsNullOrWhiteSpace(publisherDisplayName))
        {
            result = PatchElementInnerText(result, "PublisherDisplayName", publisherDisplayName!);
        }

        if (!string.IsNullOrWhiteSpace(reservedDisplayName))
        {
            result = PatchElementInnerText(result, "DisplayName", reservedDisplayName!);
        }

        Log.LogMessage(MessageImportance.High, "  Applied Store association metadata from: {0}", storeAssociationPath);
        return result;
    }

    private static string? FindFirstElementText(XmlDocument doc, string localName)
    {
        XmlNode? node = doc.SelectSingleNode($"//*[local-name()='{localName}']");
        string? value = node?.InnerText?.Trim();
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    private string? ResolveEffectiveVersion()
    {
        string? baseVersion = null;
        if (!string.IsNullOrEmpty(PackageVersion))
        {
            if (!IsValidMsixVersion(PackageVersion!))
            {
                Log.LogError("MsixPackageVersion '{0}' is not a valid four-part numeric version (e.g. 1.2.3.0)", PackageVersion);
                return null;
            }

            baseVersion = PackageVersion;
        }
        else if (AutoDeriveVersion && !string.IsNullOrWhiteSpace(SourceVersion))
        {
            if (!TryNormalizeToFourPartVersion(SourceVersion, out string derived))
            {
                Log.LogError("Could not derive a four-part MSIX version from '{0}'.", SourceVersion);
                return null;
            }

            baseVersion = derived;
        }

        if (baseVersion is null || !AutoIncrementRevision)
        {
            return baseVersion;
        }

        return IncrementRevision(baseVersion);
    }

    private string? IncrementRevision(string fourPartVersion)
    {
        string[] parts = fourPartVersion.Split('.');
        string prefix = $"{parts[0]}.{parts[1]}.{parts[2]}";
        ushort revision = ushort.Parse(parts[3]);

        if (!string.IsNullOrWhiteSpace(RevisionFilePath) && File.Exists(RevisionFilePath))
        {
            string[] lines = File.ReadAllLines(RevisionFilePath);
            if (lines.Length >= 2 && string.Equals(lines[0].Trim(), prefix, StringComparison.Ordinal) && ushort.TryParse(lines[1].Trim(), out ushort previous))
            {
                if (previous == ushort.MaxValue)
                {
                    Log.LogError("Auto-increment revision overflowed maximum MSIX revision (65535) for version prefix '{0}'.", prefix);
                    return null;
                }

                revision = (ushort)(previous + 1);
            }
        }

        if (!string.IsNullOrWhiteSpace(RevisionFilePath))
        {
            string? dir = Path.GetDirectoryName(RevisionFilePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllLines(RevisionFilePath, [prefix, revision.ToString()]);
        }

        return $"{prefix}.{revision}";
    }

    private void ParseStructuredFragment(
        string content,
        string fragmentPath,
        StringBuilder applications,
        StringBuilder capabilities,
        StringBuilder extensions,
        StringBuilder dependencies)
    {
        XmlDocument doc;
        try
        {
            string wrapped = "<_Root xmlns=\"http://schemas.microsoft.com/appx/manifest/foundation/windows10\" " +
                "xmlns:uap=\"http://schemas.microsoft.com/appx/manifest/uap/windows10\" " +
                "xmlns:uap3=\"http://schemas.microsoft.com/appx/manifest/uap/windows10/3\" " +
                "xmlns:uap5=\"http://schemas.microsoft.com/appx/manifest/uap/windows10/5\" " +
                "xmlns:desktop=\"http://schemas.microsoft.com/appx/manifest/desktop/windows10\" " +
                "xmlns:desktop6=\"http://schemas.microsoft.com/appx/manifest/desktop/windows10/6\" " +
                "xmlns:rescap=\"http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities\">" +
                content + "</_Root>";

            XmlReaderSettings settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit };
            using StringReader stringReader = new StringReader(wrapped);
            using XmlReader xmlReader = XmlReader.Create(stringReader, settings);
            doc = new XmlDocument { XmlResolver = null };
            doc.Load(xmlReader);
        }
        catch (XmlException ex)
        {
            Log.LogWarning("Fragment '{0}' is not valid XML, treating as plain Application entry: {1}", fragmentPath, ex.Message);
            AppendIndented(applications, content);
            return;
        }

        XmlNode? fragment = doc.DocumentElement?.FirstChild;
        if (fragment is null)
        {
            return;
        }

        foreach (XmlNode child in fragment.ChildNodes)
        {
            if (child.NodeType != XmlNodeType.Element)
            {
                continue;
            }

            string outerXml = child.OuterXml;
            switch (child.LocalName)
            {
                case "Application":
                    AppendIndented(applications, outerXml);
                    break;
                case "Capability":
                case "rescap:Capability":
                case "DeviceCapability":
                    AppendIndented(capabilities, outerXml);
                    break;
                case "Extension":
                case "uap:Extension":
                case "uap3:Extension":
                case "uap5:Extension":
                case "desktop:Extension":
                    AppendIndented(extensions, outerXml);
                    break;
                case "TargetDeviceFamily":
                case "PackageDependency":
                    AppendIndented(dependencies, outerXml);
                    break;
                default:
                    AppendIndented(applications, outerXml);
                    break;
            }
        }
    }
}