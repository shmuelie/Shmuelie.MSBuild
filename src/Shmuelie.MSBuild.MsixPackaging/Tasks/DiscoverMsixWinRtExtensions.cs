// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Xml;
using System.Xml.Linq;
using Microsoft.Build.Framework;
using MSBuildTask = Microsoft.Build.Utilities.Task;

namespace Shmuelie.MSBuild.MsixPackaging.Tasks;

/// <summary>
/// Injects deduplicated WinRT <c>InProcessServer</c> and <c>OutOfProcessServer</c>
/// <c>&lt;Extension&gt;</c> registrations into <c>AppxManifest.xml</c> from explicit
/// <c>MsixWinRtServer</c> items and automatic <c>.winmd</c> metadata harvesting.
/// </summary>
public sealed class DiscoverMsixWinRtExtensions : MSBuildTask
{
    private const string AppxNamespace = "http://schemas.microsoft.com/appx/manifest/foundation/windows10";

    /// <summary>
    /// Gets or sets the path to the merged <c>AppxManifest.xml</c>.
    /// </summary>
    [Required]
    public string ManifestPath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the staged MSIX layout directory scanned for <c>.winmd</c> files when <see cref="HarvestWinmdRegistration"/> is enabled.
    /// </summary>
    public string? LayoutDir { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to automatically harvest WinRT activatable classes from <c>.winmd</c> files in <see cref="LayoutDir"/> (default <see langword="true"/>).
    /// </summary>
    public bool HarvestWinmdRegistration { get; set; } = true;

    /// <summary>
    /// Gets or sets optional <c>.winmd</c> file names or paths to exclude from automatic harvesting.
    /// </summary>
    public ITaskItem[]? SkipWinmdFiles { get; set; }

    /// <summary>
    /// Gets or sets <c>MsixWinRtServer</c> items describing in-process or out-of-process WinRT servers.
    /// Metadata: <c>ServerType</c> (<c>InProcess</c> or <c>OutOfProcess</c>), <c>Path</c> (DLL or EXE path relative to layout),
    /// <c>ActivatableClasses</c> (semicolon-separated class IDs), <c>ThreadingModel</c> (default <c>both</c>),
    /// and <c>Instancing</c> (for out-of-process, default <c>singleInstance</c>).
    /// </summary>
    public ITaskItem[]? WinRtServers { get; set; }

    /// <summary>
    /// Gets the number of WinRT server extensions injected into the manifest.
    /// </summary>
    [Output]
    public int InjectedServerCount { get; private set; }

    /// <summary>
    /// Gets the number of WinRT activatable classes automatically harvested from <c>.winmd</c> files.
    /// </summary>
    [Output]
    public int HarvestedClassCount { get; private set; }

    /// <inheritdoc />
    public override bool Execute()
    {
        bool hasExplicit = WinRtServers is { Length: > 0 };
        bool canHarvest = HarvestWinmdRegistration && !string.IsNullOrWhiteSpace(LayoutDir) && Directory.Exists(LayoutDir);
        if (!hasExplicit && !canHarvest)
        {
            InjectedServerCount = 0;
            HarvestedClassCount = 0;
            return true;
        }

        if (!File.Exists(ManifestPath))
        {
            Log.LogError("Manifest not found: '{0}'.", ManifestPath);
            return false;
        }

        XmlReaderSettings settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit };
        XDocument doc;
        using (XmlReader reader = XmlReader.Create(ManifestPath, settings))
        {
            doc = XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        }

        XNamespace appx = AppxNamespace;
        XElement? packageRoot = doc.Root;
        if (packageRoot is null)
        {
            return false;
        }

        XElement? extensions = packageRoot.Element(appx + "Extensions");
        HashSet<string> existingClasses = extensions is null
            ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(
                extensions.Descendants(appx + "ActivatableClass")
                    .Select(e => e.Attribute("ActivatableClassId")?.Value)
                    .Where(v => !string.IsNullOrEmpty(v))!,
                StringComparer.OrdinalIgnoreCase);

        int count = 0;
        int harvestedClasses = 0;

        if (hasExplicit)
        {
            foreach (ITaskItem server in WinRtServers!)
            {
                string serverName = server.ItemSpec?.Trim() ?? string.Empty;
                string serverType = server.GetMetadata("ServerType")?.Trim() ?? "InProcess";
                string path = server.GetMetadata("Path")?.Trim() ?? string.Empty;
                string classesRaw = server.GetMetadata("ActivatableClasses")?.Trim() ?? string.Empty;

                if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(classesRaw))
                {
                    Log.LogError("MsixWinRtServer '{0}' must specify both Path and ActivatableClasses metadata.", serverName);
                    return false;
                }

                string[] classIds = classesRaw
                    .Split([';', ','], StringSplitOptions.RemoveEmptyEntries)
                    .Select(c => c.Trim())
                    .Where(c => c.Length > 0 && existingClasses.Add(c))
                    .ToArray();

                if (classIds.Length == 0)
                {
                    continue;
                }

                extensions ??= EnsureExtensionsElement(packageRoot, appx);

                bool isOutOfProc = string.Equals(serverType, "OutOfProcess", StringComparison.OrdinalIgnoreCase);
                if (isOutOfProc)
                {
                    string instancing = server.GetMetadata("Instancing")?.Trim() ?? string.Empty;
                    if (instancing.Length == 0)
                    {
                        instancing = "singleInstance";
                    }

                    XElement oopServer = new XElement(
                        appx + "OutOfProcessServer",
                        new XAttribute("ServerName", serverName),
                        new XElement(appx + "Path", path),
                        new XElement(appx + "Instancing", instancing));

                    foreach (string classId in classIds)
                    {
                        oopServer.Add(new XElement(appx + "ActivatableClass", new XAttribute("ActivatableClassId", classId)));
                    }

                    extensions.Add(
                        new XText(Environment.NewLine + "    "),
                        new XElement(
                            appx + "Extension",
                            new XAttribute("Category", "windows.activatableClass.outOfProcessServer"),
                            oopServer));
                }
                else
                {
                    string threadingModel = server.GetMetadata("ThreadingModel")?.Trim() ?? string.Empty;
                    if (threadingModel.Length == 0)
                    {
                        threadingModel = "both";
                    }

                    XElement inProcServer = new XElement(
                        appx + "InProcessServer",
                        new XElement(appx + "Path", path));

                    foreach (string classId in classIds)
                    {
                        inProcServer.Add(
                            new XElement(
                                appx + "ActivatableClass",
                                new XAttribute("ActivatableClassId", classId),
                                new XAttribute("ThreadingModel", threadingModel)));
                    }

                    extensions.Add(
                        new XText(Environment.NewLine + "    "),
                        new XElement(
                            appx + "Extension",
                            new XAttribute("Category", "windows.activatableClass.inProcessServer"),
                            inProcServer));
                }

                count++;
            }
        }

