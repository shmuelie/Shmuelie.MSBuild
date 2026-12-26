package com.shmuelie.msbuild.msix

import java.nio.charset.StandardCharsets
import java.nio.file.Files
import java.nio.file.Path

data class MsixProjectRefEntry(
    val include: String,
    val layoutDir: String,
    val publishTarget: String = "",
)

data class MsixContentEntry(
    val include: String,
    val packagePath: String,
)

data class MsixProjectState(
    val projectPath: Path,
    val userFilePath: Path,
    val properties: MutableMap<String, String>,
    val projectReferences: MutableList<MsixProjectRefEntry>,
    val msixContents: MutableList<MsixContentEntry>,
)

data class MsBuildDiagnosticLine(
    val file: String,
    val line: Int,
    val column: Int,
    val severity: String,
    val code: String,
    val message: String,
)

object MsixProjectModel {
    private val diagnosticRegex = Regex(
        """^\s*([^\r\n(]+)\((\d+),(\d+)\):\s+(error|warning)\s+([A-Za-z]+\d+):\s+(.*?)\s*(?:\[.*\])?$""",
    )

    fun isMsixProjectXml(xml: String): Boolean =
        xml.contains("Shmuelie.MSBuild.MsixPackaging", ignoreCase = true)

    fun getUserFilePath(projectPath: Path): Path =
        projectPath.resolveSibling("${projectPath.fileName}.user")

    fun loadProjectState(projectPath: Path, metadata: MsixSchemaMetadata): MsixProjectState {
        val userPath = getUserFilePath(projectPath)
        val projectXml = if (Files.exists(projectPath)) Files.readString(projectPath, StandardCharsets.UTF_8) else ""
        val userXml = if (Files.exists(userPath)) Files.readString(userPath, StandardCharsets.UTF_8) else ""

        val props = linkedMapOf<String, String>()
        for (prop in metadata.properties) {
            readProperty(projectXml, prop.name)?.let { props[prop.name] = it }
            readProperty(userXml, prop.name)?.let { props[prop.name] = it }
        }

        return MsixProjectState(
            projectPath = projectPath,
            userFilePath = userPath,
            properties = props,
            projectReferences = parseProjectReferences(projectXml).toMutableList(),
            msixContents = parseMsixContents(projectXml).toMutableList(),
        )
    }

    fun saveProjectState(state: MsixProjectState, metadata: MsixSchemaMetadata) {
        var projectXml = if (Files.exists(state.projectPath)) {
            Files.readString(state.projectPath, StandardCharsets.UTF_8)
        } else {
            "<Project Sdk=\"Shmuelie.MSBuild.MsixPackaging\">\n</Project>\n"
        }

        var userXml = if (Files.exists(state.userFilePath)) {
            Files.readString(state.userFilePath, StandardCharsets.UTF_8)
        } else {
            ""
        }
        var userDirty = false

        for (prop in metadata.properties) {
            if (!state.properties.containsKey(prop.name)) {
                continue
            }
            val value = state.properties[prop.name].orEmpty()
            if (prop.persistence == "UserFile") {
                val baseUser = userXml.ifEmpty { "<Project>\n</Project>\n" }
                val next = setPropertyInXml(baseUser, prop.name, value)
                if (next != userXml) {
                    userXml = next
                    userDirty = true
                }
            } else {
                projectXml = setPropertyInXml(projectXml, prop.name, value)
            }
        }

        projectXml = updateItemsInXml(projectXml, state.projectReferences, state.msixContents)
        Files.writeString(state.projectPath, projectXml, StandardCharsets.UTF_8)
        if (userDirty || Files.exists(state.userFilePath)) {
            Files.writeString(state.userFilePath, userXml, StandardCharsets.UTF_8)
        }
    }

    fun readProperty(xml: String, name: String): String? {
        val regex = Regex("<${Regex.escape(name)}(?:\\s[^>]*)?>([^<]*)</${Regex.escape(name)}>")
        return regex.findAll(xml).lastOrNull()?.groupValues?.get(1)?.trim()?.let(::unescapeXml)
    }

    fun setPropertyInXml(xml: String, name: String, value: String): String {
        val eol = if (xml.contains("\r\n")) "\r\n" else "\n"
        val trimmed = value.trim()
        val tagRegex = Regex("[ \\t]*<${Regex.escape(name)}(?:\\s[^>]*)?>[^<]*</${Regex.escape(name)}>[ \\t]*(?:\\r?\\n)?")

        if (trimmed.isEmpty()) {
            return tagRegex.replace(xml, "")
        }

        val escaped = escapeXml(trimmed)
        if (tagRegex.containsMatchIn(xml)) {
            return tagRegex.replaceFirst(xml, "    <$name>$escaped</$name>$eol")
        }

        val pgClose = xml.indexOf("</PropertyGroup>")
        if (pgClose >= 0) {
            val before = xml.substring(0, pgClose)
            val after = xml.substring(pgClose)
            val sep = if (before.endsWith("\n")) "" else eol
            return "$before$sep    <$name>$escaped</$name>$eol  ${after.trimStart()}"
        }

        val projClose = xml.lastIndexOf("</Project>")
        val block = "  <PropertyGroup>$eol    <$name>$escaped</$name>$eol  </PropertyGroup>$eol"
        return if (projClose >= 0) {
            xml.substring(0, projClose) + block + xml.substring(projClose)
        } else {
            "<Project>$eol$block</Project>$eol"
        }
    }

