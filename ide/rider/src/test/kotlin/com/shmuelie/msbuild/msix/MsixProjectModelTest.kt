package com.shmuelie.msbuild.msix

import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertFalse
import org.junit.jupiter.api.Assertions.assertNotNull
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test
import org.junit.jupiter.api.io.TempDir
import java.nio.charset.StandardCharsets
import java.nio.file.Files
import java.nio.file.Path

class MsixProjectModelTest {
    @Test
    fun persistsProjectAndUserSettingsAndItems(@TempDir tempDir: Path) {
        val metadata = MsixMetadataLoader.load()
        val projPath = tempDir.resolve("Demo.msbuildproj")
        Files.writeString(
            projPath,
            """
            <Project Sdk="Shmuelie.MSBuild.MsixPackaging/1.1.0">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <MsixFileName>Initial</MsixFileName>
              </PropertyGroup>
              <ItemGroup>
                <ProjectReference Include="..\AppA\AppA.csproj" LayoutDir="AppA" />
              </ItemGroup>
            </Project>
            """.trimIndent() + "\n",
            StandardCharsets.UTF_8,
        )

        val state = MsixProjectModel.loadProjectState(projPath, metadata)
        assertEquals("Initial", state.properties["MsixFileName"])
        assertEquals(1, state.projectReferences.size)

        state.properties["MsixFileName"] = "Updated"
        state.properties["MsixDeployMode"] = "msix"
        state.projectReferences.add(MsixProjectRefEntry("..\\AppB\\AppB.csproj", "AppB", "Build"))
        state.msixContents.add(MsixContentEntry("docs\\LICENSE.txt", "LICENSE.txt"))

        MsixProjectModel.saveProjectState(state, metadata)

        val projXml = Files.readString(projPath, StandardCharsets.UTF_8)
        val userXml = Files.readString(MsixProjectModel.getUserFilePath(projPath), StandardCharsets.UTF_8)
        assertTrue(projXml.contains("<MsixFileName>Updated</MsixFileName>"))
        assertFalse(projXml.contains("<MsixDeployMode>"))
        assertTrue(userXml.contains("<MsixDeployMode>msix</MsixDeployMode>"))
        assertTrue(projXml.contains("LayoutDir=\"AppB\" PublishTarget=\"Build\""))
        assertTrue(projXml.contains("<MsixContent Include=\"docs\\LICENSE.txt\" PackagePath=\"LICENSE.txt\" />"))
    }

    @Test
    fun buildsMsBuildArgsAndParsesShmxDiagnostics() {
        val args = MsixProjectModel.buildMsBuildArgs(
            projectPath = "Demo.msbuildproj",
            target = "BundleMsix",
            configuration = "Release",
            extraProperties = mapOf("MsixBundleEnabled" to "true"),
        )
        assertTrue(args.contains("-t:BundleMsix"))
        assertTrue(args.contains("-p:MsixBundleEnabled=true"))

        val diag = MsixProjectModel.parseMsBuildDiagnostic(
            "  C:\\repo\\App\\AppxFragment.xml(3,5): error SHMX1009: Duplicate Application Id: 'App1' [C:\\repo\\Pkg.msbuildproj]",
        )
        assertNotNull(diag)
        assertEquals("C:\\repo\\App\\AppxFragment.xml", diag!!.file)
        assertEquals(3, diag.line)
        assertEquals(5, diag.column)
        assertEquals("SHMX1009", diag.code)
    }
}
