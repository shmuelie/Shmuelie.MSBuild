// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;

namespace Shmuelie.MSBuild.MsixPackaging.Tests;

public sealed class SchemaValidationTests
{
    private static readonly string RepoRoot = FindRepoRoot();
    private static readonly string SchemasDir = Path.Combine(RepoRoot, "src", "Shmuelie.MSBuild.MsixPackaging", "schemas");
    private static readonly string PropertyPagePath = Path.Combine(RepoRoot, "src", "Shmuelie.MSBuild.MsixPackaging", "Sdk", "Shmuelie.MSBuild.MsixPackaging.PropertyPage.xaml");

    [Theory]
    [InlineData("AppxFragment.xsd")]
    [InlineData("PackageBaseAppxManifest.xsd")]
    [InlineData("MsixPackaging.Project.xsd")]
    [InlineData("MsixPackaging.MSBuild.xsd")]
    public void Schema_CompilesWithoutErrors(string schemaFileName)
    {
        string schemaPath = Path.Combine(SchemasDir, schemaFileName);
        Assert.True(File.Exists(schemaPath), $"Missing schema file: {schemaPath}");

        List<string> diagnostics = [];
        XmlSchemaSet schemaSet = CompileSchema(schemaPath, diagnostics);

        Assert.True(schemaSet.IsCompiled);
        Assert.Empty(diagnostics);
    }

    [Theory]
    [InlineData("samples", "MsixPackaging", "SamplePackaging.msbuildproj")]
    [InlineData("eng", "consumer-msix", "MsixSmoke.msbuildproj")]
    [InlineData("src", "Shmuelie.MSBuild.MsixPackaging.Templates", "templates", "msixpkg", "MyMsixPackage.msbuildproj")]
    public void SampleAndTemplateProjects_ValidateAgainstProjectSchema(params string[] relativeSegments)
    {
        string projectPath = Path.Combine([RepoRoot, .. relativeSegments]);
        string schemaPath = Path.Combine(SchemasDir, "MsixPackaging.Project.xsd");

        List<string> errors = ValidateXmlFile(projectPath, schemaPath);
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("samples", "MsixPackaging", "Package.base.appxmanifest")]
    [InlineData("eng", "consumer-msix", "Package.base.appxmanifest")]
    [InlineData("src", "Shmuelie.MSBuild.MsixPackaging.Templates", "templates", "msixpkg", "Package.base.appxmanifest")]
    [InlineData("src", "Shmuelie.MSBuild.MsixPackaging.Templates", "templates", "msixmanifest", "Package.base.appxmanifest")]
    public void BaseManifestTemplates_ValidateAgainstBaseManifestSchema(params string[] relativeSegments)
    {
        string manifestPath = Path.Combine([RepoRoot, .. relativeSegments]);
        string schemaPath = Path.Combine(SchemasDir, "PackageBaseAppxManifest.xsd");

        List<string> errors = ValidateXmlFile(manifestPath, schemaPath);
        Assert.Empty(errors);
    }

    [Theory]
    [InlineData("samples", "MsixPackaging", "SampleConsoleApp", "AppxFragment.xml")]
    [InlineData("samples", "MsixPackaging", "SampleWpfApp", "AppxFragment.xml")]
    [InlineData("samples", "MsixPackaging", "SampleWinFormsApp", "AppxFragment.xml")]
    [InlineData("eng", "consumer-msix", "App", "AppxFragment.xml")]
    public void SampleFragments_ValidateAgainstAppxFragmentSchema(params string[] relativeSegments)
    {
        string fragmentPath = Path.Combine([RepoRoot, .. relativeSegments]);
        string schemaPath = Path.Combine(SchemasDir, "AppxFragment.xsd");
        string xml = InjectPredeclaredNamespaces(File.ReadAllText(fragmentPath));

        List<string> errors = ValidateXmlString(xml, schemaPath);
        Assert.Empty(errors);
    }

