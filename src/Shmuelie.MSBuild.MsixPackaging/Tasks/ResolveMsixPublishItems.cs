// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using MSBuildTask = Microsoft.Build.Utilities.Task;

namespace Shmuelie.MSBuild.MsixPackaging.Tasks;

/// <summary>
/// Resolves <c>ProjectReference</c> items with <c>LayoutDir</c> metadata into
/// normalized publish or build-and-copy items with effective MSBuild properties.
/// </summary>
public sealed class ResolveMsixPublishItems : MSBuildTask
{
    /// <summary>
    /// Gets or sets the <c>ProjectReference</c> items from the packaging project.
    /// </summary>
    public ITaskItem[]? ProjectReferences { get; set; }

    /// <summary>
    /// Gets or sets the root MSIX layout directory.
    /// </summary>
    [Required]
    public string LayoutDir { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the build configuration passed to referenced projects.
    /// </summary>
    public string Configuration { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the default RuntimeIdentifier applied to published projects.
    /// </summary>
    public string? DefaultRuntimeIdentifier { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether <see cref="DefaultRuntimeIdentifier"/> overrides per-item <c>RuntimeIdentifier</c> metadata (used in bundle mode).
    /// </summary>
    public bool ForceRuntimeIdentifier { get; set; }

    /// <summary>
    /// Gets or sets the default <c>SelfContained</c> value (<c>false</c> by default).
    /// </summary>
    public string? DefaultSelfContained { get; set; } = "false";

    /// <summary>
    /// Gets or sets the default <c>PublishSingleFile</c> value (<c>false</c> by default).
    /// </summary>
    public string? DefaultPublishSingleFile { get; set; } = "false";

    /// <summary>
    /// Gets or sets the default <c>PublishReadyToRun</c> value.
    /// </summary>
    public string? DefaultPublishReadyToRun { get; set; }

    /// <summary>
    /// Gets or sets the default <c>PublishTrimmed</c> value.
    /// </summary>
    public string? DefaultPublishTrimmed { get; set; }

    /// <summary>
    /// Gets or sets the default <c>PublishAot</c> value.
    /// </summary>
    public string? DefaultPublishAot { get; set; }

    /// <summary>
    /// Gets the resolved items that should be invoked with a publish target directly into the layout.
    /// </summary>
    [Output]
    public ITaskItem[] PublishItems { get; private set; } = [];

    /// <summary>
    /// Gets the resolved items that should be built and have their output directory copied into the layout (such as native <c>.vcxproj</c> projects or <c>PublishTarget="Build"</c>).
    /// </summary>
    [Output]
    public ITaskItem[] BuildCopyItems { get; private set; } = [];

    /// <inheritdoc />
    public override bool Execute()
    {
        if (string.IsNullOrWhiteSpace(LayoutDir))
        {
            Log.LogError("LayoutDir must be specified.");
            return false;
        }

        if (ProjectReferences is null || ProjectReferences.Length == 0)
        {
            PublishItems = [];
            BuildCopyItems = [];
            return true;
        }

        string normalizedLayoutRoot = Path.GetFullPath(LayoutDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        string layoutRootWithSep = normalizedLayoutRoot + Path.DirectorySeparatorChar;
        StringComparison pathComparison = Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        List<ITaskItem> publishList = new List<ITaskItem>();
        List<ITaskItem> buildCopyList = new List<ITaskItem>();

        foreach (ITaskItem reference in ProjectReferences)
        {
            string layoutDirMeta = reference.GetMetadata("LayoutDir")?.Trim() ?? string.Empty;
            if (string.IsNullOrEmpty(layoutDirMeta))
            {
                continue;
            }

            string effectivePublishDir;
            if (IsRootLayoutDir(layoutDirMeta))
            {
                effectivePublishDir = layoutRootWithSep;
            }
            else
            {
                string normalizedRelative = layoutDirMeta
                    .Replace('\\', Path.DirectorySeparatorChar)
                    .Replace('/', Path.DirectorySeparatorChar);
                string candidate = Path.GetFullPath(Path.Combine(normalizedLayoutRoot, normalizedRelative))
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (!candidate.StartsWith(layoutRootWithSep, pathComparison)
                    && !string.Equals(candidate, normalizedLayoutRoot, pathComparison))
                {
                    Log.LogError(
                        "ProjectReference '{0}' has LayoutDir '{1}' which resolves outside MsixLayoutDir '{2}'.",
                        reference.ItemSpec,
                        layoutDirMeta,
                        normalizedLayoutRoot);
                    return false;
                }

                effectivePublishDir = candidate + Path.DirectorySeparatorChar;
            }

            string explicitTarget = reference.GetMetadata("PublishTarget")?.Trim() ?? string.Empty;
            bool isNativeProject = string.Equals(Path.GetExtension(reference.ItemSpec), ".vcxproj", StringComparison.OrdinalIgnoreCase);

            if (string.Equals(explicitTarget, "None", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            bool isBuildCopy = isNativeProject
                || (!string.IsNullOrEmpty(explicitTarget) && !string.Equals(explicitTarget, "Publish", StringComparison.OrdinalIgnoreCase));
            string targetName = string.IsNullOrEmpty(explicitTarget)
                ? (isNativeProject ? "Build" : "Publish")
                : explicitTarget;

            TaskItem outputItem = new TaskItem(reference.ItemSpec);
            outputItem.SetMetadata("LayoutDir", layoutDirMeta);
            outputItem.SetMetadata("EffectivePublishDir", effectivePublishDir);
            outputItem.SetMetadata("PublishTarget", targetName);

            if (isBuildCopy)
            {
                outputItem.SetMetadata("EffectiveProperties", BuildCopyProperties(reference));
                buildCopyList.Add(outputItem);
            }
            else
            {
                outputItem.SetMetadata("EffectiveProperties", BuildPublishProperties(reference, effectivePublishDir));
                publishList.Add(outputItem);
            }
        }

        PublishItems = publishList.ToArray();
        BuildCopyItems = buildCopyList.ToArray();
        return !Log.HasLoggedErrors;
    }

    internal static bool IsRootLayoutDir(string layoutDir)
    {
        string trimmed = layoutDir.Trim().TrimEnd('/', '\\');
        return trimmed == "." || trimmed.Length == 0;
    }

    private string BuildPublishProperties(ITaskItem reference, string effectivePublishDir)
    {
        List<string> props = new List<string>();

        if (!string.IsNullOrWhiteSpace(Configuration))
        {
            props.Add($"Configuration={Configuration}");
        }

        props.Add($"PublishDir={effectivePublishDir}");

        string? rid = ResolveRuntimeIdentifier(reference);
        if (!string.IsNullOrWhiteSpace(rid) && !IsNeutralRuntimeIdentifier(rid))
        {
            props.Add($"RuntimeIdentifier={rid}");
        }

        string? publishAot = ResolveMetadataOrDefault(reference, "PublishAot", DefaultPublishAot);
        bool isAot = string.Equals(publishAot, "true", StringComparison.OrdinalIgnoreCase);

        string? itemSelfContained = GetNonEmptyMetadata(reference, "SelfContained");
        string? selfContained = itemSelfContained ?? (isAot ? "true" : NormalizeOptional(DefaultSelfContained));
        if (!string.IsNullOrWhiteSpace(selfContained))
        {
            props.Add($"SelfContained={selfContained}");
        }

        string? itemSingleFile = GetNonEmptyMetadata(reference, "PublishSingleFile");
        string? singleFile = itemSingleFile ?? (isAot ? null : NormalizeOptional(DefaultPublishSingleFile));
        if (!string.IsNullOrWhiteSpace(singleFile))
        {
            props.Add($"PublishSingleFile={singleFile}");
        }

        string? readyToRun = ResolveMetadataOrDefault(reference, "PublishReadyToRun", DefaultPublishReadyToRun);
        if (!string.IsNullOrWhiteSpace(readyToRun))
        {
            props.Add($"PublishReadyToRun={readyToRun}");
        }

        string? trimmed = ResolveMetadataOrDefault(reference, "PublishTrimmed", DefaultPublishTrimmed);
        if (!string.IsNullOrWhiteSpace(trimmed))
        {
            props.Add($"PublishTrimmed={trimmed}");
        }

        if (!string.IsNullOrWhiteSpace(publishAot))
        {
            props.Add($"PublishAot={publishAot}");
        }

        string? targetFramework = GetNonEmptyMetadata(reference, "TargetFramework");
        if (!string.IsNullOrWhiteSpace(targetFramework))
        {
            props.Add($"TargetFramework={targetFramework}");
        }

        AppendAdditionalProperties(props, reference);
        return string.Join(";", props);
    }

    private string BuildCopyProperties(ITaskItem reference)
    {
        List<string> props = new List<string>();

        if (!string.IsNullOrWhiteSpace(Configuration))
        {
            props.Add($"Configuration={Configuration}");
        }

        string? targetFramework = GetNonEmptyMetadata(reference, "TargetFramework");
        if (!string.IsNullOrWhiteSpace(targetFramework))
        {
            props.Add($"TargetFramework={targetFramework}");
        }

        string? rid = ResolveRuntimeIdentifier(reference);
        if (!string.IsNullOrWhiteSpace(rid)
            && !IsNeutralRuntimeIdentifier(rid)
            && !string.Equals(Path.GetExtension(reference.ItemSpec), ".vcxproj", StringComparison.OrdinalIgnoreCase))
        {
            props.Add($"RuntimeIdentifier={rid}");
        }

        AppendAdditionalProperties(props, reference);
        return string.Join(";", props);
    }

    private string? ResolveRuntimeIdentifier(ITaskItem reference)
    {
        string? itemRid = GetNonEmptyMetadata(reference, "RuntimeIdentifier");
        string? defaultRid = NormalizeOptional(DefaultRuntimeIdentifier);
        bool ignoreBundleRid = string.Equals(
            GetNonEmptyMetadata(reference, "IgnoreBundleRuntimeIdentifier"),
            "true",
            StringComparison.OrdinalIgnoreCase);

        if (ForceRuntimeIdentifier && !ignoreBundleRid && !string.IsNullOrWhiteSpace(defaultRid))
        {
            return IsNeutralRuntimeIdentifier(defaultRid) ? null : defaultRid;
        }

        return IsNeutralRuntimeIdentifier(itemRid) ? null : itemRid ?? (IsNeutralRuntimeIdentifier(defaultRid) ? null : defaultRid);
    }

    internal static bool IsNeutralRuntimeIdentifier(string? rid)
    {
        if (string.IsNullOrWhiteSpace(rid))
        {
            return false;
        }

        string normalized = rid!.Trim();
        return string.Equals(normalized, "neutral", StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalized, "win-neutral", StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalized, "AnyCPU", StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalized, "Any CPU", StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalized, "win-AnyCPU", StringComparison.OrdinalIgnoreCase);
    }

    private static string? ResolveMetadataOrDefault(ITaskItem item, string metadataName, string? defaultValue)
    {
        return GetNonEmptyMetadata(item, metadataName) ?? NormalizeOptional(defaultValue);
    }

    private static string? GetNonEmptyMetadata(ITaskItem item, string metadataName)
    {
        return NormalizeOptional(item.GetMetadata(metadataName));
    }

    private static string? NormalizeOptional(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        return value!.Trim();
    }

    private static void AppendAdditionalProperties(List<string> props, ITaskItem reference)
    {
        string? additional = GetNonEmptyMetadata(reference, "AdditionalProperties");
        if (string.IsNullOrWhiteSpace(additional))
        {
            return;
        }

        string cleaned = additional!.Trim().Trim(';');
        if (cleaned.Length > 0)
        {
            props.Add(cleaned);
        }
    }
}