// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;
using Microsoft.Build.Framework;
using MSBuildTask = Microsoft.Build.Utilities.Task;

namespace Shmuelie.MSBuild.MsixPackaging.Tasks;

/// <summary>
/// MSBuild task that validates a merged <c>AppxManifest.xml</c> for well-formedness,
/// required identity/application elements, optional Windows SDK XSD schema conformance,
/// and layout executable/visual asset existence.
/// </summary>
public sealed class ValidateAppxManifest : MSBuildTask
{
    internal const string AppxNamespace = "http://schemas.microsoft.com/appx/manifest/foundation/windows10";

    private static readonly Regex PackageNamePattern = new Regex(
        @"^[A-Za-z0-9][A-Za-z0-9.-]{1,48}[A-Za-z0-9]$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex PublisherDnPattern = new Regex(
        @"^(?:CN|O|OU|L|S|C|E|DC|STREET|SERIALNUMBER|OID\.[0-9.]+)\s*=\s*[^,]+(?:\s*,\s*(?:CN|O|OU|L|S|C|E|DC|STREET|SERIALNUMBER|OID\.[0-9.]+)\s*=\s*[^,]+)*$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly string[] SdkInternalStubSchemas =
    [
        """<xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:f="http://schemas.microsoft.com/appx/manifest/foundation/windows10" targetNamespace="http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities"><xs:import namespace="http://schemas.microsoft.com/appx/manifest/foundation/windows10"/><xs:element name="Capability" substitutionGroup="f:CapabilityChoice"><xs:complexType><xs:attribute name="Name" type="xs:string" use="required"/></xs:complexType></xs:element></xs:schema>""",
        """<xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities/3"><xs:attributeGroup name="DdeExecAttributes"/><xs:element name="MigrationProgIds" type="xs:anyType"/></xs:schema>""",
        """<xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities/5"><xs:attribute name="ImmediateRegistration" type="xs:boolean"/></xs:schema>""",
        """<xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities/6"><xs:element name="ModificationPackage" type="xs:anyType"/></xs:schema>""",
        """<xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="http://schemas.microsoft.com/appx/manifest/foundation/windows10/windowscapabilities/3"><xs:attributeGroup name="InprocMediaCodecAttributes"/></xs:schema>""",
        """<xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="http://schemas.microsoft.com/appx/manifest/mediacodec/windows10"><xs:attribute name="CodecType" type="xs:string"/></xs:schema>""",
        """<xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="http://schemas.microsoft.com/appx/manifest/types/2"><xs:simpleType name="ST_RuntimeBehavior_UAP18"><xs:restriction base="xs:string"/></xs:simpleType><xs:simpleType name="ST_TrustLevel_UAP18"><xs:restriction base="xs:string"/></xs:simpleType></xs:schema>""",
        """<xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="http://schemas.microsoft.com/appx/2014/phone/manifest"><xs:element name="PhoneIdentity" type="xs:anyType"/></xs:schema>""",
    ];

    private static readonly string[] ExcludedSchemaPrefixes =
    [
        "AppxManifestSchema",
        "BundleManifestSchema",
        "AppDataManifestSchema",
        "BlockMapSchema",
        "PackagingLayoutSchema",
        "SourceContentGroupMapSchema",
        "AppxContentGroupMapSchema",
    ];

    private static readonly string[] LogoAttributeNames =
    [
        "Square44x44Logo",
        "Square150x150Logo",
        "Wide310x150Logo",
        "Square310x310Logo",
        "Square71x71Logo",
        "BadgeLogo",
        "Image",
    ];

    private static readonly object SchemaCacheLock = new object();
    private static readonly Dictionary<string, XmlSchemaSet> CompiledSchemaCache = new Dictionary<string, XmlSchemaSet>(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Gets or sets the path to the <c>AppxManifest.xml</c> file to validate.
    /// </summary>
    [Required]
    public string ManifestPath { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the staged MSIX layout directory used to verify referenced executables and visual assets exist.
    /// </summary>
    public string? LayoutDir { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to verify executables and logo assets exist inside <see cref="LayoutDir"/> when <see cref="LayoutDir"/> is set.
    /// </summary>
    public bool ValidateLayoutFiles { get; set; } = true;

    /// <summary>
    /// Gets or sets the Windows SDK XSD schema validation mode: <c>auto</c> (default; validates when Windows SDK schemas exist), <c>true</c>, or <c>false</c>.
    /// </summary>
    public string ValidateSchema { get; set; } = "auto";

    /// <summary>
    /// Gets or sets an optional explicit directory containing Windows SDK manifest <c>.xsd</c> files.
    /// </summary>
    public string? SchemaDirectory { get; set; }

    /// <summary>
    /// Gets or sets an optional Windows SDK version (for example <c>10.0.26100.0</c>) used when locating XSD schemas.
    /// </summary>
    public string? WindowsSdkVersion { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the package is a sparse (external-location) MSIX package.
    /// </summary>
    public bool SparsePackageEnabled { get; set; }

    /// <summary>
    /// Gets or sets the external directory where unpackaged executables reside when <see cref="SparsePackageEnabled"/> is <see langword="true"/>.
    /// </summary>
    public string? ExternalLocation { get; set; }

    /// <summary>
    /// Gets or sets an optional source-map file path generated by <see cref="MergeAppxFragments"/>
    /// used to map validation diagnostics back to the originating <c>AppxFragment.xml</c> or <c>Package.base.appxmanifest</c>.
    /// </summary>
    public string? SourceMapPath { get; set; }

    /// <summary>
    /// Gets or sets an optional <c>StoreManifest.xml</c> file path to validate alongside <c>AppxManifest.xml</c>.
    /// </summary>
    public string? StoreManifestPath { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether validation warnings are treated as errors.
    /// </summary>
    public bool TreatWarningsAsErrors { get; set; }

    private ManifestSourceMap? activeSourceMap;

    /// <inheritdoc />
    public override bool Execute()
    {
        if (!File.Exists(ManifestPath))
        {
            Log.LogError(null, "SHMX1001", null, ManifestPath, 0, 0, 0, 0, "Manifest not found: {0}", ManifestPath);
            return false;
        }

        activeSourceMap = ManifestSourceMap.TryLoad(SourceMapPath);

        XDocument xdoc;
        try
        {
            XmlReaderSettings settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit };
            using XmlReader reader = XmlReader.Create(ManifestPath, settings);
            xdoc = XDocument.Load(reader, LoadOptions.SetLineInfo);
        }
        catch (XmlException ex)
        {
            (string file, int line, int col) = activeSourceMap is not null
                ? activeSourceMap.Resolve(null, ex.LineNumber, ex.LinePosition, ManifestPath)
                : (ManifestPath, ex.LineNumber, ex.LinePosition);
            Log.LogError(null, "SHMX1002", null, file, line, col, 0, 0, "Manifest is not well-formed XML: {0}", ex.Message);
            return false;
        }

        XNamespace appx = AppxNamespace;
        bool valid = true;

        XElement? identity = xdoc.Descendants(appx + "Identity").FirstOrDefault();
        if (identity is null)
        {
            LogValidation("SHMX1003", xdoc.Root, "Missing required element: Identity");
            valid = false;
        }
        else
        {
            valid &= ValidateAttribute(identity, "Name", "Identity");
            valid &= ValidateAttribute(identity, "Publisher", "Identity");
            valid &= ValidateAttribute(identity, "Version", "Identity");

            string? name = identity.Attribute("Name")?.Value;
            if (!string.IsNullOrEmpty(name) && !IsValidPackageName(name!))
            {
                LogValidation("SHMX1006", identity, "Identity/@Name '{0}' must be 3-50 characters containing only letters, digits, '.', or '-' and not starting or ending with '.'.", name!);
                valid = false;
            }

            string? publisher = identity.Attribute("Publisher")?.Value;
            if (!string.IsNullOrEmpty(publisher) && !IsValidPublisherDn(publisher!))
            {
                LogValidation("SHMX1007", identity, "Identity/@Publisher '{0}' is not a valid X.500 distinguished name (for example 'CN=Contoso').", publisher!);
                valid = false;
            }

            string? version = identity.Attribute("Version")?.Value;
            if (version is not null && !TryParseMsixVersion(version, out _))
            {
                LogValidation("SHMX1005", identity, "Identity/@Version '{0}' is not a valid four-part numeric version (e.g. 1.0.0.0)", version);
                valid = false;
            }
        }

        XElement? properties = xdoc.Descendants(appx + "Properties").FirstOrDefault();
        XElement? displayName = properties?.Element(appx + "DisplayName");
        if (displayName is null || string.IsNullOrWhiteSpace(displayName.Value))
        {
            LogValidation("SHMX1003", properties ?? xdoc.Root, "Missing required element: Properties/DisplayName");
            valid = false;
        }

        XElement? logo = properties?.Element(appx + "Logo");
        if (logo is null || string.IsNullOrWhiteSpace(logo.Value))
        {
            LogValidation("SHMX1003", properties ?? xdoc.Root, "Missing required element: Properties/Logo");
            valid = false;
        }

        List<XElement> targetDeviceFamilies = xdoc.Descendants(appx + "Dependencies").Elements(appx + "TargetDeviceFamily").ToList();
        if (targetDeviceFamilies.Count == 0)
        {
            LogValidation("SHMX1003", xdoc.Root, "Missing required element: Dependencies/TargetDeviceFamily");
            valid = false;
        }
        else
        {
            foreach (XElement tdf in targetDeviceFamilies)
            {
                string? minVerStr = tdf.Attribute("MinVersion")?.Value;
                string? maxVerStr = tdf.Attribute("MaxVersionTested")?.Value;
                bool hasMin = TryParseMsixVersion(minVerStr, out Version? minVer);
                bool hasMax = TryParseMsixVersion(maxVerStr, out Version? maxVer);

                if (!hasMin)
                {
                    LogValidation("SHMX1008", tdf, "TargetDeviceFamily/@MinVersion '{0}' is not a valid four-part numeric version.", minVerStr ?? string.Empty);
                    valid = false;
                }

                if (!hasMax)
                {
                    LogValidation("SHMX1008", tdf, "TargetDeviceFamily/@MaxVersionTested '{0}' is not a valid four-part numeric version.", maxVerStr ?? string.Empty);
                    valid = false;
                }

                if (hasMin && hasMax && minVer! > maxVer!)
                {
                    LogValidation("SHMX1008", tdf, "TargetDeviceFamily/@MinVersion '{0}' cannot be greater than MaxVersionTested '{1}'.", minVerStr!, maxVerStr!);
                    valid = false;
                }
            }
        }

        List<XElement> applications = xdoc.Descendants(appx + "Applications").Elements(appx + "Application").ToList();
        if (applications.Count == 0)
        {
            applications = xdoc.Descendants(appx + "Applications").Elements("Application").ToList();
        }

        if (applications.Count == 0)
        {
            LogValidation("SHMX1003", xdoc.Root, "No Application elements found in the manifest");
            valid = false;
        }
        else
        {
            HashSet<string> seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (XElement app in applications)
            {
                string? id = app.Attribute("Id")?.Value;
                if (string.IsNullOrEmpty(id))
                {
                    LogValidation("SHMX1004", app, "Application element is missing required 'Id' attribute");
                    valid = false;
                    continue;
                }

                if (!seenIds.Add(id!))
                {
                    LogValidation("SHMX1009", app, "Duplicate Application Id: '{0}'", id!);
                    valid = false;
                }

                if (string.IsNullOrEmpty(app.Attribute("Executable")?.Value))
                {
                    LogValidation("SHMX1004", app, "Application '{0}' is missing required 'Executable' attribute", id!);
                    valid = false;
                }

                if (string.IsNullOrEmpty(app.Attribute("EntryPoint")?.Value))
                {
                    LogValidation("SHMX1004", app, "Application '{0}' is missing required 'EntryPoint' attribute", id!);
                    valid = false;
                }
            }
        }

        if (SparsePackageEnabled)
        {
            XElement? allowExternal = properties?.Elements()
                .FirstOrDefault(e => string.Equals(e.Name.LocalName, "AllowExternalContent", StringComparison.Ordinal));
            if (allowExternal is null || !string.Equals(allowExternal.Value.Trim(), "true", StringComparison.OrdinalIgnoreCase))
            {
                LogValidation("SHMX1012", properties ?? xdoc.Root, "Sparse MSIX packages require <uap10:AllowExternalContent>true</uap10:AllowExternalContent> under <Properties>.");
                valid = false;
            }
        }

        if (ValidateLayoutFiles && !string.IsNullOrWhiteSpace(LayoutDir) && Directory.Exists(LayoutDir))
        {
            valid &= ValidateLayoutAssets(xdoc, LayoutDir!, logo, applications);
        }

        valid &= ValidateAgainstWindowsSdkSchemas();

        if (!string.IsNullOrWhiteSpace(StoreManifestPath) && File.Exists(StoreManifestPath))
        {
            valid &= ValidateStoreManifest(StoreManifestPath!);
        }

        if (valid)
        {
            Log.LogMessage(MessageImportance.High, "  Manifest validation passed: {0} application(s)", applications.Count);
        }

        return !Log.HasLoggedErrors;
    }

    private bool ValidateStoreManifest(string storeManifestPath)
    {
        XDocument storeDoc;
        try
        {
            XmlReaderSettings settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit };
            using XmlReader reader = XmlReader.Create(storeManifestPath, settings);
            storeDoc = XDocument.Load(reader, LoadOptions.SetLineInfo);
        }
        catch (XmlException ex)
        {
            Log.LogError(null, "SHMX1021", null, storeManifestPath, ex.LineNumber, ex.LinePosition, 0, 0, "StoreManifest.xml is not well-formed XML: {0}", ex.Message);
            return false;
        }

        XElement? root = storeDoc.Root;
        if (root is null || !string.Equals(root.Name.LocalName, "StoreManifest", StringComparison.Ordinal))
        {
            LogStoreManifestDiagnostic(storeManifestPath, root, "StoreManifest.xml must have a root <StoreManifest> element.");
            return false;
        }

        string ns = root.Name.NamespaceName;
        if (ns.Length > 0
            && !string.Equals(ns, "http://schemas.microsoft.com/appx/2015/StoreManifest", StringComparison.Ordinal)
            && !string.Equals(ns, "http://schemas.microsoft.com/appx/2010/StoreManifest", StringComparison.Ordinal))
        {
            LogStoreManifestDiagnostic(storeManifestPath, root, "StoreManifest.xml uses unrecognized namespace '{0}'. Expected 'http://schemas.microsoft.com/appx/2015/StoreManifest'.", ns);
            return false;
        }

        bool valid = true;
        HashSet<string> validArchs = new HashSet<string>(["x86", "x64", "arm", "arm64", "neutral"], StringComparer.OrdinalIgnoreCase);
        HashSet<string> validDxfl = new HashSet<string>(["DX9", "DX10", "DX11", "DX12"], StringComparer.OrdinalIgnoreCase);

        foreach (XElement archEl in root.Descendants().Where(e => string.Equals(e.Name.LocalName, "DeviceArchitecture", StringComparison.Ordinal)))
        {
            string val = archEl.Value.Trim();
            if (!validArchs.Contains(val))
            {
                LogStoreManifestDiagnostic(storeManifestPath, archEl, "StoreManifest.xml DeviceArchitecture '{0}' is invalid (expected x86, x64, arm, arm64, or neutral).", val);
                valid = false;
            }
        }

        foreach (XElement dxEl in root.Descendants().Where(e => string.Equals(e.Name.LocalName, "DirectXFeatureLevel", StringComparison.Ordinal)))
        {
            string val = dxEl.Value.Trim();
            if (!validDxfl.Contains(val))
            {
                LogStoreManifestDiagnostic(storeManifestPath, dxEl, "StoreManifest.xml DirectXFeatureLevel '{0}' is invalid (expected DX9, DX10, DX11, or DX12).", val);
                valid = false;
            }
        }

        foreach (XElement memEl in root.Descendants().Where(e =>
            string.Equals(e.Name.LocalName, "MinimumSystemMemory", StringComparison.Ordinal)
            || string.Equals(e.Name.LocalName, "MinimumVideoMemory", StringComparison.Ordinal)))
        {
            string val = memEl.Value.Trim();
            if (!long.TryParse(val, out long parsedMem) || parsedMem <= 0)
            {
                LogStoreManifestDiagnostic(storeManifestPath, memEl, "StoreManifest.xml {0} '{1}' must be a positive integer.", memEl.Name.LocalName, val);
                valid = false;
            }
        }

        foreach (XElement optEl in root.Descendants().Where(e => string.Equals(e.Name.LocalName, "OptionalPackage", StringComparison.Ordinal)))
        {
            if (string.IsNullOrWhiteSpace(optEl.Attribute("Name")?.Value))
            {
                LogStoreManifestDiagnostic(storeManifestPath, optEl, "StoreManifest.xml <OptionalPackage> is missing a required 'Name' attribute.");
                valid = false;
            }
        }

        return valid;
    }

    private void LogStoreManifestDiagnostic(string filePath, XObject? node, string format, params object[] args)
    {
        int line = 0;
        int col = 0;
        if (node is IXmlLineInfo info && info.HasLineInfo())
        {
            line = info.LineNumber;
            col = info.LinePosition;
        }

        if (TreatWarningsAsErrors)
        {
            Log.LogError(null, "SHMX1021", null, filePath, line, col, 0, 0, format, args);
        }
        else
        {
            Log.LogWarning(null, "SHMX1021", null, filePath, line, col, 0, 0, format, args);
        }
    }

    internal static bool IsValidPackageName(string name)
    {
        return PackageNamePattern.IsMatch(name);
    }

    internal static bool IsValidPublisherDn(string publisher)
    {
        return PublisherDnPattern.IsMatch(publisher.Trim());
    }

    internal static bool TryParseMsixVersion(string? version, out Version? parsed)
    {
        parsed = null;
        if (string.IsNullOrWhiteSpace(version))
        {
            return false;
        }

        string[] parts = version!.Split('.');
        if (parts.Length != 4)
        {
            return false;
        }

        ushort[] values = new ushort[4];
        for (int i = 0; i < 4; i++)
        {
            if (!ushort.TryParse(parts[i], out values[i]))
            {
                return false;
            }
        }

        parsed = new Version(values[0], values[1], values[2], values[3]);
        return true;
    }

    internal static bool AssetExistsInLayout(string layoutDir, string relativeAssetPath)
    {
        string normalizedRel = relativeAssetPath
            .Trim()
            .Replace('\\', Path.DirectorySeparatorChar)
            .Replace('/', Path.DirectorySeparatorChar);
        string exactPath = Path.Combine(layoutDir, normalizedRel);
        if (File.Exists(exactPath))
        {
            return true;
        }

        string? directory = Path.GetDirectoryName(exactPath);
        string baseName = Path.GetFileNameWithoutExtension(exactPath);
        string extension = Path.GetExtension(exactPath);
        if (string.IsNullOrEmpty(baseName))
        {
            return false;
        }

        if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
        {
            string searchPattern = $"{baseName}.*{extension}";
            if (Directory.EnumerateFiles(directory, searchPattern, SearchOption.TopDirectoryOnly).Any())
            {
                return true;
            }

            string exactFileName = Path.GetFileName(exactPath);
            if (Directory.EnumerateFiles(directory, exactFileName, SearchOption.AllDirectories).Any()
                || Directory.EnumerateFiles(directory, searchPattern, SearchOption.AllDirectories).Any())
            {
                return true;
            }
        }

        return false;
    }

    private bool ValidateLayoutAssets(XDocument xdoc, string layoutDir, XElement? logo, List<XElement> applications)
    {
        bool valid = true;

        if (logo is not null && !string.IsNullOrWhiteSpace(logo.Value))
        {
            string logoPath = logo.Value.Trim();
            if (!AssetExistsInLayout(layoutDir, logoPath))
            {
                LogValidation("SHMX1011", logo, "Properties/Logo asset '{0}' was not found in layout '{1}'.", logoPath, layoutDir);
                valid = false;
            }
        }

        string exeRootDir = SparsePackageEnabled && !string.IsNullOrWhiteSpace(ExternalLocation) && Directory.Exists(ExternalLocation)
            ? ExternalLocation!
            : layoutDir;

        foreach (XElement app in applications)
        {
            string? executable = app.Attribute("Executable")?.Value;
            if (!string.IsNullOrWhiteSpace(executable))
            {
                string normalizedExe = executable!.Trim()
                    .Replace('\\', Path.DirectorySeparatorChar)
                    .Replace('/', Path.DirectorySeparatorChar);
                string exeFullPath = Path.Combine(exeRootDir, normalizedExe);
                if (!File.Exists(exeFullPath))
                {
                    bool existsNonWindows = Path.DirectorySeparatorChar == '/'
                        && normalizedExe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
                        && (File.Exists(Path.Combine(exeRootDir, normalizedExe.Substring(0, normalizedExe.Length - 4)))
                            || File.Exists(Path.Combine(exeRootDir, normalizedExe.Substring(0, normalizedExe.Length - 4) + ".dll")));
                    if (!existsNonWindows)
                    {
                        LogValidation("SHMX1010", app, "Application executable '{0}' was not found in layout '{1}'.", executable, exeRootDir);
                        valid = false;
                    }
                }
            }
        }

        foreach (XElement element in xdoc.Descendants())
        {
            if (!element.Name.LocalName.EndsWith("VisualElements", StringComparison.Ordinal)
                && !element.Name.LocalName.EndsWith("DefaultTile", StringComparison.Ordinal)
                && !element.Name.LocalName.EndsWith("SplashScreen", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (string attrName in LogoAttributeNames)
            {
                XAttribute? attr = element.Attribute(attrName);
                if (attr is null || string.IsNullOrWhiteSpace(attr.Value))
                {
                    continue;
                }

                string assetRelPath = attr.Value.Trim();
                if (!AssetExistsInLayout(layoutDir, assetRelPath))
                {
                    LogValidation("SHMX1011", element, "{0}/@{1} asset '{2}' was not found in layout '{3}'.", element.Name.LocalName, attrName, assetRelPath, layoutDir);
                    valid = false;
                }
            }
        }

        return valid;
    }

    private bool ValidateAgainstWindowsSdkSchemas()
    {
        string mode = (ValidateSchema ?? "auto").Trim();
        if (string.Equals(mode, "false", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        bool required = string.Equals(mode, "true", StringComparison.OrdinalIgnoreCase);
        string? resolvedSchemaDir = ResolveSchemaDirectory();
        if (string.IsNullOrEmpty(resolvedSchemaDir))
        {
            if (required)
            {
                LogValidation("SHMX1020", null, "Windows SDK manifest XSD schemas were not found, and MsixValidateSchema is set to 'true'.");
                return false;
            }

            Log.LogMessage(MessageImportance.Low, "Skipping Windows SDK XSD validation (no Windows SDK manifest schemas found).");
            return true;
        }

        XmlSchemaSet? schemaSet = GetOrCompileSchemaSet(resolvedSchemaDir!);
        if (schemaSet is null || !schemaSet.IsCompiled)
        {
            if (required)
            {
                LogValidation("SHMX1020", null, "Failed to compile Windows SDK manifest XSD schemas from '{0}'.", resolvedSchemaDir!);
                return false;
            }

            Log.LogMessage(MessageImportance.Low, "Skipping Windows SDK XSD validation (schemas in '{0}' could not be compiled).", resolvedSchemaDir!);
            return true;
        }

        bool valid = true;
        XmlReaderSettings settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            ValidationType = ValidationType.Schema,
            Schemas = schemaSet,
        };
        settings.ValidationEventHandler += (_, e) =>
        {
            if (e.Severity == XmlSeverityType.Error)
            {
                int line = e.Exception?.LineNumber ?? 0;
                int col = e.Exception?.LinePosition ?? 0;
                LogValidationAt("SHMX1020", line, col, "Schema validation failed: {0}", e.Message);
                valid = false;
            }
        };

        using XmlReader reader = XmlReader.Create(ManifestPath, settings);
        while (reader.Read())
        {
        }

        return valid;
    }

    private string? ResolveSchemaDirectory()
    {
        if (!string.IsNullOrWhiteSpace(SchemaDirectory))
        {
            return Directory.Exists(SchemaDirectory) ? SchemaDirectory : null;
        }

        string programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        if (string.IsNullOrWhiteSpace(programFilesX86))
        {
            return null;
        }

        string includeRoot = Path.Combine(programFilesX86, "Windows Kits", "10", "Include");
        if (!Directory.Exists(includeRoot))
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(WindowsSdkVersion))
        {
            string pinned = Path.Combine(includeRoot, WindowsSdkVersion!.Trim(), "winrt");
            return File.Exists(Path.Combine(pinned, "FoundationManifestSchema.xsd")) ? pinned : null;
        }

        Version? bestVersion = null;
        string? bestDir = null;
        foreach (string dir in Directory.GetDirectories(includeRoot, "10.*"))
        {
            string name = Path.GetFileName(dir);
            if (!Version.TryParse(name, out Version? v))
            {
                continue;
            }

            string winrtDir = Path.Combine(dir, "winrt");
            if (File.Exists(Path.Combine(winrtDir, "FoundationManifestSchema.xsd"))
                && File.Exists(Path.Combine(winrtDir, "AppxManifestTypes.xsd")))
            {
                if (bestVersion is null || v > bestVersion)
                {
                    bestVersion = v;
                    bestDir = winrtDir;
                }
            }
        }

        return bestDir;
    }

    private static XmlSchemaSet? GetOrCompileSchemaSet(string schemaDirectory)
    {
        lock (SchemaCacheLock)
        {
            if (CompiledSchemaCache.TryGetValue(schemaDirectory, out XmlSchemaSet? cached))
            {
                return cached;
            }
        }

        try
        {
            XmlSchemaSet set = new XmlSchemaSet { XmlResolver = null };
            XmlReaderSettings readerSettings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit };

            foreach (string path in Directory.GetFiles(schemaDirectory, "*.xsd"))
            {
                string fileName = Path.GetFileName(path);
                bool excluded = false;
                foreach (string prefix in ExcludedSchemaPrefixes)
                {
                    if (fileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    {
                        excluded = true;
                        break;
                    }
                }

                if (excluded)
                {
                    continue;
                }

                using XmlReader reader = XmlReader.Create(path, readerSettings);
                XmlSchema? schema = XmlSchema.Read(reader, null);
                if (schema is not null)
                {
                    set.Add(schema);
                }
            }

            foreach (string stub in SdkInternalStubSchemas)
            {
                using StringReader sr = new StringReader(stub);
                using XmlReader reader = XmlReader.Create(sr, readerSettings);
                XmlSchema? schema = XmlSchema.Read(reader, null);
                if (schema is not null && !set.Schemas(schema.TargetNamespace).Cast<XmlSchema>().Any())
                {
                    set.Add(schema);
                }
            }

            set.Compile();

            lock (SchemaCacheLock)
            {
                CompiledSchemaCache[schemaDirectory] = set;
            }

            return set;
        }
        catch (XmlSchemaException)
        {
            return null;
        }
        catch (XmlException)
        {
            return null;
        }
    }

    private bool ValidateAttribute(XElement element, string attributeName, string elementName)
    {
        if (string.IsNullOrEmpty(element.Attribute(attributeName)?.Value))
        {
            LogValidation("SHMX1004", element, "{0} is missing required '{1}' attribute", elementName, attributeName);
            return false;
        }

        return true;
    }

    private void LogValidation(string code, XObject? node, string message, params object[] args)
    {
        int line = 0;
        int col = 0;
        if (node is IXmlLineInfo info && info.HasLineInfo())
        {
            line = info.LineNumber;
            col = info.LinePosition;
        }

        (string file, int mappedLine, int mappedCol) = activeSourceMap is not null
            ? activeSourceMap.Resolve(node, line, col, ManifestPath)
            : (ManifestPath, line, col);

        LogValidationAtFile(code, file, mappedLine, mappedCol, message, args);
    }

    private void LogValidationAt(string code, int line, int col, string message, params object[] args)
    {
        (string file, int mappedLine, int mappedCol) = activeSourceMap is not null
            ? activeSourceMap.Resolve(null, line, col, ManifestPath)
            : (ManifestPath, line, col);

        LogValidationAtFile(code, file, mappedLine, mappedCol, message, args);
    }

    private void LogValidationAtFile(string code, string file, int line, int col, string message, params object[] args)
    {
        if (TreatWarningsAsErrors)
        {
            Log.LogError(null, code, null, file, line, col, 0, 0, message, args);
        }
        else
        {
            Log.LogWarning(null, code, null, file, line, col, 0, 0, message, args);
        }
    }
}