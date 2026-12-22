// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using System.Xml;
using System.Xml.Linq;
using Microsoft.Build.Framework;
using MSBuildTask = Microsoft.Build.Utilities.Task;

namespace Shmuelie.MSBuild.MsixPackaging.Tasks;

/// <summary>
/// Injects deduplicated WinRT <c>InProcessServer</c> and <c>OutOfProcessServer</c>
/// <c>&lt;Extension&gt;</c> registrations into <c>AppxManifest.xml</c> from
/// <c>MsixWinRtServer</c> items.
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

    /// <inheritdoc />
    public override bool Execute()
    {
        if (WinRtServers is null || WinRtServers.Length == 0)
        {
            InjectedServerCount = 0;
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
        if (extensions is null)
        {
            extensions = new XElement(appx + "Extensions");
            packageRoot.Add(new XText(Environment.NewLine + "  "), extensions);
        }

        HashSet<string> existingClasses = new HashSet<string>(
            extensions.Descendants(appx + "ActivatableClass")
                .Select(e => e.Attribute("ActivatableClassId")?.Value)
                .Where(v => !string.IsNullOrEmpty(v))!,
            StringComparer.OrdinalIgnoreCase);

        int count = 0;
        foreach (ITaskItem server in WinRtServers)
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

        if (count > 0)
        {
            doc.Save(ManifestPath);
            Log.LogMessage(MessageImportance.High, "  Injected {0} WinRT server extension(s) into AppxManifest.xml", count);
        }

        InjectedServerCount = count;
        return !Log.HasLoggedErrors;
    }
}