    fun parseProjectReferences(xml: String): List<MsixProjectRefEntry> {
        val regex = Regex("<ProjectReference\\b([^>]*?)(?:/>|>([\\s\\S]*?)</ProjectReference>)")
        return regex.findAll(xml).mapNotNull { match ->
            val attrs = parseAttributes(match.groupValues[1])
            val include = attrs["Include"]?.takeIf { it.isNotBlank() } ?: return@mapNotNull null
            MsixProjectRefEntry(
                include = include,
                layoutDir = attrs["LayoutDir"].orEmpty(),
                publishTarget = attrs["PublishTarget"].orEmpty(),
            )
        }.toList()
    }

    fun parseMsixContents(xml: String): List<MsixContentEntry> {
        val regex = Regex("<MsixContent\\b([^>]*?)(?:/>|>([\\s\\S]*?)</MsixContent>)")
        return regex.findAll(xml).mapNotNull { match ->
            val attrs = parseAttributes(match.groupValues[1])
            val include = attrs["Include"]?.takeIf { it.isNotBlank() } ?: return@mapNotNull null
            MsixContentEntry(
                include = include,
                packagePath = attrs["PackagePath"].orEmpty(),
            )
        }.toList()
    }

    fun updateItemsInXml(
        xml: String,
        refs: List<MsixProjectRefEntry>,
        contents: List<MsixContentEntry>,
    ): String {
        val eol = if (xml.contains("\r\n")) "\r\n" else "\n"
        val stripped = xml
            .replace(Regex("[ \\t]*<ProjectReference\\b[^>]*?(?:/>|>[\\s\\S]*?</ProjectReference>)[ \\t]*\\r?\\n?"), "")
            .replace(Regex("[ \\t]*<MsixContent\\b[^>]*?(?:/>|>[\\s\\S]*?</MsixContent>)[ \\t]*\\r?\\n?"), "")

        val lines = mutableListOf<String>()
        for (ref in refs) {
            if (ref.include.isBlank()) continue
            val attrs = mutableListOf("Include=\"${escapeXml(ref.include.trim())}\"")
            if (ref.layoutDir.isNotBlank()) attrs.add("LayoutDir=\"${escapeXml(ref.layoutDir.trim())}\"")
            if (ref.publishTarget.isNotBlank()) attrs.add("PublishTarget=\"${escapeXml(ref.publishTarget.trim())}\"")
            lines.add("    <ProjectReference ${attrs.joinToString(" ")} />")
        }
        for (content in contents) {
            if (content.include.isBlank()) continue
            val attrs = mutableListOf("Include=\"${escapeXml(content.include.trim())}\"")
            if (content.packagePath.isNotBlank()) attrs.add("PackagePath=\"${escapeXml(content.packagePath.trim())}\"")
            lines.add("    <MsixContent ${attrs.joinToString(" ")} />")
        }
        if (lines.isEmpty()) return stripped

        val block = lines.joinToString(eol) + eol
        val itemGroupClose = stripped.indexOf("</ItemGroup>")
        if (itemGroupClose >= 0) {
            val before = stripped.substring(0, itemGroupClose)
            val after = stripped.substring(itemGroupClose)
            val prefix = if (before.endsWith("\n")) "" else eol
            return "$before$prefix$block  ${after.trimStart()}"
        }

        val projClose = stripped.lastIndexOf("</Project>")
        val newGroup = "  <ItemGroup>$eol$block  </ItemGroup>$eol"
        return if (projClose >= 0) {
            stripped.substring(0, projClose) + newGroup + stripped.substring(projClose)
        } else {
            stripped + eol + newGroup
        }
    }

    fun buildMsBuildArgs(
        projectPath: String,
        target: String,
        configuration: String = "Debug",
        extraProperties: Map<String, String> = emptyMap(),
    ): List<String> {
        val args = mutableListOf("msbuild", projectPath, "-nologo", "-v:minimal", "-p:Configuration=$configuration")
        if (target != "Build") {
            args.add("-t:$target")
        }
        for ((k, v) in extraProperties.toSortedMap()) {
            args.add("-p:$k=$v")
        }
        return args
    }

    fun parseMsBuildDiagnostic(line: String): MsBuildDiagnosticLine? {
        val match = diagnosticRegex.matchEntire(line) ?: return null
        return MsBuildDiagnosticLine(
            file = match.groupValues[1].trim(),
            line = match.groupValues[2].toIntOrNull() ?: 1,
            column = match.groupValues[3].toIntOrNull() ?: 1,
            severity = match.groupValues[4],
            code = match.groupValues[5],
            message = match.groupValues[6].trim(),
        )
    }

    private fun parseAttributes(text: String): Map<String, String> {
        val attrs = linkedMapOf<String, String>()
        val regex = Regex("""([A-Za-z0-9_.:-]+)\s*=\s*"([^"]*)"""")
        for (m in regex.findAll(text)) {
            attrs[m.groupValues[1]] = unescapeXml(m.groupValues[2])
        }
        return attrs
    }

    private fun escapeXml(s: String): String = s
        .replace("&", "&amp;")
        .replace("<", "&lt;")
        .replace(">", "&gt;")
        .replace("\"", "&quot;")

    private fun unescapeXml(s: String): String = s
        .replace("&quot;", "\"")
        .replace("&gt;", ">")
        .replace("&lt;", "<")
        .replace("&amp;", "&")
}
