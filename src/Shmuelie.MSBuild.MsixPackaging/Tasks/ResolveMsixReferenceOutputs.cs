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
/// Resolves UWP (<c>UAP</c>) <c>.build.appxrecipe</c> payload files and cross-project
/// <c>TargetPlatformMinVersion</c> checks, deduplicates overlapping layout payloads across
/// referenced projects, and optionally synthesizes a default <c>&lt;Application&gt;</c>
/// fragment for <c>MsixEntryPointProject</c> when no <c>AppxFragment.xml</c> is present.
/// </summary>
public sealed class ResolveMsixReferenceOutputs : MSBuildTask
{
    private const string AppxNamespace = "http://schemas.microsoft.com/appx/manifest/foundation/windows10";

    /// <summary>
    /// Gets or sets UWP <c>.build.appxrecipe</c> file paths discovered from referenced projects.
    /// </summary>
    public ITaskItem[]? AppxRecipeFiles { get; set; }

    /// <summary>
    /// Gets or sets candidate payload files (with <c>PackagePath</c> metadata) to deduplicate.
    /// </summary>
    public ITaskItem[]? CandidatePayloadFiles { get; set; }

    /// <summary>
    /// Gets or sets the main package's <c>TargetDeviceFamily/@MinVersion</c> (or <c>AppxManifest.xml</c> path) used to validate referenced UWP <c>TargetPlatformMinVersion</c>.
    /// </summary>
    public string? MainTargetPlatformMinVersion { get; set; }

    /// <summary>
    /// Gets or sets the staged MSIX layout directory.
    /// </summary>
    public string? LayoutDir { get; set; }

    /// <summary>
    /// Gets or sets the optional entry-point project directory used when synthesizing a default <c>AppxFragment.xml</c>.
    /// </summary>
    public string? EntryPointProjectPath { get; set; }

    /// <summary>
    /// Gets or sets the entry-point project's <c>LayoutDir</c> metadata.
    /// </summary>
    public string? EntryPointLayoutDir { get; set; }

    /// <summary>
    /// Gets or sets the optional trust level (<c>fullTrust</c> or <c>mediumIL</c>) used when synthesizing an entry-point fragment.
    /// </summary>
    public string? EntryPointTrustLevel { get; set; }

    /// <summary>
    /// Gets or sets the output file path for a synthesized <c>AppxFragment.xml</c> when no explicit fragment exists.
    /// </summary>
    public string? SynthesizedFragmentOutputPath { get; set; }

    /// <summary>
    /// Gets payload files extracted from <see cref="AppxRecipeFiles"/> (with <c>PackagePath</c> metadata, excluding colliding root <c>resources.pri</c>).
    /// </summary>
    [Output]
    public ITaskItem[] RecipePayloadFiles { get; private set; } = [];

    /// <summary>
    /// Gets additional manifests discovered from <see cref="AppxRecipeFiles"/>.
    /// </summary>
    [Output]
    public ITaskItem[] AdditionalManifests { get; private set; } = [];

    /// <summary>
    /// Gets deduplicated payload files from <see cref="CandidatePayloadFiles"/>.
    /// </summary>
    [Output]
    public ITaskItem[] DeduplicatedPayloadFiles { get; private set; } = [];

    /// <summary>
    /// Gets the path to the synthesized entry-point fragment, if one was generated.
    /// </summary>
    [Output]
    public string SynthesizedFragmentPath { get; private set; } = string.Empty;

    /// <inheritdoc />
    public override bool Execute()
    {
        List<ITaskItem> recipeFiles = [];
        List<ITaskItem> additionalManifests = [];
        Version? mainMinVer = TryParseVersion(MainTargetPlatformMinVersion);

        if (AppxRecipeFiles is { Length: > 0 })
        {
            foreach (ITaskItem recipeItem in AppxRecipeFiles)
            {
                string recipePath = recipeItem.ItemSpec;
                if (string.IsNullOrWhiteSpace(recipePath) || !File.Exists(recipePath))
                {
                    continue;
                }

                ParseAppxRecipe(recipePath, mainMinVer, recipeFiles, additionalManifests);
            }
        }

        RecipePayloadFiles = recipeFiles.ToArray();
        AdditionalManifests = additionalManifests.ToArray();

        if (CandidatePayloadFiles is { Length: > 0 })
        {
            DeduplicatedPayloadFiles = DeduplicatePayloads(CandidatePayloadFiles);
        }

        if (!string.IsNullOrWhiteSpace(SynthesizedFragmentOutputPath)
            && !string.IsNullOrWhiteSpace(LayoutDir)
            && Directory.Exists(LayoutDir))
        {
            SynthesizedFragmentPath = TrySynthesizeEntryPointFragment(
                LayoutDir!,
                EntryPointProjectPath,
                EntryPointLayoutDir,
                EntryPointTrustLevel,
                SynthesizedFragmentOutputPath!) ?? string.Empty;
        }

        return !Log.HasLoggedErrors;
    }

