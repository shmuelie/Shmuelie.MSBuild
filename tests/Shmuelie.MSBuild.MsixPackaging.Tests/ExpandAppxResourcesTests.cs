// Copyright (c) Shmueli Englard. All rights reserved.
// Licensed under the MIT license.

using System.Xml.Linq;
using Shmuelie.MSBuild.MsixPackaging.Tasks;

namespace Shmuelie.MSBuild.MsixPackaging.Tests;

public sealed class ExpandAppxResourcesTests : IDisposable
{
    private readonly string tempDir;

    public ExpandAppxResourcesTests()
    {
        tempDir = Path.Combine(Path.GetTempPath(), "ShmuelieMsixRes_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(tempDir))
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void Execute_ExpandsXGenerateAndDiscoversQualifiersAndPriFiles()
    {
        string layout = Path.Combine(tempDir, "layout");
        Directory.CreateDirectory(Path.Combine(layout, "Strings", "fr-FR"));
        Directory.CreateDirectory(Path.Combine(layout, "Images", "scale-200"));
        Directory.CreateDirectory(Path.Combine(layout, "SubApp"));

        File.WriteAllText(Path.Combine(layout, "Strings", "fr-FR", "Resources.resw"), "<root />");
        File.WriteAllText(Path.Combine(layout, "Images", "scale-200", "Logo.png"), "png");
        File.WriteAllText(Path.Combine(layout, "Images", "Banner.lang-ja-JP.dxfl-dx11.png"), "png");
        File.WriteAllText(Path.Combine(layout, "SubApp", "SubApp.pri"), "pri");
        File.WriteAllText(Path.Combine(layout, "resources.pri"), "root-pri");

        string manifestPath = Path.Combine(layout, "AppxManifest.xml");
        File.WriteAllText(manifestPath, """
            <?xml version="1.0" encoding="utf-8"?>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Resources>
                <Resource Language="x-generate" />
              </Resources>
            </Package>
            """);

        MockBuildEngine engine = new MockBuildEngine();
        ExpandAppxResources task = new ExpandAppxResources
        {
            BuildEngine = engine,
            ManifestPath = manifestPath,
            LayoutDir = layout,
            DefaultLanguage = "en-US",
        };

        Assert.True(task.Execute());
        Assert.Empty(engine.Errors);
        Assert.True(task.HasQualifiedResources);

        string[] languages = task.DiscoveredLanguages.Select(i => i.ItemSpec).ToArray();
        Assert.Equal(["en-US", "fr-FR", "ja-JP"], languages);
        Assert.Contains(task.DiscoveredScales, i => i.ItemSpec == "200");
        Assert.Contains(task.DiscoveredDxFeatureLevels, i => i.ItemSpec.Equals("dx11", StringComparison.OrdinalIgnoreCase));
        Assert.Single(task.ExistingPriFiles);
        Assert.EndsWith("SubApp.pri", task.ExistingPriFiles[0].ItemSpec, StringComparison.OrdinalIgnoreCase);

        string expanded = File.ReadAllText(manifestPath);
        Assert.DoesNotContain("x-generate", expanded, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Language=\"en-US\"", expanded, StringComparison.Ordinal);
        Assert.Contains("Language=\"fr-FR\"", expanded, StringComparison.Ordinal);
        Assert.Contains("Language=\"ja-JP\"", expanded, StringComparison.Ordinal);
    }

    [Fact]
    public void PatchPriConfig_AddsPriIndexerAndAutoResourcePackagesIdempotently()
    {
        string priConfigPath = Path.Combine(tempDir, "priconfig.xml");
        File.WriteAllText(priConfigPath, """
            <?xml version="1.0" encoding="UTF-8"?>
            <resources targetOsVersion="10.0.0" majorVersion="1">
              <index root="\" startIndexAt="\">
                <default><qualifier name="Language" value="en-US" /></default>
                <indexer-config type="folder" foldernameAsQualifier="true" />
              </index>
            </resources>
            """);

        ExpandAppxResources.PatchPriConfig(priConfigPath, enablePriMerge: true, autoResourceQualifiers: "Language|Scale|DXFeatureLevel");
        ExpandAppxResources.PatchPriConfig(priConfigPath, enablePriMerge: true, autoResourceQualifiers: "Language|Scale");

        XDocument doc = XDocument.Load(priConfigPath);
        Assert.Single(doc.Descendants("indexer-config"), e => e.Attribute("type")?.Value == "PRI");
        string[] qualifiers = doc.Descendants("autoResourcePackage").Select(e => e.Attribute("qualifier")?.Value ?? string.Empty).ToArray();
        Assert.Equal(["Language", "Scale", "DXFeatureLevel"], qualifiers);
    }
}