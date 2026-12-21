// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using MSBuildTask = Microsoft.Build.Utilities.Task;

namespace Shmuelie.MSBuild.MsixPackaging.Tasks;

/// <summary>
/// Scans a staged MSIX layout for MRT-qualified assets, <c>.resw</c> files, and
/// referenced <c>.pri</c> files, expands <c>&lt;Resource Language="x-generate" /&gt;</c>
/// in <c>AppxManifest.xml</c>, and optionally updates <c>priconfig.xml</c> for
/// <c>.pri</c> merging and split resource packages.
/// </summary>
public sealed class ExpandAppxResources : MSBuildTask
{
    private const string AppxNamespace = "http://schemas.microsoft.com/appx/manifest/foundation/windows10";

    private static readonly Regex Bcp47DirPattern = new Regex(
        @"^[a-zA-Z]{2,3}(?:-[a-zA-Z]{4})?(?:-[a-zA-Z]{2}|-[0-9]{3})?$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex LangQualifierPattern = new Regex(
        @"(?:^|[._/\\])lang(?:uage)?-([a-zA-Z]{2,3}(?:-[a-zA-Z]{4})?(?:-[a-zA-Z]{2}|-[0-9]{3})?)(?=[._/\\]|$)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex ScaleQualifierPattern = new Regex(
        @"(?:^|[._/\\])scale-(100|125|150|200|400)(?=[._/\\]|$)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex DxflQualifierPattern = new Regex(
        @"(?:^|[._/\\])dxfl-(dx9|dx10|dx11)(?=[._/\\]|$)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex AnyMrtQualifierPattern = new Regex(
        @"(?:^|[._/\\])(scale|targetsize|altform|theme|contrast|lang|language|dxfl|layoutdir)-",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>
    /// Gets or sets the path to the merged <c>AppxManifest.xml</c> file.
    /// </summary>
    [Required]
    public string ManifestPath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the staged MSIX layout directory to scan.
    /// </summary>
    [Required]
    public string LayoutDir { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the default BCP-47 language placed first when expanding <c>x-generate</c> (default <c>en-US</c>).
    /// </summary>
    public string DefaultLanguage { get; set; } = "en-US";

    /// <summary>
    /// Gets or sets an optional path to a <c>priconfig.xml</c> file to patch with PRI merge and split-resource packaging configuration.
    /// </summary>
    public string? PriConfigPath { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to enable merging referenced <c>.pri</c> files in <see cref="PriConfigPath"/>.
    /// </summary>
    public bool MergeReferencedPriFiles { get; set; } = true;

    /// <summary>
    /// Gets or sets pipe- or semicolon-separated auto resource package qualifiers (such as <c>Language|Scale|DXFeatureLevel</c>) for split resource packages.
    /// </summary>
    public string? AutoResourcePackageQualifiers { get; set; }

    /// <summary>
    /// Gets the discovered BCP-47 language qualifiers.
    /// </summary>
    [Output]
    public ITaskItem[] DiscoveredLanguages { get; private set; } = [];

    /// <summary>
    /// Gets the discovered scale qualifiers (for example <c>100</c>, <c>200</c>).
    /// </summary>
    [Output]
    public ITaskItem[] DiscoveredScales { get; private set; } = [];

    /// <summary>
    /// Gets the discovered DirectX feature level qualifiers.
    /// </summary>
    [Output]
    public ITaskItem[] DiscoveredDxFeatureLevels { get; private set; } = [];

    /// <summary>
    /// Gets the referenced <c>.pri</c> files discovered inside the layout (excluding root <c>resources.pri</c>).
    /// </summary>
    [Output]
    public ITaskItem[] ExistingPriFiles { get; private set; } = [];

    /// <summary>
    /// Gets a value indicating whether any <c>.resw</c>, MRT-qualified asset, or referenced <c>.pri</c> file was found.
    /// </summary>
    [Output]
    public bool HasQualifiedResources { get; private set; }

    /// <inheritdoc />
    public override bool Execute()
    {
        HashSet<string> languages = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        HashSet<string> scales = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        HashSet<string> dxfls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        List<string> priFiles = new List<string>();
        bool hasQualified = false;

        if (Directory.Exists(LayoutDir))
        {
            string rootPri = Path.GetFullPath(Path.Combine(LayoutDir, "resources.pri"));
            StringComparison pathCmp = Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

            foreach (string file in Directory.EnumerateFiles(LayoutDir, "*", SearchOption.AllDirectories))
            {
                string fullPath = Path.GetFullPath(file);
                string relPath = fullPath.Substring(Path.GetFullPath(LayoutDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Length)
                    .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

                string ext = Path.GetExtension(file);
                if (string.Equals(ext, ".pri", StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.Equals(fullPath, rootPri, pathCmp))
                    {
                        priFiles.Add(fullPath);
                        hasQualified = true;
                    }

                    continue;
                }

                if (string.Equals(ext, ".resw", StringComparison.OrdinalIgnoreCase))
                {
                    hasQualified = true;
                    string? lang = TryExtractReswLanguage(relPath);
                    if (!string.IsNullOrEmpty(lang))
                    {
                        languages.Add(lang!);
                    }
                }

                if (AnyMrtQualifierPattern.IsMatch(relPath))
                {
                    hasQualified = true;
                }

                foreach (Match m in LangQualifierPattern.Matches(relPath))
                {
                    languages.Add(m.Groups[1].Value);
                }

                foreach (Match m in ScaleQualifierPattern.Matches(relPath))
                {
                    scales.Add(m.Groups[1].Value);
                }

                foreach (Match m in DxflQualifierPattern.Matches(relPath))
                {
                    dxfls.Add(m.Groups[1].Value);
                }
            }
        }

        string effectiveDefault = string.IsNullOrWhiteSpace(DefaultLanguage) ? "en-US" : DefaultLanguage.Trim();
        List<string> orderedLanguages = new List<string> { effectiveDefault };
        foreach (string lang in languages.OrderBy(l => l, StringComparer.OrdinalIgnoreCase))
        {
            if (!string.Equals(lang, effectiveDefault, StringComparison.OrdinalIgnoreCase))
            {
                orderedLanguages.Add(lang);
            }
        }

        DiscoveredLanguages = orderedLanguages.Select(l => (ITaskItem)new TaskItem(l)).ToArray();
        DiscoveredScales = scales.OrderBy(s => s, StringComparer.OrdinalIgnoreCase).Select(s => (ITaskItem)new TaskItem(s)).ToArray();
        DiscoveredDxFeatureLevels = dxfls.OrderBy(d => d, StringComparer.OrdinalIgnoreCase).Select(d => (ITaskItem)new TaskItem(d)).ToArray();
        ExistingPriFiles = priFiles.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).Select(p => (ITaskItem)new TaskItem(p)).ToArray();
        HasQualifiedResources = hasQualified;

        if (!string.IsNullOrWhiteSpace(ManifestPath) && File.Exists(ManifestPath))
        {
            ExpandXGenerateLanguagesInManifest(ManifestPath, orderedLanguages);
        }

        if (!string.IsNullOrWhiteSpace(PriConfigPath) && File.Exists(PriConfigPath))
        {
            PatchPriConfig(PriConfigPath!, MergeReferencedPriFiles && priFiles.Count > 0, AutoResourcePackageQualifiers);
        }

        return !Log.HasLoggedErrors;
    }

    internal static string? TryExtractReswLanguage(string relativePath)
    {
        string[] segments = relativePath.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries);
        for (int i = segments.Length - 2; i >= 0; i--)
        {
            string segment = segments[i];
            if (segment.StartsWith("lang-", StringComparison.OrdinalIgnoreCase))
            {
                return segment.Substring("lang-".Length);
            }

            if (Bcp47DirPattern.IsMatch(segment) && segment.Contains('-'))
            {
                return segment;
            }
        }

        return null;
    }

    internal static void PatchPriConfig(string priConfigPath, bool enablePriMerge, string? autoResourceQualifiers)
    {
        string[] qualifiers = ParseQualifiers(autoResourceQualifiers);
        if (!enablePriMerge && qualifiers.Length == 0)
        {
            return;
        }

        XmlReaderSettings settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit };
        XDocument doc;
        using (XmlReader reader = XmlReader.Create(priConfigPath, settings))
        {
            doc = XDocument.Load(reader);
        }

        XElement? root = doc.Root;
        if (root is null)
        {
            return;
        }

        if (enablePriMerge)
        {
            XElement? index = root.Element("index");
            if (index is not null)
            {
                bool hasPriIndexer = index.Elements("indexer-config")
                    .Any(e => string.Equals(e.Attribute("type")?.Value, "PRI", StringComparison.OrdinalIgnoreCase));
                if (!hasPriIndexer)
                {
                    index.Add(new XElement("indexer-config", new XAttribute("type", "PRI")));
                }
            }
        }

        if (qualifiers.Length > 0)
        {
            XElement? packaging = root.Element("packaging");
            if (packaging is null)
            {
                packaging = new XElement("packaging");
                root.Add(packaging);
            }

            foreach (string qualifier in qualifiers)
            {
                bool exists = packaging.Elements("autoResourcePackage")
                    .Any(e => string.Equals(e.Attribute("qualifier")?.Value, qualifier, StringComparison.OrdinalIgnoreCase));
                if (!exists)
                {
                    packaging.Add(new XElement("autoResourcePackage", new XAttribute("qualifier", qualifier)));
                }
            }
        }

        doc.Save(priConfigPath);
    }

    private void ExpandXGenerateLanguagesInManifest(string manifestPath, List<string> orderedLanguages)
    {
        string original = File.ReadAllText(manifestPath);
        if (original.IndexOf("x-generate", StringComparison.OrdinalIgnoreCase) < 0)
        {
            return;
        }

        XmlReaderSettings settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit };
        XDocument doc;
        using (XmlReader reader = XmlReader.Create(manifestPath, settings))
        {
            doc = XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        }

        XNamespace appx = AppxNamespace;
        XElement? resourcesElement = doc.Descendants(appx + "Resources").FirstOrDefault();
        if (resourcesElement is null)
        {
            return;
        }

        List<XElement> xGenerateNodes = resourcesElement.Elements(appx + "Resource")
            .Where(r => string.Equals(r.Attribute("Language")?.Value, "x-generate", StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (xGenerateNodes.Count == 0)
        {
            return;
        }

        HashSet<string> existingLangs = new HashSet<string>(
            resourcesElement.Elements(appx + "Resource")
                .Select(r => r.Attribute("Language")?.Value)
                .Where(v => !string.IsNullOrEmpty(v) && !string.Equals(v, "x-generate", StringComparison.OrdinalIgnoreCase))!,
            StringComparer.OrdinalIgnoreCase);

        XElement firstPlaceholder = xGenerateNodes[0];
        foreach (string lang in orderedLanguages)
        {
            if (existingLangs.Add(lang))
            {
                firstPlaceholder.AddBeforeSelf(new XElement(appx + "Resource", new XAttribute("Language", lang)));
            }
        }

        foreach (XElement placeholder in xGenerateNodes)
        {
            placeholder.Remove();
        }

        doc.Save(manifestPath);
        Log.LogMessage(MessageImportance.High, "  Expanded x-generate resources: {0}", string.Join(", ", orderedLanguages));
    }

    private static string[] ParseQualifiers(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return [];
        }

        return value!
            .Split(['|', ';', ','], StringSplitOptions.RemoveEmptyEntries)
            .Select(q => q.Trim())
            .Where(q => q.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }
}