        if (canHarvest)
        {
            HashSet<string> skipSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (SkipWinmdFiles is { Length: > 0 })
            {
                foreach (ITaskItem skip in SkipWinmdFiles)
                {
                    string v = skip.ItemSpec?.Trim() ?? string.Empty;
                    if (v.Length > 0)
                    {
                        skipSet.Add(v);
                        skipSet.Add(Path.GetFileName(v));
                    }
                }
            }

            string normalizedLayoutRoot = Path.GetFullPath(LayoutDir!).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            foreach (string winmdPath in Directory.EnumerateFiles(normalizedLayoutRoot, "*.winmd", SearchOption.AllDirectories)
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                string fileName = Path.GetFileName(winmdPath);
                if (string.Equals(fileName, "Windows.winmd", StringComparison.OrdinalIgnoreCase)
                    || fileName.StartsWith("Windows.Foundation.", StringComparison.OrdinalIgnoreCase)
                    || skipSet.Contains(fileName)
                    || skipSet.Contains(winmdPath))
                {
                    continue;
                }

                List<(string ClassId, string ThreadingModel)> discovered = HarvestWinmdClasses(winmdPath);
                List<(string ClassId, string ThreadingModel)> toAdd = discovered
                    .Where(c => existingClasses.Add(c.ClassId))
                    .ToList();
                if (toAdd.Count == 0)
                {
                    continue;
                }

                string implPath = ResolveImplementationPath(winmdPath, normalizedLayoutRoot);
                extensions ??= EnsureExtensionsElement(packageRoot, appx);

                XElement inProcServer = new XElement(
                    appx + "InProcessServer",
                    new XElement(appx + "Path", implPath));

                foreach ((string classId, string threadingModel) in toAdd)
                {
                    inProcServer.Add(
                        new XElement(
                            appx + "ActivatableClass",
                            new XAttribute("ActivatableClassId", classId),
                            new XAttribute("ThreadingModel", threadingModel)));
                    harvestedClasses++;
                }

                extensions.Add(
                    new XText(Environment.NewLine + "    "),
                    new XElement(
                        appx + "Extension",
                        new XAttribute("Category", "windows.activatableClass.inProcessServer"),
                        inProcServer));
                count++;
            }
        }

        if (count > 0)
        {
            doc.Save(ManifestPath);
            Log.LogMessage(MessageImportance.High, "  Injected {0} WinRT server extension(s) ({1} harvested class(es)) into AppxManifest.xml", count, harvestedClasses);
        }

