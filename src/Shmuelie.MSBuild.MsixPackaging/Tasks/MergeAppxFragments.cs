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

        if (!string.IsNullOrEmpty(PackageVersion))
        {
            if (!IsValidMsixVersion(PackageVersion!))
            {
                Log.LogError("MsixPackageVersion '{0}' is not a valid four-part numeric version (e.g. 1.2.3.0)", PackageVersion);
                return false;
            }

            merged = PatchAttribute(merged, "Version", PackageVersion!);
            Log.LogMessage(MessageImportance.High, "  Stamped version: {0}", PackageVersion);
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