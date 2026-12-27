// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using MSBuildTask = Microsoft.Build.Utilities.Task;

namespace Shmuelie.MSBuild.MsixPackaging.Tasks;

/// <summary>
/// Discovers MSIX framework package dependencies from referenced projects' NuGet
/// assets and explicit <c>MsixFrameworkPackage</c>/<c>MsixFrameworkDependency</c> items,
/// injects deduplicated <c>&lt;PackageDependency&gt;</c> elements into <c>AppxManifest.xml</c>,
/// and stages architecture-matched framework packages under <c>Dependencies\&lt;arch&gt;\</c>.
/// </summary>
public sealed class ResolveMsixFrameworkDependencies : MSBuildTask
{
    private const string AppxNamespace = "http://schemas.microsoft.com/appx/manifest/foundation/windows10";

    private static readonly Regex PackageFolderPattern = new Regex(
        @"""packageFolders""\s*:\s*\{(?<body>[^}]*)\}",
        RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.CultureInvariant);

    private static readonly Regex LibrariesBlockPattern = new Regex(
        @"""libraries""\s*:\s*\{(?<body>.*)\}\s*,\s*""projectFileDependencyGroups""",
        RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.CultureInvariant);

    private static readonly Regex JsonStringKeyPattern = new Regex(
        @"""([^""]+)""\s*:\s*\{",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex LibraryPathPattern = new Regex(
        @"""path""\s*:\s*""([^""]+)""",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>
    /// Gets or sets referenced project items whose NuGet <c>project.assets.json</c> files are scanned for MSIX framework packages.
    /// </summary>
    public ITaskItem[]? ProjectReferences { get; set; }

    /// <summary>
    /// Gets or sets explicit <c>MsixFrameworkPackage</c> items pointing to <c>.msix</c> or <c>.appx</c> files.
    /// </summary>
    public ITaskItem[]? ExplicitFrameworkPackages { get; set; }

    /// <summary>
    /// Gets or sets explicit metadata-only <c>MsixFrameworkDependency</c> items (<c>Identity</c> = Name, <c>MinVersion</c>, <c>Publisher</c>).
    /// </summary>
    public ITaskItem[]? ExplicitFrameworkDependencies { get; set; }

    /// <summary>
    /// Gets or sets the target processor architecture (for example <c>x64</c>, <c>x86</c>, <c>arm64</c>) used to filter framework packages.
    /// </summary>
    public string? TargetArchitecture { get; set; }

    /// <summary>
    /// Gets or sets the path to the merged <c>AppxManifest.xml</c> to inject deduplicated <c>&lt;PackageDependency&gt;</c> elements into.
    /// </summary>
    public string? ManifestPath { get; set; }

    /// <summary>
    /// Gets or sets the directory where framework packages are staged (under <c>&lt;arch&gt;\</c> subdirectories).
    /// </summary>
    public string? DependenciesOutputDir { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to copy discovered framework <c>.msix</c>/<c>.appx</c> packages into <see cref="DependenciesOutputDir"/>.
    /// </summary>
    public bool StageFrameworkPackages { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether automatic discovery from referenced projects' <c>project.assets.json</c> is enabled.
    /// </summary>
    public bool AutoDiscoverFromReferences { get; set; } = true;

    /// <summary>
    /// Gets or sets a value indicating whether to discover VCLibs and Windows Extension SDK framework packages for native <c>.vcxproj</c> and <c>SDKReference</c> projects (default <see langword="true"/>).
    /// </summary>
    public bool AutoDiscoverExtensionSdks { get; set; } = true;

    /// <summary>
    /// Gets or sets the build configuration (<c>Debug</c> or <c>Release</c>) used when selecting Retail vs. Debug Extension SDK packages.
    /// </summary>
    public string? Configuration { get; set; }

    /// <summary>
    /// Gets or sets optional semicolon-separated Extension SDK root directories (defaults to <c>ProgramFiles(x86)\Microsoft SDKs\Windows Kits\10\ExtensionSDKs</c> on Windows).
    /// </summary>
    public string? ExtensionSdkRoots { get; set; }

    /// <summary>
    /// Gets or sets additional framework package files resolved upstream (for example via <c>WinAppSdkGetFrameworkSdkPackages</c>).
    /// </summary>
    public ITaskItem[]? AdditionalFrameworkPackages { get; set; }

    /// <summary>
    /// Gets the deduplicated resolved framework dependency items.
    /// </summary>
    [Output]
    public ITaskItem[] ResolvedDependencies { get; private set; } = [];

    /// <summary>
    /// Gets the staged framework package file paths copied to <see cref="DependenciesOutputDir"/>.
    /// </summary>
    [Output]
    public ITaskItem[] StagedPackageFiles { get; private set; } = [];

    /// <inheritdoc />
    public override bool Execute()
    {
        string targetArch = NormalizeArchitecture(TargetArchitecture);
        Dictionary<string, FrameworkDep> byName = new Dictionary<string, FrameworkDep>(StringComparer.OrdinalIgnoreCase);

        if (AutoDiscoverFromReferences && ProjectReferences is { Length: > 0 })
        {
            foreach (string pkgPath in DiscoverFrameworkPackagesFromReferences(ProjectReferences))
            {
                TryAddPackageFile(byName, pkgPath, explicitUri: null, targetArch);
            }
        }

        if (AutoDiscoverExtensionSdks && ProjectReferences is { Length: > 0 })
        {
            foreach (string pkgPath in DiscoverExtensionSdkFrameworkPackages(ProjectReferences, targetArch))
            {
                TryAddPackageFile(byName, pkgPath, explicitUri: null, targetArch);
            }
        }

        if (AdditionalFrameworkPackages is { Length: > 0 })
        {
            foreach (ITaskItem item in AdditionalFrameworkPackages)
            {
                string pkgPath = item.ItemSpec;
                if (File.Exists(pkgPath))
                {
                    TryAddPackageFile(byName, pkgPath, explicitUri: null, targetArch);
                }
            }
        }

        if (ExplicitFrameworkPackages is { Length: > 0 })
        {
            foreach (ITaskItem item in ExplicitFrameworkPackages)
            {
                string pkgPath = item.ItemSpec;
                if (!File.Exists(pkgPath))
                {
                    Log.LogError("Explicit MsixFrameworkPackage not found: '{0}'.", pkgPath);
                    return false;
                }

                string? uri = item.GetMetadata("Uri");
                TryAddPackageFile(byName, pkgPath, string.IsNullOrWhiteSpace(uri) ? null : uri.Trim(), targetArch);
            }
        }

        if (ExplicitFrameworkDependencies is { Length: > 0 })
        {
            foreach (ITaskItem item in ExplicitFrameworkDependencies)
            {
                string name = item.ItemSpec?.Trim() ?? string.Empty;
                string minVersion = item.GetMetadata("MinVersion")?.Trim() ?? string.Empty;
                string publisher = item.GetMetadata("Publisher")?.Trim() ?? string.Empty;
                if (name.Length == 0 || minVersion.Length == 0 || publisher.Length == 0)
                {
                    Log.LogError("MsixFrameworkDependency '{0}' must specify Name (Include), MinVersion, and Publisher metadata.", item.ItemSpec);
                    return false;
                }

                MergeDependency(byName, new FrameworkDep(name, minVersion, publisher, targetArch, packagePath: null, uri: null));
            }
        }

        List<ITaskItem> resolvedItems = new List<ITaskItem>();
        List<ITaskItem> stagedFiles = new List<ITaskItem>();

        foreach (FrameworkDep dep in byName.Values.OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase))
        {
            string? stagedPath = null;
            if (StageFrameworkPackages && !string.IsNullOrWhiteSpace(DependenciesOutputDir) && !string.IsNullOrEmpty(dep.PackagePath) && File.Exists(dep.PackagePath))
            {
                string archFolder = string.IsNullOrEmpty(dep.Architecture) ? (string.IsNullOrEmpty(targetArch) ? "neutral" : targetArch) : dep.Architecture;
                string destDir = Path.Combine(DependenciesOutputDir!, archFolder);
                Directory.CreateDirectory(destDir);
                stagedPath = Path.Combine(destDir, Path.GetFileName(dep.PackagePath)!);
                CopyIfChanged(dep.PackagePath!, stagedPath);
                stagedFiles.Add(new TaskItem(stagedPath));
            }

            TaskItem item = new TaskItem(dep.Name);
            item.SetMetadata("Name", dep.Name);
            item.SetMetadata("MinVersion", dep.MinVersion);
            item.SetMetadata("Publisher", dep.Publisher);
            item.SetMetadata("ProcessorArchitecture", dep.Architecture);
            if (!string.IsNullOrEmpty(dep.PackagePath))
            {
                item.SetMetadata("PackagePath", dep.PackagePath!);
                item.SetMetadata("PackageFileName", Path.GetFileName(dep.PackagePath)!);
            }

            if (!string.IsNullOrEmpty(stagedPath))
            {
                item.SetMetadata("StagedPath", stagedPath!);
            }

            if (!string.IsNullOrEmpty(dep.Uri))
            {
                item.SetMetadata("Uri", dep.Uri!);
            }

            resolvedItems.Add(item);
        }

        if (byName.Count > 0 && !string.IsNullOrWhiteSpace(ManifestPath) && File.Exists(ManifestPath))
        {
            InjectPackageDependenciesIntoManifest(ManifestPath!, byName.Values);
        }

        ResolvedDependencies = resolvedItems.ToArray();
        StagedPackageFiles = stagedFiles.ToArray();
        return !Log.HasLoggedErrors;
    }

    internal static bool TryReadPackageIdentity(string msixPath, out string name, out string publisher, out string version, out string architecture)
    {
        name = string.Empty;
        publisher = string.Empty;
        version = string.Empty;
        architecture = string.Empty;

        try
        {
            using ZipArchive zip = ZipFile.OpenRead(msixPath);
            ZipArchiveEntry? entry = zip.Entries.FirstOrDefault(e =>
                string.Equals(e.FullName, "AppxManifest.xml", StringComparison.OrdinalIgnoreCase));
            if (entry is null)
            {
                return false;
            }

            XmlReaderSettings settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit };
            using Stream stream = entry.Open();
            using XmlReader reader = XmlReader.Create(stream, settings);
            XDocument doc = XDocument.Load(reader);
            XNamespace appx = AppxNamespace;
            XElement? identity = doc.Descendants(appx + "Identity").FirstOrDefault()
                ?? doc.Descendants().FirstOrDefault(e => string.Equals(e.Name.LocalName, "Identity", StringComparison.Ordinal));
            if (identity is null)
            {
                return false;
            }

            name = identity.Attribute("Name")?.Value?.Trim() ?? string.Empty;
            publisher = identity.Attribute("Publisher")?.Value?.Trim() ?? string.Empty;
            version = identity.Attribute("Version")?.Value?.Trim() ?? string.Empty;
            architecture = NormalizeArchitecture(identity.Attribute("ProcessorArchitecture")?.Value);
            return name.Length > 0 && publisher.Length > 0 && version.Length > 0;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private IEnumerable<string> DiscoverFrameworkPackagesFromReferences(ITaskItem[] references)
    {
        HashSet<string> discovered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (ITaskItem reference in references)
        {
            string? projectDir = Path.GetDirectoryName(reference.GetMetadata("FullPath"));
            if (string.IsNullOrEmpty(projectDir))
            {
                projectDir = Path.GetDirectoryName(reference.ItemSpec);
            }

            if (string.IsNullOrEmpty(projectDir))
            {
                continue;
            }

            string assetsPath = Path.Combine(projectDir, "obj", "project.assets.json");
            if (!File.Exists(assetsPath))
            {
                continue;
            }

            string json = File.ReadAllText(assetsPath);
            List<string> packageFolders = ExtractPackageFolders(json);
            if (packageFolders.Count == 0)
            {
                continue;
            }

            foreach (string libRelPath in ExtractLibraryRelativePaths(json))
            {
                if (libRelPath.IndexOf("windowsappsdk", StringComparison.OrdinalIgnoreCase) < 0
                    && libRelPath.IndexOf("vclibs", StringComparison.OrdinalIgnoreCase) < 0
                    && libRelPath.IndexOf("appxframework", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                foreach (string folder in packageFolders)
                {
                    string pkgRoot = Path.Combine(folder, libRelPath.Replace('/', Path.DirectorySeparatorChar));
                    string msixDir = Path.Combine(pkgRoot, "tools", "MSIX");
                    if (!Directory.Exists(msixDir))
                    {
                        continue;
                    }

                    foreach (string file in Directory.EnumerateFiles(msixDir, "*.msix", SearchOption.AllDirectories)
                        .Concat(Directory.EnumerateFiles(msixDir, "*.appx", SearchOption.AllDirectories)))
                    {
                        discovered.Add(file);
                    }
                }
            }
        }

        return discovered;
    }

    private IEnumerable<string> DiscoverExtensionSdkFrameworkPackages(ITaskItem[] references, string targetArch)
    {
        List<string> roots = ResolveExtensionSdkRoots();
        if (roots.Count == 0)
        {
            yield break;
        }

        string flavor = string.Equals(Configuration?.Trim(), "Debug", StringComparison.OrdinalIgnoreCase) ? "Debug" : "Retail";
        HashSet<(string SdkName, string SdkVersion)> requestedSdks = [];

        foreach (ITaskItem reference in references)
        {
            string projPath = reference.GetMetadata("FullPath");
            if (string.IsNullOrWhiteSpace(projPath) || !File.Exists(projPath))
            {
                projPath = reference.ItemSpec;
            }

            if (string.IsNullOrWhiteSpace(projPath) || !File.Exists(projPath))
            {
                continue;
            }

            bool isVcxproj = string.Equals(Path.GetExtension(projPath), ".vcxproj", StringComparison.OrdinalIgnoreCase);
            string text;
            try
            {
                text = File.ReadAllText(projPath);
            }
            catch (Exception)
            {
                continue;
            }

            // Explicit <SDKReference Include="Name, Version=X.Y" />
            foreach (Match m in Regex.Matches(text, @"<SDKReference\b[^>]*\bInclude\s*=\s*""([^""]+)""", RegexOptions.IgnoreCase))
            {
                string raw = m.Groups[1].Value;
                string[] parts = raw.Split(',');
                string sdkName = parts[0].Trim();
                string sdkVer = "14.0";
                foreach (string part in parts.Skip(1))
                {
                    int eq = part.IndexOf('=');
                    if (eq > 0 && part.Substring(0, eq).Trim().Equals("Version", StringComparison.OrdinalIgnoreCase))
                    {
                        sdkVer = part.Substring(eq + 1).Trim();
                    }
                }

                if (sdkName.Length > 0)
                {
                    requestedSdks.Add((sdkName, sdkVer));
                }
            }

            // Native .vcxproj projects with modern v14x toolsets require Microsoft.VCLibs.Desktop 14.0
            if (isVcxproj && Regex.IsMatch(text, @"<PlatformToolset>\s*v14[0-9]\s*</PlatformToolset>", RegexOptions.IgnoreCase))
            {
                requestedSdks.Add(("Microsoft.VCLibs.Desktop", "14.0"));
                requestedSdks.Add(("Microsoft.VCLibs", "14.0"));
            }
        }

        if (requestedSdks.Count == 0)
        {
            yield break;
        }

        HashSet<string> yielded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach ((string sdkName, string sdkVer) in requestedSdks)
        {
            foreach (string root in roots)
            {
                string appxBase = Path.Combine(root, sdkName, sdkVer, "AppX");
                if (!Directory.Exists(appxBase))
                {
                    continue;
                }

                string flavorDir = Path.Combine(appxBase, flavor);
                if (!Directory.Exists(flavorDir))
                {
                    flavorDir = Path.Combine(appxBase, "Retail");
                }

                if (!Directory.Exists(flavorDir))
                {
                    continue;
                }

                string searchDir = !string.IsNullOrEmpty(targetArch) && Directory.Exists(Path.Combine(flavorDir, targetArch))
                    ? Path.Combine(flavorDir, targetArch)
                    : flavorDir;

                foreach (string file in Directory.EnumerateFiles(searchDir, "*.appx", SearchOption.AllDirectories)
                    .Concat(Directory.EnumerateFiles(searchDir, "*.msix", SearchOption.AllDirectories)))
                {
                    if (yielded.Add(file))
                    {
                        yield return file;
                    }
                }
            }
        }
    }

    private List<string> ResolveExtensionSdkRoots()
    {
        List<string> roots = [];
        if (!string.IsNullOrWhiteSpace(ExtensionSdkRoots))
        {
            foreach (string r in ExtensionSdkRoots!.Split([';'], StringSplitOptions.RemoveEmptyEntries))
            {
                string trimmed = r.Trim();
                if (trimmed.Length > 0 && Directory.Exists(trimmed))
                {
                    roots.Add(trimmed);
                }
            }

            return roots;
        }

        string programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        if (!string.IsNullOrEmpty(programFilesX86))
        {
            string defaultRoot = Path.Combine(programFilesX86, "Microsoft SDKs", "Windows Kits", "10", "ExtensionSDKs");
            if (Directory.Exists(defaultRoot))
            {
                roots.Add(defaultRoot);
            }
        }

        return roots;
    }

    private static List<string> ExtractPackageFolders(string assetsJson)
    {
        List<string> result = new List<string>();
        Match block = PackageFolderPattern.Match(assetsJson);
        if (!block.Success)
        {
            return result;
        }

        foreach (Match m in JsonStringKeyPattern.Matches(block.Groups["body"].Value))
        {
            string unescaped = m.Groups[1].Value.Replace(@"\\", @"\");
            if (Directory.Exists(unescaped))
            {
                result.Add(unescaped);
            }
        }

        return result;
    }

    private static IEnumerable<string> ExtractLibraryRelativePaths(string assetsJson)
    {
        Match block = LibrariesBlockPattern.Match(assetsJson);
        if (!block.Success)
        {
            yield break;
        }

        foreach (Match m in LibraryPathPattern.Matches(block.Groups["body"].Value))
        {
            yield return m.Groups[1].Value;
        }
    }

    private void TryAddPackageFile(Dictionary<string, FrameworkDep> byName, string pkgPath, string? explicitUri, string targetArch)
    {
        if (!TryReadPackageIdentity(pkgPath, out string name, out string publisher, out string version, out string arch))
        {
            Log.LogWarning("Skipping framework package '{0}' because its AppxManifest.xml Identity could not be read.", pkgPath);
            return;
        }

        if (!string.IsNullOrEmpty(targetArch)
            && !string.IsNullOrEmpty(arch)
            && !string.Equals(arch, "neutral", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(arch, targetArch, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        MergeDependency(byName, new FrameworkDep(name, version, publisher, arch, pkgPath, explicitUri));
    }

    private static void MergeDependency(Dictionary<string, FrameworkDep> byName, FrameworkDep incoming)
    {
        if (!byName.TryGetValue(incoming.Name, out FrameworkDep? existing))
        {
            byName[incoming.Name] = incoming;
            return;
        }

        bool incomingNewer = Version.TryParse(incoming.MinVersion, out Version? vIn)
            && Version.TryParse(existing.MinVersion, out Version? vEx)
            && vIn > vEx;

        if (incomingNewer || (existing.PackagePath is null && incoming.PackagePath is not null))
        {
            byName[incoming.Name] = new FrameworkDep(
                incoming.Name,
                incomingNewer ? incoming.MinVersion : existing.MinVersion,
                incoming.Publisher,
                string.IsNullOrEmpty(incoming.Architecture) ? existing.Architecture : incoming.Architecture,
                incoming.PackagePath ?? existing.PackagePath,
                incoming.Uri ?? existing.Uri);
        }
    }

    private void InjectPackageDependenciesIntoManifest(string manifestPath, IEnumerable<FrameworkDep> dependencies)
    {
        XmlReaderSettings settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit };
        XDocument doc;
        using (XmlReader reader = XmlReader.Create(manifestPath, settings))
        {
            doc = XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        }

        XNamespace appx = AppxNamespace;
        XElement? dependenciesElement = doc.Descendants(appx + "Dependencies").FirstOrDefault();
        if (dependenciesElement is null)
        {
            return;
        }

        bool changed = false;
        foreach (FrameworkDep dep in dependencies.OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase))
        {
            XElement? existing = dependenciesElement.Elements(appx + "PackageDependency")
                .FirstOrDefault(e => string.Equals(e.Attribute("Name")?.Value, dep.Name, StringComparison.OrdinalIgnoreCase));

            if (existing is null)
            {
                dependenciesElement.Add(
                    new XText(Environment.NewLine + "    "),
                    new XElement(
                        appx + "PackageDependency",
                        new XAttribute("Name", dep.Name),
                        new XAttribute("MinVersion", dep.MinVersion),
                        new XAttribute("Publisher", dep.Publisher)));
                changed = true;
            }
            else if (Version.TryParse(dep.MinVersion, out Version? vNew)
                && Version.TryParse(existing.Attribute("MinVersion")?.Value, out Version? vOld)
                && vNew > vOld)
            {
                existing.SetAttributeValue("MinVersion", dep.MinVersion);
                changed = true;
            }
        }

        if (changed)
        {
            doc.Save(manifestPath);
            Log.LogMessage(MessageImportance.High, "  Injected framework PackageDependency entries into AppxManifest.xml");
        }
    }

    private static void CopyIfChanged(string sourcePath, string destPath)
    {
        FileInfo src = new FileInfo(sourcePath);
        FileInfo dst = new FileInfo(destPath);
        if (dst.Exists && dst.Length == src.Length && dst.LastWriteTimeUtc == src.LastWriteTimeUtc)
        {
            return;
        }

        File.Copy(sourcePath, destPath, overwrite: true);
    }

    private static string NormalizeArchitecture(string? arch)
    {
        return string.IsNullOrWhiteSpace(arch) ? string.Empty : arch!.Trim().ToLowerInvariant();
    }

    private sealed class FrameworkDep
    {
        public FrameworkDep(string name, string minVersion, string publisher, string architecture, string? packagePath, string? uri)
        {
            Name = name;
            MinVersion = minVersion;
            Publisher = publisher;
            Architecture = architecture;
            PackagePath = packagePath;
            Uri = uri;
        }

        public string Name { get; }

        public string MinVersion { get; }

        public string Publisher { get; }

        public string Architecture { get; }

        public string? PackagePath { get; }

        public string? Uri { get; }
    }
}