        InjectedServerCount = count;
        HarvestedClassCount = harvestedClasses;
        return true;
    }

    internal static List<(string ClassId, string ThreadingModel)> HarvestWinmdClasses(string winmdPath)
    {
        List<(string ClassId, string ThreadingModel)> result = [];
        try
        {
            using FileStream fs = File.OpenRead(winmdPath);
            using PEReader peReader = new PEReader(fs);
            if (!peReader.HasMetadata)
            {
                return result;
            }

            MetadataReader reader = peReader.GetMetadataReader();
            foreach (TypeDefinitionHandle typeHandle in reader.TypeDefinitions)
            {
                TypeDefinition typeDef = reader.GetTypeDefinition(typeHandle);
                TypeAttributes attrs = typeDef.Attributes;

                bool isPublic = (attrs & TypeAttributes.VisibilityMask) == TypeAttributes.Public;
                bool isClass = (attrs & TypeAttributes.ClassSemanticsMask) == TypeAttributes.Class;
                bool isAbstract = (attrs & TypeAttributes.Abstract) != 0;
                if (!isPublic || !isClass || isAbstract)
                {
                    continue;
                }

                string typeName = reader.GetString(typeDef.Name);
                string typeNs = reader.GetString(typeDef.Namespace);
                if (string.IsNullOrEmpty(typeNs) || string.IsNullOrEmpty(typeName) || typeName == "<Module>")
                {
                    continue;
                }

                bool hasActivatableMarker = false;
                string threadingModel = "both";

                foreach (CustomAttributeHandle attrHandle in typeDef.GetCustomAttributes())
                {
                    CustomAttribute ca = reader.GetCustomAttribute(attrHandle);
                    string? attrFullName = GetCustomAttributeFullName(reader, ca);
                    if (attrFullName is null)
                    {
                        continue;
                    }

                    if (attrFullName is "Windows.Foundation.Metadata.ActivatableAttribute"
                        or "Windows.Foundation.Metadata.StaticAttribute"
                        or "Windows.Foundation.Metadata.ComposableAttribute")
                    {
                        hasActivatableMarker = true;
                    }
                    else if (attrFullName == "Windows.Foundation.Metadata.ThreadingAttribute")
                    {
                        threadingModel = TryReadThreadingModel(reader, ca) ?? "both";
                    }
                }

                bool isWinRtType = (attrs & TypeAttributes.WindowsRuntime) != 0;
                if (hasActivatableMarker || isWinRtType)
                {
                    result.Add(($"{typeNs}.{typeName}", threadingModel));
                }
            }
        }
        catch (Exception)
        {
            // Non-metadata or malformed winmd file; skip gracefully.
        }

        return result;
    }

    private static string ResolveImplementationPath(string winmdPath, string normalizedLayoutRoot)
    {
        string siblingDll = Path.ChangeExtension(winmdPath, ".dll");
        if (File.Exists(siblingDll))
        {
            return MakeRelativeLayoutPath(siblingDll, normalizedLayoutRoot);
        }

        // Managed WinRT components (.winmd with IL implementation) use CLRHost.dll
        return "CLRHost.dll";
    }

    private static string MakeRelativeLayoutPath(string fullPath, string normalizedLayoutRoot)
    {
        string full = Path.GetFullPath(fullPath);
        if (full.StartsWith(normalizedLayoutRoot, StringComparison.OrdinalIgnoreCase))
        {
            return full.Substring(normalizedLayoutRoot.Length)
                .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                .Replace('/', '\\');
        }

        return Path.GetFileName(full);
    }

    private static string? GetCustomAttributeFullName(MetadataReader reader, CustomAttribute ca)
    {
        EntityHandle ctor = ca.Constructor;
        if (ctor.Kind == HandleKind.MemberReference)
        {
            MemberReference mr = reader.GetMemberReference((MemberReferenceHandle)ctor);
            if (mr.Parent.Kind == HandleKind.TypeReference)
            {
                TypeReference tr = reader.GetTypeReference((TypeReferenceHandle)mr.Parent);
                return $"{reader.GetString(tr.Namespace)}.{reader.GetString(tr.Name)}";
            }

            if (mr.Parent.Kind == HandleKind.TypeDefinition)
            {
                TypeDefinition td = reader.GetTypeDefinition((TypeDefinitionHandle)mr.Parent);
                return $"{reader.GetString(td.Namespace)}.{reader.GetString(td.Name)}";
            }
        }
        else if (ctor.Kind == HandleKind.MethodDefinition)
        {
            MethodDefinition md = reader.GetMethodDefinition((MethodDefinitionHandle)ctor);
            TypeDefinition td = reader.GetTypeDefinition(md.GetDeclaringType());
            return $"{reader.GetString(td.Namespace)}.{reader.GetString(td.Name)}";
        }

        return null;
    }

    private static string? TryReadThreadingModel(MetadataReader reader, CustomAttribute ca)
    {
        try
        {
            BlobReader blob = reader.GetBlobReader(ca.Value);
            if (blob.RemainingBytes < 6)
            {
                return null;
            }

            ushort prolog = blob.ReadUInt16();
            if (prolog != 1)
            {
                return null;
            }

            int model = blob.ReadInt32();
            return model switch
            {
                1 => "STA",
                2 => "MTA",
                3 => "both",
                _ => "both",
            };
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static XElement EnsureExtensionsElement(XElement packageRoot, XNamespace appx)
    {
        XElement? extensions = packageRoot.Element(appx + "Extensions");
        if (extensions is null)
        {
            extensions = new XElement(appx + "Extensions");
            packageRoot.Add(new XText(Environment.NewLine + "  "), extensions);
        }

        return extensions;
    }
}