    [Fact]
    public void StructuredAppxFragment_ValidatesAgainstAppxFragmentSchema()
    {
        string fragmentXml = """
            <AppxFragment
              xmlns:uap3="http://schemas.microsoft.com/appx/manifest/uap/windows10/3"
              xmlns:uap5="http://schemas.microsoft.com/appx/manifest/uap/windows10/5"
              xmlns:rescap="http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities">
              <Application Id="DemoApp" Executable="DemoApp\DemoApp.exe" EntryPoint="Windows.FullTrustApplication">
                <uap3:VisualElements DisplayName="Demo" Description="Demo" Square150x150Logo="Images\Logo.png" Square44x44Logo="Images\Logo.png" BackgroundColor="transparent" />
              </Application>
              <Capability Name="internetClient" />
              <rescap:Capability Name="broadFileSystemAccess" />
              <DeviceCapability Name="webcam" />
              <uap5:Extension Category="windows.appExtensionHost" />
              <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.17763.0" MaxVersionTested="10.0.26100.0" />
              <PackageDependency Name="Microsoft.VCLibs.140.00.UWPDesktop" MinVersion="14.0.30704.0" Publisher="CN=Microsoft Corporation" />
            </AppxFragment>
            """;

        string schemaPath = Path.Combine(SchemasDir, "AppxFragment.xsd");
        List<string> errors = ValidateXmlString(fragmentXml, schemaPath);
        Assert.Empty(errors);
    }

    [Fact]
    public void InvalidAppxFragment_MissingRequiredApplicationId_FailsSchemaValidation()
    {
        string invalidXml = """
            <Application Executable="DemoApp\DemoApp.exe" EntryPoint="Windows.FullTrustApplication" />
            """;

        string schemaPath = Path.Combine(SchemasDir, "AppxFragment.xsd");
        List<string> errors = ValidateXmlString(invalidXml, schemaPath);
        Assert.NotEmpty(errors);
    }

    [Fact]
    public void XmlCatalog_ReferencesExistingSchemas()
    {
        string catalogPath = Path.Combine(SchemasDir, "catalog.xml");
        XDocument catalog = XDocument.Load(catalogPath);
        XNamespace ns = "urn:oasis:names:tc:entity:xmlns:xml:catalog";

        List<XElement> uriEntries = catalog.Descendants(ns + "uri").ToList();
        Assert.NotEmpty(uriEntries);

        foreach (XElement entry in uriEntries)
        {
            string? relativeUri = entry.Attribute("uri")?.Value;
            Assert.False(string.IsNullOrWhiteSpace(relativeUri));
            Assert.True(File.Exists(Path.Combine(SchemasDir, relativeUri!)), $"Catalog entry references missing file: {relativeUri}");
        }
    }

    [Fact]
    public void MetadataJson_MatchesPropertyPageXaml()
    {
        string metadataPath = Path.Combine(SchemasDir, "msix-metadata.json");
        using JsonDocument metadataDoc = JsonDocument.Parse(File.ReadAllText(metadataPath));
        JsonElement root = metadataDoc.RootElement;

        XDocument propertyPage = XDocument.Load(PropertyPagePath);
        XNamespace ruleNs = "http://schemas.microsoft.com/build/2009/properties";

        List<string> expectedCategories = propertyPage.Descendants(ruleNs + "Category")
            .Select(c => c.Attribute("Name")!.Value)
            .ToList();
        List<string> actualCategories = root.GetProperty("categories")
            .EnumerateArray()
            .Select(c => c.GetProperty("name").GetString()!)
            .ToList();
        Assert.Equal(expectedCategories, actualCategories);

        Dictionary<string, JsonElement> metadataProps = root.GetProperty("properties")
            .EnumerateArray()
            .ToDictionary(p => p.GetProperty("name").GetString()!, StringComparer.Ordinal);

        List<XElement> xamlProperties = propertyPage.Root!
            .Elements()
            .Where(e => e.Name.LocalName is "StringProperty" or "BoolProperty" or "EnumProperty")
            .ToList();

        Assert.NotEmpty(xamlProperties);
        foreach (XElement xamlProp in xamlProperties)
        {
            string name = xamlProp.Attribute("Name")!.Value;
            Assert.True(metadataProps.TryGetValue(name, out JsonElement jsonProp), $"Property '{name}' from PropertyPage.xaml is missing in msix-metadata.json.");
            Assert.True(jsonProp.GetProperty("inPropertyPage").GetBoolean(), $"Property '{name}' should have inPropertyPage=true.");
            Assert.Equal(xamlProp.Attribute("Category")!.Value, jsonProp.GetProperty("category").GetString());

            string expectedPersistence = xamlProp.Descendants(ruleNs + "DataSource").First().Attribute("Persistence")!.Value;
            Assert.Equal(expectedPersistence, jsonProp.GetProperty("persistence").GetString());
        }
    }

