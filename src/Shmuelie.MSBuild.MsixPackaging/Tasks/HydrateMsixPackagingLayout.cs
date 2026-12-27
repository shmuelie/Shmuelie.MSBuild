// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using System.Text;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using MSBuildTask = Microsoft.Build.Utilities.Task;

namespace Shmuelie.MSBuild.MsixPackaging.Tasks;

/// <summary>
/// Hydrates a <c>PackagingLayout.xml</c> file into a MakeAppx bundle mapping file
/// (<c>[Files]</c> and <c>[ExternalPackages]</c> sections) for flat bundles,
/// asset packages, resource packages, and prebuilt sub-packages.
/// </summary>
public sealed class HydrateMsixPackagingLayout : MSBuildTask
{
    /// <summary>
    /// Gets or sets the path to <c>PackagingLayout.xml</c>.
    /// </summary>
    [Required]
    public string PackagingLayoutPath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the base directory used to resolve relative paths inside <c>PackagingLayout.xml</c>.
    /// </summary>
    [Required]
    public string BaseDirectory { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the directory containing built architecture <c>.msix</c> packages to include alongside layout entries.
    /// </summary>
    public string? PackagesDirectory { get; set; }

    /// <summary>
    /// Gets or sets the destination path for the generated MakeAppx bundle mapping file.
    /// </summary>
    [Required]
    public string OutputMappingFile { get; set; } = string.Empty;

    /// <summary>
    /// Gets the resolved sub-package entries written into the mapping file.
    /// </summary>
    [Output]
    public ITaskItem[] ResolvedPackages { get; private set; } = [];

    /// <summary>
    /// Gets a value indicating whether the layout declares flat bundle packaging (<c>FlatBundle="true"</c>).
    /// </summary>
    [Output]
    public bool IsFlatBundle { get; private set; }

    /// <inheritdoc />
    public override bool Execute()
    {
        if (!File.Exists(PackagingLayoutPath))
        {
            Log.LogError("PackagingLayout file not found: '{0}'.", PackagingLayoutPath);
            return false;
        }

        XDocument doc;
        try
        {
            XmlReaderSettings settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit };
            using XmlReader reader = XmlReader.Create(PackagingLayoutPath, settings);
            doc = XDocument.Load(reader);
        }
        catch (XmlException ex)
        {
            Log.LogError("PackagingLayout '{0}' is not well-formed XML: {1}", PackagingLayoutPath, ex.Message);
            return false;
        }

        XElement? root = doc.Root;
        if (root is null || !string.Equals(root.Name.LocalName, "PackagingLayout", StringComparison.Ordinal))
        {
            Log.LogError("PackagingLayout '{0}' must have a root <PackagingLayout> element.", PackagingLayoutPath);
            return false;
        }

        string? flatAttr = root.Descendants()
            .FirstOrDefault(e => string.Equals(e.Name.LocalName, "PackageFamily", StringComparison.Ordinal))
            ?.Attribute("FlatBundle")?.Value
            ?? root.Attribute("FlatBundle")?.Value;
        IsFlatBundle = string.Equals(flatAttr?.Trim(), "true", StringComparison.OrdinalIgnoreCase);

        List<(string FullPath, string BundlePath, bool IsExternal)> entries = [];
        HashSet<string> seenBundlePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Include built architecture packages from PackagesDirectory first (if present)
        if (!string.IsNullOrWhiteSpace(PackagesDirectory) && Directory.Exists(PackagesDirectory))
        {
            foreach (string file in Directory.EnumerateFiles(PackagesDirectory!, "*.msix", SearchOption.TopDirectoryOnly)
                .Concat(Directory.EnumerateFiles(PackagesDirectory!, "*.appx", SearchOption.TopDirectoryOnly))
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                string fileName = Path.GetFileName(file);
                if (seenBundlePaths.Add(fileName))
                {
                    entries.Add((Path.GetFullPath(file), fileName, false));
                }
            }
        }

        foreach (XElement el in root.Descendants())
        {
            string localName = el.Name.LocalName;
            if (localName is not ("Package" or "AssetPackage" or "ResourcePackage" or "PrebuiltPackage"))
            {
                continue;
            }

            string? pathAttr = el.Attribute("Path")?.Value?.Trim()
                ?? el.Attribute("Source")?.Value?.Trim();
            if (string.IsNullOrEmpty(pathAttr))
            {
                Log.LogError("PackagingLayout element <{0}> is missing a required 'Path' attribute.", localName);
                return false;
            }

            string resolvedPath = Path.IsPathRooted(pathAttr!)
                ? Path.GetFullPath(pathAttr!)
                : Path.GetFullPath(Path.Combine(BaseDirectory, pathAttr!.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar)));

            if (!File.Exists(resolvedPath))
            {
                Log.LogError("PackagingLayout <{0}> references missing file '{1}'.", localName, resolvedPath);
                return false;
            }

            string bundleFileName = el.Attribute("Id")?.Value?.Trim() is { Length: > 0 } id && id.EndsWith(".msix", StringComparison.OrdinalIgnoreCase)
                ? id
                : Path.GetFileName(resolvedPath);

            bool isExternal = string.Equals(el.Attribute("External")?.Value?.Trim(), "true", StringComparison.OrdinalIgnoreCase)
                || string.Equals(localName, "PrebuiltPackage", StringComparison.Ordinal) && IsFlatBundle;

            if (seenBundlePaths.Add(bundleFileName))
            {
                entries.Add((resolvedPath, bundleFileName, isExternal));
            }
        }

        if (entries.Count == 0)
        {
            Log.LogError("PackagingLayout '{0}' produced no package entries.", PackagingLayoutPath);
            return false;
        }

        string? outDir = Path.GetDirectoryName(OutputMappingFile);
        if (!string.IsNullOrEmpty(outDir))
        {
            Directory.CreateDirectory(outDir);
        }

        StringBuilder sb = new StringBuilder();
        List<(string FullPath, string BundlePath, bool IsExternal)> internalFiles = entries.Where(e => !e.IsExternal).ToList();
        List<(string FullPath, string BundlePath, bool IsExternal)> externalFiles = entries.Where(e => e.IsExternal).ToList();

        if (internalFiles.Count > 0)
        {
            sb.AppendLine("[Files]");
            foreach (var entry in internalFiles)
            {
                sb.Append('"').Append(entry.FullPath).Append("\" \"").Append(entry.BundlePath).AppendLine("\"");
            }
        }

        if (externalFiles.Count > 0)
        {
            if (sb.Length > 0)
            {
                sb.AppendLine();
            }

            sb.AppendLine("[ExternalPackages]");
            foreach (var entry in externalFiles)
            {
                sb.Append('"').Append(entry.FullPath).Append("\" \"").Append(entry.BundlePath).AppendLine("\"");
            }
        }

        File.WriteAllText(OutputMappingFile, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

        ResolvedPackages = entries.Select(e =>
        {
            TaskItem item = new TaskItem(e.FullPath);
            item.SetMetadata("BundlePath", e.BundlePath);
            item.SetMetadata("IsExternal", e.IsExternal ? "true" : "false");
            return (ITaskItem)item;
        }).ToArray();

        Log.LogMessage(MessageImportance.High, "  Hydrated PackagingLayout ({0} package(s)): {1}", entries.Count, OutputMappingFile);
        return true;
    }
}