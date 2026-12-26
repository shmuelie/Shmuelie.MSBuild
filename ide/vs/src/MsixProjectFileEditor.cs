// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Shmuelie.MSBuild.MsixPackaging.VisualStudio;

public sealed class MsixProjectReferenceItem
{
    public MsixProjectReferenceItem(
        string include,
        string layoutDir,
        string? publishTarget = null,
        bool? selfContained = null,
        bool? publishAot = null,
        string? runtimeIdentifier = null)
    {
        Include = include;
        LayoutDir = layoutDir;
        PublishTarget = publishTarget;
        SelfContained = selfContained;
        PublishAot = publishAot;
        RuntimeIdentifier = runtimeIdentifier;
    }

    public string Include { get; }

    public string LayoutDir { get; }

    public string? PublishTarget { get; }

    public bool? SelfContained { get; }

    public bool? PublishAot { get; }

    public string? RuntimeIdentifier { get; }
}

public sealed class MsixContentItem
{
    public MsixContentItem(string include, string packagePath)
    {
        Include = include;
        PackagePath = packagePath;
    }

    public string Include { get; }

    public string PackagePath { get; }
}

public sealed class MsixLifecycleCommandSpec
{
    public MsixLifecycleCommandSpec(
        string id,
        string displayName,
        string target,
        IReadOnlyDictionary<string, string> properties)
    {
        Id = id;
        DisplayName = displayName;
        Target = target;
        Properties = properties;
    }

    public string Id { get; }

    public string DisplayName { get; }

    public string Target { get; }

    public IReadOnlyDictionary<string, string> Properties { get; }

    public string BuildArguments(string projectPath, string configuration)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("msbuild \"").Append(projectPath).Append("\" -nologo -p:Configuration=").Append(configuration);
        if (!string.Equals(Target, "Build", StringComparison.OrdinalIgnoreCase))
        {
            sb.Append(" -t:").Append(Target);
        }

        foreach (KeyValuePair<string, string> pair in Properties)
        {
            sb.Append(" -p:").Append(pair.Key).Append('=').Append(pair.Value);
        }

        return sb.ToString();
    }
}

public static class MsixVisualStudioActions
{
    public static IReadOnlyList<MsixLifecycleCommandSpec> Commands { get; } =
    [
        new("cmdidRegisterLayout", "Register Layout", "RegisterMsixLayout", new Dictionary<string, string>()),
        new("cmdidInstallMsix", "Install MSIX", "InstallMsix", new Dictionary<string, string>()),
        new("cmdidUninstallMsix", "Uninstall MSIX", "UninstallMsix", new Dictionary<string, string>()),
        new("cmdidLaunchMsix", "Launch Packaged App", "LaunchMsix", new Dictionary<string, string>()),
        new("cmdidBuildBundle", "Build Multi-Arch Bundle", "BundleMsix", new Dictionary<string, string> { ["MsixBundleEnabled"] = "true" }),
        new("cmdidCleanLayout", "Clean Layout", "Clean", new Dictionary<string, string>()),
    ];
}

public static class MsixProjectFileEditor
{
    public static (IReadOnlyList<MsixProjectReferenceItem> References, IReadOnlyList<MsixContentItem> Contents) ReadItems(string projectXml)
    {
        XDocument doc = ParseXml(projectXml);
        List<MsixProjectReferenceItem> refs = [];
        List<MsixContentItem> contents = [];

        foreach (XElement item in doc.Descendants())
        {
            if (string.Equals(item.Name.LocalName, "ProjectReference", StringComparison.Ordinal))
            {
                string? include = item.Attribute("Include")?.Value;
                if (string.IsNullOrWhiteSpace(include))
                {
                    continue;
                }

                refs.Add(new MsixProjectReferenceItem(
                    include!,
                    GetMetadata(item, "LayoutDir") ?? string.Empty,
                    GetMetadata(item, "PublishTarget"),
                    ParseOptionalBool(GetMetadata(item, "SelfContained")),
                    ParseOptionalBool(GetMetadata(item, "PublishAot")),
                    GetMetadata(item, "RuntimeIdentifier")));
            }
            else if (string.Equals(item.Name.LocalName, "MsixContent", StringComparison.Ordinal))
            {
                string? include = item.Attribute("Include")?.Value;
                if (string.IsNullOrWhiteSpace(include))
                {
                    continue;
                }

                contents.Add(new MsixContentItem(
                    include!,
                    GetMetadata(item, "PackagePath") ?? string.Empty));
            }
        }

        return (refs, contents);
    }

