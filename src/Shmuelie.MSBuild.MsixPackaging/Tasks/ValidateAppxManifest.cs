// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using System.Xml;
using Microsoft.Build.Framework;
using MSBuildTask = Microsoft.Build.Utilities.Task;

namespace Shmuelie.MSBuild.MsixPackaging.Tasks;

/// <summary>
/// MSBuild task that validates a merged <c>AppxManifest.xml</c> for well-formedness
/// and required elements to catch common authoring errors before package installation.
/// </summary>
public sealed class ValidateAppxManifest : MSBuildTask
{
    internal const string AppxNamespace = "http://schemas.microsoft.com/appx/manifest/foundation/windows10";

    /// <summary>
    /// Gets or sets the path to the <c>AppxManifest.xml</c> file to validate.
    /// </summary>
    [Required]
    public string ManifestPath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether validation warnings are treated as errors.
    /// </summary>
    public bool TreatWarningsAsErrors { get; set; }

    /// <inheritdoc />
    public override bool Execute()
    {
        if (!File.Exists(ManifestPath))
        {
            Log.LogError("Manifest not found: {0}", ManifestPath);
            return false;
        }

        XmlDocument doc;
        try
        {
            XmlReaderSettings settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit };
            using XmlReader reader = XmlReader.Create(ManifestPath, settings);
            doc = new XmlDocument { XmlResolver = null };
            doc.Load(reader);
        }
        catch (XmlException ex)
        {
            Log.LogError("Manifest is not well-formed XML: {0} (line {1}, pos {2})", ex.Message, ex.LineNumber, ex.LinePosition);
            return false;
        }

        XmlNamespaceManager nsmgr = new XmlNamespaceManager(doc.NameTable);
        nsmgr.AddNamespace("appx", AppxNamespace);

        bool valid = true;

        XmlNode? identity = doc.SelectSingleNode("//appx:Identity", nsmgr);
        if (identity is null)
        {
            LogValidation("Missing required element: Identity");
            valid = false;
        }
        else
        {
            valid &= ValidateAttribute(identity, "Name", "Identity");
            valid &= ValidateAttribute(identity, "Publisher", "Identity");
            valid &= ValidateAttribute(identity, "Version", "Identity");

            string? version = identity.Attributes?["Version"]?.Value;
            if (version is not null && !IsValidMsixVersion(version))
            {
                LogValidation("Identity/@Version '{0}' is not a valid four-part numeric version (e.g. 1.0.0.0)", version);
                valid = false;
            }
        }

        XmlNode? displayName = doc.SelectSingleNode("//appx:Properties/appx:DisplayName", nsmgr);
        if (displayName is null || string.IsNullOrWhiteSpace(displayName.InnerText))
        {
            LogValidation("Missing required element: Properties/DisplayName");
            valid = false;
        }

        XmlNode? logo = doc.SelectSingleNode("//appx:Properties/appx:Logo", nsmgr);
        if (logo is null || string.IsNullOrWhiteSpace(logo.InnerText))
        {
            LogValidation("Missing required element: Properties/Logo");
            valid = false;
        }

        XmlNode? targetDeviceFamily = doc.SelectSingleNode("//appx:Dependencies/appx:TargetDeviceFamily", nsmgr);
        if (targetDeviceFamily is null)
        {
            LogValidation("Missing required element: Dependencies/TargetDeviceFamily");
            valid = false;
        }

        XmlNodeList? applications = doc.SelectNodes("//appx:Applications/appx:Application", nsmgr);
        if (applications is null || applications.Count == 0)
        {
            XmlNodeList? unqualifiedApps = doc.SelectNodes("//appx:Applications/Application", nsmgr);
            if (unqualifiedApps is not null && unqualifiedApps.Count > 0)
            {
                applications = unqualifiedApps;
            }
            else
            {
                LogValidation("No Application elements found in the manifest");
                valid = false;
            }
        }

        if (applications is not null && applications.Count > 0)
        {
            HashSet<string> seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (XmlNode app in applications)
            {
                string? id = app.Attributes?["Id"]?.Value;
                if (string.IsNullOrEmpty(id))
                {
                    LogValidation("Application element is missing required 'Id' attribute");
                    valid = false;
                    continue;
                }

                if (!seenIds.Add(id!))
                {
                    LogValidation("Duplicate Application Id: '{0}'", id!);
                    valid = false;
                }

                if (string.IsNullOrEmpty(app.Attributes?["Executable"]?.Value))
                {
                    LogValidation("Application '{0}' is missing required 'Executable' attribute", id!);
                    valid = false;
                }

                if (string.IsNullOrEmpty(app.Attributes?["EntryPoint"]?.Value))
                {
                    LogValidation("Application '{0}' is missing required 'EntryPoint' attribute", id!);
                    valid = false;
                }
            }
        }

        if (valid)
        {
            Log.LogMessage(MessageImportance.High, "  Manifest validation passed: {0} application(s)", applications?.Count ?? 0);
        }

        return valid;
    }

    private static bool IsValidMsixVersion(string version)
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

    private bool ValidateAttribute(XmlNode node, string attributeName, string elementName)
    {
        if (string.IsNullOrEmpty(node.Attributes?[attributeName]?.Value))
        {
            LogValidation("{0} is missing required '{1}' attribute", elementName, attributeName);
            return false;
        }

        return true;
    }

    private void LogValidation(string message, params object[] args)
    {
        if (TreatWarningsAsErrors)
        {
            Log.LogError(message, args);
        }
        else
        {
            Log.LogWarning(message, args);
        }
    }
}