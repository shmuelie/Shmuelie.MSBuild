// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace Shmuelie.MSBuild.MsixPackaging.Tasks;

/// <summary>
/// Tracks line-range and application-anchor mappings from a merged <c>AppxManifest.xml</c>
/// back to the originating <c>Package.base.appxmanifest</c> and <c>AppxFragment.xml</c> files.
/// </summary>
internal sealed class ManifestSourceMap
{
    internal readonly struct LineRange
    {
        public LineRange(int mergedStart, int mergedEnd, int sourceStart, string sourcePath)
        {
            MergedStart = mergedStart;
            MergedEnd = mergedEnd;
            SourceStart = sourceStart;
            SourcePath = sourcePath;
        }

        public int MergedStart { get; }

        public int MergedEnd { get; }

        public int SourceStart { get; }

        public string SourcePath { get; }
    }

    internal readonly struct ApplicationAnchor
    {
        public ApplicationAnchor(string applicationId, int occurrenceIndex, int sourceStartLine, string sourcePath)
        {
            ApplicationId = applicationId;
            OccurrenceIndex = occurrenceIndex;
            SourceStartLine = sourceStartLine;
            SourcePath = sourcePath;
        }

        public string ApplicationId { get; }

        public int OccurrenceIndex { get; }

        public int SourceStartLine { get; }

        public string SourcePath { get; }
    }

    private readonly List<LineRange> ranges = [];
    private readonly List<ApplicationAnchor> anchors = [];

    public IReadOnlyList<LineRange> Ranges => ranges;

    public IReadOnlyList<ApplicationAnchor> Anchors => anchors;

    public void AddLineRange(int mergedStart, int mergedEnd, int sourceStart, string sourcePath)
    {
        if (mergedStart <= 0 || mergedEnd < mergedStart || string.IsNullOrEmpty(sourcePath))
        {
            return;
        }

        if (ranges.Count > 0)
        {
            LineRange last = ranges[ranges.Count - 1];
            int expectedNextMerged = last.MergedEnd + 1;
            int expectedNextSource = last.SourceStart + (last.MergedEnd - last.MergedStart) + 1;
            if (string.Equals(last.SourcePath, sourcePath, StringComparison.OrdinalIgnoreCase)
                && mergedStart == expectedNextMerged
                && sourceStart == expectedNextSource)
            {
                ranges[ranges.Count - 1] = new LineRange(last.MergedStart, mergedEnd, last.SourceStart, last.SourcePath);
                return;
            }
        }

        ranges.Add(new LineRange(mergedStart, mergedEnd, sourceStart, sourcePath));
    }

    public void AddApplicationAnchor(string applicationId, int sourceStartLine, string sourcePath)
    {
        if (string.IsNullOrWhiteSpace(applicationId) || string.IsNullOrEmpty(sourcePath))
        {
            return;
        }

        int occurrenceIndex = 0;
        foreach (ApplicationAnchor existing in anchors)
        {
            if (string.Equals(existing.ApplicationId, applicationId, StringComparison.OrdinalIgnoreCase))
            {
                occurrenceIndex++;
            }
        }

        anchors.Add(new ApplicationAnchor(applicationId, occurrenceIndex, Math.Max(1, sourceStartLine), sourcePath));
    }

    public void Save(string path)
    {
        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        StringBuilder sb = new StringBuilder();
        foreach (LineRange range in ranges)
        {
            sb.Append("L\t")
              .Append(range.MergedStart.ToString(CultureInfo.InvariantCulture)).Append('\t')
              .Append(range.MergedEnd.ToString(CultureInfo.InvariantCulture)).Append('\t')
              .Append(range.SourceStart.ToString(CultureInfo.InvariantCulture)).Append('\t')
              .AppendLine(range.SourcePath);
        }

        foreach (ApplicationAnchor anchor in anchors)
        {
            sb.Append("A\t")
              .Append(anchor.ApplicationId).Append('\t')
              .Append(anchor.OccurrenceIndex.ToString(CultureInfo.InvariantCulture)).Append('\t')
              .Append(anchor.SourceStartLine.ToString(CultureInfo.InvariantCulture)).Append('\t')
              .AppendLine(anchor.SourcePath);
        }

        File.WriteAllText(path, sb.ToString());
    }

    public static ManifestSourceMap? TryLoad(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return null;
        }

        ManifestSourceMap map = new ManifestSourceMap();
        foreach (string line in File.ReadAllLines(path))
        {
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            string[] parts = line.Split('\t');
            if (parts.Length < 5)
            {
                continue;
            }

            if (parts[0] == "L"
                && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int mergedStart)
                && int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int mergedEnd)
                && int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int sourceStart))
            {
                map.ranges.Add(new LineRange(mergedStart, mergedEnd, sourceStart, parts[4]));
            }
            else if (parts[0] == "A"
                && int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int occIdx)
                && int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int anchorStart))
            {
                map.anchors.Add(new ApplicationAnchor(parts[1], occIdx, anchorStart, parts[4]));
            }
        }

        return map;
    }

    public (string FilePath, int Line, int Column) Resolve(XObject? node, int mergedLine, int mergedCol, string fallbackPath)
    {
        if (node is not null && anchors.Count > 0)
        {
            XElement? element = node as XElement ?? node.Parent;
            XElement? appElement = element?.AncestorsAndSelf()
                .FirstOrDefault(e => string.Equals(e.Name.LocalName, "Application", StringComparison.Ordinal));
            string? appId = appElement?.Attribute("Id")?.Value;
            if (appElement is not null && !string.IsNullOrEmpty(appId))
            {
                int occurrenceIndex = appElement
                    .ElementsBeforeSelf()
                    .Count(e => string.Equals(e.Name.LocalName, "Application", StringComparison.Ordinal)
                        && string.Equals(e.Attribute("Id")?.Value, appId, StringComparison.OrdinalIgnoreCase));

                foreach (ApplicationAnchor anchor in anchors)
                {
                    if (string.Equals(anchor.ApplicationId, appId, StringComparison.OrdinalIgnoreCase)
                        && anchor.OccurrenceIndex == occurrenceIndex)
                    {
                        int appMergedLine = appElement is IXmlLineInfo appInfo && appInfo.HasLineInfo()
                            ? appInfo.LineNumber
                            : mergedLine;
                        int relativeOffset = mergedLine > 0 && appMergedLine > 0
                            ? Math.Max(0, mergedLine - appMergedLine)
                            : 0;
                        return (anchor.SourcePath, anchor.SourceStartLine + relativeOffset, mergedCol);
                    }
                }
            }
        }

        if (mergedLine > 0)
        {
            foreach (LineRange range in ranges)
            {
                if (mergedLine >= range.MergedStart && mergedLine <= range.MergedEnd)
                {
                    int mappedLine = range.SourceStart + (mergedLine - range.MergedStart);
                    return (range.SourcePath, Math.Max(1, mappedLine), mergedCol);
                }
            }
        }

        return (fallbackPath, mergedLine, mergedCol);
    }
}