    private void ParseAppxRecipe(
        string recipePath,
        Version? mainMinVer,
        List<ITaskItem> recipeFiles,
        List<ITaskItem> additionalManifests)
    {
        XDocument doc;
        try
        {
            XmlReaderSettings settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit };
            using XmlReader reader = XmlReader.Create(recipePath, settings);
            doc = XDocument.Load(reader);
        }
        catch (XmlException ex)
        {
            Log.LogWarning("Could not parse UWP recipe '{0}': {1}", recipePath, ex.Message);
            return;
        }

        string recipeDir = Path.GetDirectoryName(Path.GetFullPath(recipePath)) ?? string.Empty;
        string? refMinVerStr = doc.Descendants()
            .FirstOrDefault(e => string.Equals(e.Name.LocalName, "TargetPlatformMinVersion", StringComparison.Ordinal))
            ?.Value?.Trim();

        Version? refMinVer = TryParseVersion(refMinVerStr);
        if (mainMinVer is not null && refMinVer is not null && refMinVer > mainMinVer)
        {
            Log.LogError(
                "Referenced UWP recipe '{0}' requires TargetPlatformMinVersion '{1}', which is higher than the main package MinVersion '{2}'.",
                recipePath,
                refMinVer,
                mainMinVer);
            return;
        }

        foreach (XElement manifestEl in doc.Descendants().Where(e => string.Equals(e.Name.LocalName, "AppxManifest", StringComparison.Ordinal)))
        {
            string? include = manifestEl.Attribute("Include")?.Value?.Trim();
            if (string.IsNullOrEmpty(include))
            {
                continue;
            }

            string fullManifest = Path.IsPathRooted(include!) ? include! : Path.GetFullPath(Path.Combine(recipeDir, include!));
            if (File.Exists(fullManifest))
            {
                additionalManifests.Add(new TaskItem(fullManifest));
            }
        }

