package com.shmuelie.msbuild.msix

import com.intellij.execution.configurations.GeneralCommandLine
import com.intellij.execution.filters.TextConsoleBuilderFactory
import com.intellij.execution.process.OSProcessHandler
import com.intellij.execution.ui.ConsoleView
import com.intellij.openapi.actionSystem.ActionUpdateThread
import com.intellij.openapi.actionSystem.AnAction
import com.intellij.openapi.actionSystem.AnActionEvent
import com.intellij.openapi.actionSystem.CommonDataKeys
import com.intellij.openapi.wm.ToolWindowId
import com.intellij.openapi.wm.ToolWindowManager
import com.intellij.ui.content.ContentFactory
import java.nio.file.Path

private fun resolveSelectedMsixProject(e: AnActionEvent): Path? {
    val vf = e.getData(CommonDataKeys.VIRTUAL_FILE) ?: return null
    return if (vf.name.endsWith(".msbuildproj", ignoreCase = true)) {
        Path.of(vf.path)
    } else {
        null
    }
}

class OpenMsixPropertiesAction : AnAction("MSIX Packaging Properties...") {
    override fun getActionUpdateThread(): ActionUpdateThread = ActionUpdateThread.BGT

    override fun update(e: AnActionEvent) {
        e.presentation.isEnabledAndVisible = resolveSelectedMsixProject(e) != null
    }

    override fun actionPerformed(e: AnActionEvent) {
        val path = resolveSelectedMsixProject(e) ?: return
        MsixPropertiesDialog(e.project, path, MsixMetadataLoader.load()).show()
    }
}

abstract class BaseMsixTargetAction(
    text: String,
    private val target: String,
    private val configuration: String = "Debug",
    private val extraProperties: Map<String, String> = emptyMap(),
) : AnAction(text) {
    override fun getActionUpdateThread(): ActionUpdateThread = ActionUpdateThread.BGT

    override fun update(e: AnActionEvent) {
        e.presentation.isEnabledAndVisible = resolveSelectedMsixProject(e) != null
    }

    override fun actionPerformed(e: AnActionEvent) {
        val project = e.project ?: return
        val projectPath = resolveSelectedMsixProject(e) ?: return
        val args = MsixProjectModel.buildMsBuildArgs(
            projectPath = projectPath.toString(),
            target = target,
            configuration = configuration,
            extraProperties = extraProperties,
        )

        val commandLine = GeneralCommandLine("dotnet")
            .withParameters(args)
            .withWorkDirectory(projectPath.parent.toFile())
        val handler = OSProcessHandler(commandLine)

        val console: ConsoleView = TextConsoleBuilderFactory.getInstance().createBuilder(project).console
        console.attachToProcess(handler)

        val toolWindow = ToolWindowManager.getInstance(project).getToolWindow(ToolWindowId.RUN)
        if (toolWindow != null) {
            val content = ContentFactory.getInstance().createContent(console.component, "MSIX: $target", false)
            toolWindow.contentManager.addContent(content)
            toolWindow.contentManager.setSelectedContent(content)
            toolWindow.show(null)
        }
        handler.startNotify()
    }
}

class MsixBuildAction : BaseMsixTargetAction("Build MSIX", "Build")
class MsixDeployAction : BaseMsixTargetAction("Deploy MSIX", "Deploy")
class MsixRegisterLayoutAction : BaseMsixTargetAction("Register Layout", "RegisterMsixLayout")
class MsixInstallAction : BaseMsixTargetAction("Install MSIX", "InstallMsix")
class MsixUninstallAction : BaseMsixTargetAction("Uninstall MSIX", "UninstallMsix")
class MsixLaunchAction : BaseMsixTargetAction("Launch Packaged App", "LaunchMsix")
class MsixBundleAction : BaseMsixTargetAction("Build Multi-Arch Bundle", "BundleMsix", "Release", mapOf("MsixBundleEnabled" to "true"))
class MsixCleanAction : BaseMsixTargetAction("Clean Layout", "Clean")