    public static string WriteItems(
        string projectXml,
        IEnumerable<MsixProjectReferenceItem> references,
        IEnumerable<MsixContentItem> contents)
    {
        XDocument doc = ParseXml(projectXml);
        XElement root = doc.Root ?? throw new InvalidOperationException("Project file has no root <Project> element.");
        XNamespace ns = root.Name.Namespace;

        List<XElement> existingRefs = root.Descendants(ns + "ProjectReference").ToList();
        List<XElement> existingContents = root.Descendants(ns + "MsixContent").ToList();
        XElement? targetGroup = existingRefs.FirstOrDefault()?.Parent
            ?? existingContents.FirstOrDefault()?.Parent
            ?? root.Elements(ns + "ItemGroup").FirstOrDefault();

        foreach (XElement el in existingRefs)
        {
            el.Remove();
        }

        foreach (XElement el in existingContents)
        {
            el.Remove();
        }

        if (targetGroup is null)
        {
            targetGroup = new XElement(ns + "ItemGroup");
            root.Add(targetGroup);
        }

        foreach (MsixProjectReferenceItem r in references)
        {
            if (string.IsNullOrWhiteSpace(r.Include))
            {
                continue;
            }

            XElement el = new XElement(ns + "ProjectReference", new XAttribute("Include", r.Include.Trim()));
            if (!string.IsNullOrWhiteSpace(r.LayoutDir))
            {
                el.SetAttributeValue("LayoutDir", r.LayoutDir.Trim());
            }

            if (!string.IsNullOrWhiteSpace(r.PublishTarget))
            {
                el.SetAttributeValue("PublishTarget", r.PublishTarget!.Trim());
            }

            if (r.SelfContained.HasValue)
            {
                el.SetAttributeValue("SelfContained", r.SelfContained.Value ? "true" : "false");
            }

            if (r.PublishAot.HasValue)
            {
                el.SetAttributeValue("PublishAot", r.PublishAot.Value ? "true" : "false");
            }

            if (!string.IsNullOrWhiteSpace(r.RuntimeIdentifier))
            {
                el.SetAttributeValue("RuntimeIdentifier", r.RuntimeIdentifier!.Trim());
            }

            targetGroup.Add(el);
        }

        foreach (MsixContentItem c in contents)
        {
            if (string.IsNullOrWhiteSpace(c.Include))
            {
                continue;
            }

            XElement el = new XElement(ns + "MsixContent", new XAttribute("Include", c.Include.Trim()));
            if (!string.IsNullOrWhiteSpace(c.PackagePath))
            {
                el.SetAttributeValue("PackagePath", c.PackagePath.Trim());
            }

            targetGroup.Add(el);
        }

        return doc.ToString();
    }

    public static string GenerateLaunchSettingsJson(
        string projectName,
        IEnumerable<string> applicationIds,
        string? entryPointProject = null)
    {
        List<string> ids = applicationIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (ids.Count == 0)
        {
            ids.Add(projectName);
        }

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("{");
        sb.AppendLine("  \"profiles\": {");

        for (int i = 0; i < ids.Count; i++)
        {
            string appId = ids[i];
            string profileName = ids.Count == 1 ? $"{projectName} (Package)" : $"{projectName} — {appId} (Package)";
            sb.Append("    \"").Append(EscapeJson(profileName)).AppendLine("\": {");
            sb.AppendLine("      \"commandName\": \"MsixPackage\",");
            sb.Append("      \"msixLaunchApplicationId\": \"").Append(EscapeJson(appId)).Append("\"");
            if (!string.IsNullOrWhiteSpace(entryPointProject))
            {
                sb.AppendLine(",");
                sb.Append("      \"msixEntryPointProject\": \"").Append(EscapeJson(entryPointProject!)).AppendLine("\"");
            }
            else
            {
                sb.AppendLine();
            }

            sb.Append("    }");
            sb.AppendLine(i + 1 < ids.Count ? "," : string.Empty);
        }

        sb.AppendLine("  }");
        sb.AppendLine("}");
        return sb.ToString();
    }

    private static XDocument ParseXml(string xml)
    {
        XmlReaderSettings settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit };
        using StringReader sr = new StringReader(xml);
        using XmlReader reader = XmlReader.Create(sr, settings);
        return XDocument.Load(reader);
    }

    private static string? GetMetadata(XElement item, string name)
    {
        string? attr = item.Attribute(name)?.Value;
        if (!string.IsNullOrEmpty(attr))
        {
            return attr;
        }

        return item.Elements().FirstOrDefault(e => string.Equals(e.Name.LocalName, name, StringComparison.Ordinal))?.Value?.Trim();
    }

    private static bool? ParseOptionalBool(string? value)
    {
        if (string.Equals(value, "true", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (string.Equals(value, "false", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return null;
    }

    private static string EscapeJson(string value)
    {
        return value.Replace("\\", "\\\\").Replace("\"", "\\\"");
    }
}