        foreach (XElement fileEl in doc.Descendants().Where(e => string.Equals(e.Name.LocalName, "AppxPackagedFile", StringComparison.Ordinal)))
        {
            string? include = fileEl.Attribute("Include")?.Value?.Trim();
            if (string.IsNullOrEmpty(include))
            {
                continue;
            }

            string fullSrc = Path.IsPathRooted(include!) ? include! : Path.GetFullPath(Path.Combine(recipeDir, include!));
            if (!File.Exists(fullSrc))
            {
                continue;
            }

            string pkgPath = fileEl.Elements()
                .FirstOrDefault(e => string.Equals(e.Name.LocalName, "PackagePath", StringComparison.Ordinal))
                ?.Value?.Trim()
                ?? Path.GetFileName(fullSrc);

            // Skip colliding sub-project root resources.pri so MakePri merges referenced .pri files cleanly.
            if (string.Equals(pkgPath.Replace('/', '\\'), "resources.pri", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            TaskItem item = new TaskItem(fullSrc);
            item.SetMetadata("PackagePath", pkgPath);
            recipeFiles.Add(item);
        }
    }

    private ITaskItem[] DeduplicatePayloads(ITaskItem[] candidates)
    {
        Dictionary<string, ITaskItem> byPackagePath = new Dictionary<string, ITaskItem>(StringComparer.OrdinalIgnoreCase);
        List<ITaskItem> ordered = [];

        foreach (ITaskItem candidate in candidates)
        {
            string pkgPath = candidate.GetMetadata("PackagePath")?.Trim() ?? string.Empty;
            if (pkgPath.Length == 0)
            {
                pkgPath = Path.GetFileName(candidate.ItemSpec);
            }

            string normalizedKey = pkgPath.Replace('/', '\\').TrimStart('\\');
            if (!byPackagePath.TryGetValue(normalizedKey, out ITaskItem? existing))
            {
                byPackagePath[normalizedKey] = candidate;
                ordered.Add(candidate);
                continue;
            }

            string existingFull = Path.GetFullPath(existing.ItemSpec);
            string candidateFull = Path.GetFullPath(candidate.ItemSpec);
            if (!string.Equals(existingFull, candidateFull, StringComparison.OrdinalIgnoreCase))
            {
                Log.LogWarning(
                    null,
                    "SHMX1022",
                    null,
                    candidate.ItemSpec,
                    0,
                    0,
                    0,
                    0,
                    "Duplicate payload target path '{0}' from '{1}' and '{2}'; keeping first entry.",
                    normalizedKey,
                    existingFull,
                    candidateFull);
            }
        }

        return ordered.ToArray();
    }

    private string? TrySynthesizeEntryPointFragment(
        string layoutDir,
        string? entryPointProjectPath,
        string? entryPointLayoutDir,
        string? trustLevel,
        string outputPath)
    {
        string normalizedLayout = Path.GetFullPath(layoutDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string searchRoot = string.IsNullOrWhiteSpace(entryPointLayoutDir) || entryPointLayoutDir!.Trim() == "."
            ? normalizedLayout
            : Path.Combine(normalizedLayout, entryPointLayoutDir.Trim());

        if (!Directory.Exists(searchRoot))
        {
            return null;
        }

        string preferredName = string.IsNullOrWhiteSpace(entryPointProjectPath)
            ? string.Empty
            : Path.GetFileNameWithoutExtension(
                entryPointProjectPath!
                    .Replace('\\', Path.DirectorySeparatorChar)
                    .Replace('/', Path.DirectorySeparatorChar));

        string? exePath = null;
        if (preferredName.Length > 0)
        {
            string exact = Path.Combine(searchRoot, preferredName + ".exe");
            if (File.Exists(exact))
            {
                exePath = exact;
            }
        }

        exePath ??= Directory.EnumerateFiles(searchRoot, "*.exe", SearchOption.TopDirectoryOnly)
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();

        if (exePath is null)
        {
            return null;
        }

        string relExe = exePath.Substring(normalizedLayout.Length)
            .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            .Replace('/', '\\');

        string rawId = preferredName.Length > 0 ? preferredName : Path.GetFileNameWithoutExtension(exePath);
        string safeId = new string(rawId.Where(char.IsLetterOrDigit).ToArray());
        if (safeId.Length == 0 || !char.IsLetter(safeId[0]))
        {
            safeId = "App" + safeId;
        }

        string entryPointAttr = string.Equals(trustLevel?.Trim(), "mediumIL", StringComparison.OrdinalIgnoreCase)
            ? $"{safeId}.App"
            : "Windows.FullTrustApplication";

        string displayName = preferredName.Length > 0 ? preferredName : safeId;
        string fragmentXml = $$"""
            <Application Id="{{safeId}}" Executable="{{relExe}}" EntryPoint="{{entryPointAttr}}">
              <uap:VisualElements DisplayName="{{System.Security.SecurityElement.Escape(displayName)}}"
                                  Description="{{System.Security.SecurityElement.Escape(displayName)}}"
                                  Square150x150Logo="Images\Square150x150Logo.png"
                                  Square44x44Logo="Images\Square44x44Logo.png"
                                  BackgroundColor="transparent" />
            </Application>
            """;

        string? outDir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(outDir))
        {
            Directory.CreateDirectory(outDir);
        }

        File.WriteAllText(outputPath, fragmentXml, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        Log.LogMessage(MessageImportance.High, "  Synthesized default entry-point Application fragment for '{0}' ({1})", safeId, relExe);
        return outputPath;
    }

    private static Version? TryParseVersion(string? raw)
    {
        return !string.IsNullOrWhiteSpace(raw) && Version.TryParse(raw!.Trim(), out Version? parsed) ? parsed : null;
    }
}