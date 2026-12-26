package com.shmuelie.msbuild.msix

import com.intellij.execution.Executor
import com.intellij.execution.configurations.CommandLineState
import com.intellij.execution.configurations.ConfigurationFactory
import com.intellij.execution.configurations.ConfigurationTypeBase
import com.intellij.execution.configurations.GeneralCommandLine
import com.intellij.execution.configurations.RunConfiguration
import com.intellij.execution.configurations.RunConfigurationBase
import com.intellij.execution.configurations.RunConfigurationOptions
import com.intellij.execution.configurations.RunProfileState
import com.intellij.execution.process.OSProcessHandler
import com.intellij.execution.process.ProcessHandler
import com.intellij.execution.runners.ExecutionEnvironment
import com.intellij.icons.AllIcons
import com.intellij.openapi.options.SettingsEditor
import com.intellij.openapi.project.Project
import java.awt.GridBagConstraints
import java.awt.GridBagLayout
import java.awt.Insets
import java.io.File
import javax.swing.JComboBox
import javax.swing.JComponent
import javax.swing.JLabel
import javax.swing.JPanel
import javax.swing.JTextField

class MsixRunConfigurationOptions : RunConfigurationOptions() {
    private val projectPathOption = string("").provideDelegate(this, "projectPath")
    private val configurationOption = string("Debug").provideDelegate(this, "configuration")
    private val deployModeOption = string("layout").provideDelegate(this, "deployMode")
    private val applicationIdOption = string("").provideDelegate(this, "applicationId")

    var projectPath: String
        get() = projectPathOption.getValue(this).orEmpty()
        set(value) = projectPathOption.setValue(this, value)

    var configuration: String
        get() = configurationOption.getValue(this).orEmpty().ifEmpty { "Debug" }
        set(value) = configurationOption.setValue(this, value)

    var deployMode: String
        get() = deployModeOption.getValue(this).orEmpty().ifEmpty { "layout" }
        set(value) = deployModeOption.setValue(this, value)

    var applicationId: String
        get() = applicationIdOption.getValue(this).orEmpty()
        set(value) = applicationIdOption.setValue(this, value)
}

class MsixRunConfigurationType : ConfigurationTypeBase(
    "ShmuelieMsixRunConfiguration",
    "MSIX Packaging (Deploy & Launch)",
    "Deploy an Shmuelie.MSBuild.MsixPackaging layout/package and launch the packaged application",
    AllIcons.RunConfigurations.Application,
) {
    init {
        addFactory(MsixRunConfigurationFactory(this))
    }
}

class MsixRunConfigurationFactory(type: MsixRunConfigurationType) : ConfigurationFactory(type) {
    override fun getId(): String = "ShmuelieMsixRunConfigurationFactory"

    override fun createTemplateConfiguration(project: Project): RunConfiguration =
        MsixRunConfiguration(project, this, "MSIX Package")

    override fun getOptionsClass(): Class<out RunConfigurationOptions> =
        MsixRunConfigurationOptions::class.java
}

class MsixRunConfiguration(
    project: Project,
    factory: ConfigurationFactory,
    name: String,
) : RunConfigurationBase<MsixRunConfigurationOptions>(project, factory, name) {
    public override fun getOptions(): MsixRunConfigurationOptions =
        super.getOptions() as MsixRunConfigurationOptions

    override fun getConfigurationEditor(): SettingsEditor<out RunConfiguration> =
        MsixRunSettingsEditor()

    override fun getState(executor: Executor, environment: ExecutionEnvironment): RunProfileState {
        return object : CommandLineState(environment) {
            override fun startProcess(): ProcessHandler {
                val props = linkedMapOf(
                    "MsixDeployOnBuild" to "true",
                    "MsixDeployMode" to options.deployMode,
                )
                if (options.applicationId.isNotBlank()) {
                    props["MsixLaunchApplicationId"] = options.applicationId
                }

                val args = MsixProjectModel.buildMsBuildArgs(
                    projectPath = options.projectPath,
                    target = "Deploy;LaunchMsix",
                    configuration = options.configuration,
                    extraProperties = props,
                )

                val workDir = File(options.projectPath).parentFile ?: File(project.basePath ?: ".")
                val cmd = GeneralCommandLine("dotnet")
                    .withParameters(args)
                    .withWorkDirectory(workDir)
                return OSProcessHandler(cmd)
            }
        }
    }
}

class MsixRunSettingsEditor : SettingsEditor<MsixRunConfiguration>() {
    private val projectPathField = JTextField(32)
    private val configBox = JComboBox(arrayOf("Debug", "Release"))
    private val deployModeBox = JComboBox(arrayOf("layout", "msix"))
    private val appIdField = JTextField(24)

    override fun createEditor(): JComponent {
        val panel = JPanel(GridBagLayout())
        fun addRow(row: Int, label: String, comp: JComponent) {
            panel.add(JLabel(label), GridBagConstraints().apply {
                gridx = 0; gridy = row; anchor = GridBagConstraints.WEST; insets = Insets(4, 6, 4, 6)
            })
            panel.add(comp, GridBagConstraints().apply {
                gridx = 1; gridy = row; weightx = 1.0; fill = GridBagConstraints.HORIZONTAL; insets = Insets(4, 6, 4, 6)
            })
        }
        addRow(0, "Packaging Project (.msbuildproj):", projectPathField)
        addRow(1, "Configuration:", configBox)
        addRow(2, "Deploy Mode:", deployModeBox)
        addRow(3, "Application ID (optional):", appIdField)
        return panel
    }

    override fun resetEditorFrom(s: MsixRunConfiguration) {
        projectPathField.text = s.options.projectPath
        configBox.selectedItem = s.options.configuration
        deployModeBox.selectedItem = s.options.deployMode
        appIdField.text = s.options.applicationId
    }

    override fun applyEditorTo(s: MsixRunConfiguration) {
        s.options.projectPath = projectPathField.text.trim()
        s.options.configuration = configBox.selectedItem?.toString() ?: "Debug"
        s.options.deployMode = deployModeBox.selectedItem?.toString() ?: "layout"
        s.options.applicationId = appIdField.text.trim()
    }
}
