package com.shmuelie.msbuild.msix

import com.google.gson.Gson
import java.io.InputStream
import java.io.InputStreamReader
import java.nio.charset.StandardCharsets

data class MsixCategory(
    val name: String,
    val displayName: String,
)

data class MsixEnumValue(
    val name: String,
    val displayName: String,
    val description: String? = null,
)

data class MsixPropertyMetadata(
    val name: String,
    val category: String,
    val displayName: String,
    val description: String,
    val type: String,
    val persistence: String,
    val inPropertyPage: Boolean,
    val enumValues: List<MsixEnumValue>? = null,
)

data class MsixItemField(
    val name: String,
    val type: String,
    val description: String,
    val enumValues: List<String>? = null,
)

data class MsixItemMetadata(
    val name: String,
    val description: String,
    val metadata: List<MsixItemField>,
)

data class MsixSchemaMetadata(
    val schemaVersion: String,
    val sdkId: String,
    val categories: List<MsixCategory>,
    val properties: List<MsixPropertyMetadata>,
    val items: List<MsixItemMetadata>,
)

object MsixMetadataLoader {
    private val gson = Gson()
    private val fourPartVersionRegex = Regex("^\\d{1,5}\\.\\d{1,5}\\.\\d{1,5}\\.\\d{1,5}$")

    @Volatile
    private var cached: MsixSchemaMetadata? = null

    fun load(): MsixSchemaMetadata {
        cached?.let { return it }
        val stream = MsixMetadataLoader::class.java.getResourceAsStream("/schemas/msix-metadata.json")
            ?: error("Bundled /schemas/msix-metadata.json resource not found.")
        return loadFromStream(stream).also { cached = it }
    }

    fun loadFromStream(stream: InputStream): MsixSchemaMetadata {
        InputStreamReader(stream, StandardCharsets.UTF_8).use { reader ->
            return gson.fromJson(reader, MsixSchemaMetadata::class.java)
        }
    }

    fun resolveSchemaResourceForFileName(fileName: String): String? {
        val lower = fileName.lowercase()
        return when {
            lower == "appxfragment.xml" || lower.endsWith(".appxfragment.xml") -> "/schemas/AppxFragment.xsd"
            lower == "package.base.appxmanifest" || lower.endsWith(".base.appxmanifest") -> "/schemas/PackageBaseAppxManifest.xsd"
            lower.endsWith(".msbuildproj") || lower.endsWith(".msbuildproj.user") -> "/schemas/MsixPackaging.Project.xsd"
            else -> null
        }
    }

    fun validatePropertyValue(metadata: MsixSchemaMetadata, propertyName: String, rawValue: String): String? {
        val trimmed = rawValue.trim()
        if (trimmed.isEmpty() || trimmed.contains("$(")) {
            return null
        }

        val prop = metadata.properties.firstOrNull { it.name == propertyName } ?: return null
        return when {
            prop.type == "bool" && trimmed != "true" && trimmed != "false" ->
                "Property '$propertyName' expects 'true' or 'false', got '$trimmed'."
            prop.type == "enum" && prop.enumValues != null -> {
                val allowed = prop.enumValues.map { it.name }
                if (!allowed.contains(trimmed)) {
                    "Property '$propertyName' has invalid value '$trimmed'. Allowed values: ${allowed.filter { it.isNotEmpty() }.joinToString(", ")}."
                } else {
                    null
                }
            }
            propertyName == "MsixPackageVersion" && !fourPartVersionRegex.matches(trimmed) ->
                "MsixPackageVersion '$trimmed' must be a four-part numeric version (e.g. 1.0.0.0)."
            else -> null
        }
    }
}