    [Fact]
    public void SharedSnippetsJson_ParsesAndContainsCoreSnippets()
    {
        string snippetsPath = Path.Combine(SchemasDir, "snippets", "msix-packaging.json");
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(snippetsPath));

        HashSet<string> prefixes = doc.RootElement.EnumerateObject()
            .Select(p => p.Value.GetProperty("prefix").GetString()!)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Contains("msixproj", prefixes);
        Assert.Contains("msixmanifest", prefixes);
        Assert.Contains("appxfrag", prefixes);
        Assert.Contains("appxfrag-structured", prefixes);
    }

    private static XmlSchemaSet CompileSchema(string schemaPath, List<string> diagnostics)
    {
        XmlSchemaSet schemaSet = new XmlSchemaSet { XmlResolver = null };
        schemaSet.ValidationEventHandler += (_, e) => diagnostics.Add($"{e.Severity}: {e.Message}");

        XmlReaderSettings settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit };
        using XmlReader reader = XmlReader.Create(schemaPath, settings);
        XmlSchema? schema = XmlSchema.Read(reader, (_, e) => diagnostics.Add($"{e.Severity}: {e.Message}"));
        Assert.NotNull(schema);
        schemaSet.Add(schema!);
        schemaSet.Compile();
        return schemaSet;
    }

    private static List<string> ValidateXmlFile(string xmlPath, string schemaPath)
    {
        return ValidateXmlString(File.ReadAllText(xmlPath), schemaPath);
    }

    private static List<string> ValidateXmlString(string xmlContent, string schemaPath)
    {
        List<string> schemaErrors = [];
        XmlSchemaSet schemaSet = CompileSchema(schemaPath, schemaErrors);
        Assert.Empty(schemaErrors);

        List<string> errors = [];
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
                errors.Add($"Line {e.Exception?.LineNumber}: {e.Message}");
            }
        };

        using StringReader sr = new StringReader(xmlContent);
        using XmlReader reader = XmlReader.Create(sr, settings);
        while (reader.Read())
        {
        }

        return errors;
    }

    private static string InjectPredeclaredNamespaces(string fragmentXml)
    {
        string trimmed = fragmentXml.TrimStart();
        int insertIndex = trimmed.IndexOfAny([' ', '\r', '\n', '\t', '>']);
        if (insertIndex < 0)
        {
            return fragmentXml;
        }

        const string nsAttrs =
            " xmlns:uap=\"http://schemas.microsoft.com/appx/manifest/uap/windows10\"" +
            " xmlns:uap3=\"http://schemas.microsoft.com/appx/manifest/uap/windows10/3\"" +
            " xmlns:uap5=\"http://schemas.microsoft.com/appx/manifest/uap/windows10/5\"" +
            " xmlns:desktop=\"http://schemas.microsoft.com/appx/manifest/desktop/windows10\"" +
            " xmlns:desktop6=\"http://schemas.microsoft.com/appx/manifest/desktop/windows10/6\"" +
            " xmlns:rescap=\"http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities\"";

        return trimmed.Insert(insertIndex, nsAttrs);
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo? dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Shmuelie.MSBuild.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not locate repository root containing Shmuelie.MSBuild.slnx.");
    }
}