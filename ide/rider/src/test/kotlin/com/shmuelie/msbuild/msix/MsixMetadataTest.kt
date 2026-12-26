package com.shmuelie.msbuild.msix

import org.junit.jupiter.api.Assertions.assertEquals
import org.junit.jupiter.api.Assertions.assertNotNull
import org.junit.jupiter.api.Assertions.assertNull
import org.junit.jupiter.api.Assertions.assertTrue
import org.junit.jupiter.api.Test

class MsixMetadataTest {
    @Test
    fun loadsBundledMetadataWithAllCategoriesAndItems() {
        val metadata = MsixMetadataLoader.load()
        assertEquals("Shmuelie.MSBuild.MsixPackaging", metadata.sdkId)
        assertEquals(7, metadata.categories.size)
        assertTrue(metadata.properties.any { it.name == "MsixFileName" })
        assertTrue(metadata.properties.any { it.name == "MsixDeployMode" && it.persistence == "UserFile" })
        assertTrue(metadata.items.any { it.name == "ProjectReference" && it.metadata.any { m -> m.name == "LayoutDir" } })
        assertTrue(metadata.items.any { it.name == "MsixContent" && it.metadata.any { m -> m.name == "PackagePath" } })
    }

    @Test
    fun resolvesBundledXsdSchemaResourcesByFileName() {
        assertEquals("/schemas/AppxFragment.xsd", MsixMetadataLoader.resolveSchemaResourceForFileName("AppxFragment.xml"))
        assertEquals("/schemas/PackageBaseAppxManifest.xsd", MsixMetadataLoader.resolveSchemaResourceForFileName("Package.base.appxmanifest"))
        assertEquals("/schemas/MsixPackaging.Project.xsd", MsixMetadataLoader.resolveSchemaResourceForFileName("Demo.msbuildproj"))
        assertNull(MsixMetadataLoader.resolveSchemaResourceForFileName("Program.cs"))

        for (resource in listOf(
            "/schemas/AppxFragment.xsd",
            "/schemas/PackageBaseAppxManifest.xsd",
            "/schemas/MsixPackaging.Project.xsd",
            "/schemas/MsixPackaging.MSBuild.xsd",
            "/schemas/catalog.xml",
            "/liveTemplates/MsixPackaging.xml",
        )) {
            assertNotNull(javaClass.getResource(resource), "Missing bundled plugin resource: $resource")
        }
    }

    @Test
    fun validatesPropertyValuesAgainstMetadata() {
        val metadata = MsixMetadataLoader.load()
        assertNull(MsixMetadataLoader.validatePropertyValue(metadata, "MsixDeployMode", "layout"))
        assertNull(MsixMetadataLoader.validatePropertyValue(metadata, "MsixDeployMode", "\$(CustomMode)"))
        assertNotNull(MsixMetadataLoader.validatePropertyValue(metadata, "MsixDeployMode", "invalid"))
        assertNotNull(MsixMetadataLoader.validatePropertyValue(metadata, "MsixSigningEnabled", "yes"))
        assertNull(MsixMetadataLoader.validatePropertyValue(metadata, "MsixPackageVersion", "1.2.3.4"))
        assertNotNull(MsixMetadataLoader.validatePropertyValue(metadata, "MsixPackageVersion", "1.2"))
    }
}
