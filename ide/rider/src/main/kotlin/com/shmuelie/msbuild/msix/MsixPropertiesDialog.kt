package com.shmuelie.msbuild.msix

import com.intellij.openapi.project.Project
import com.intellij.openapi.ui.DialogWrapper
import com.intellij.ui.components.JBScrollPane
import com.intellij.ui.components.JBTabbedPane
import com.intellij.ui.table.JBTable
import java.awt.BorderLayout
import java.awt.Dimension
import java.awt.GridBagConstraints
import java.awt.GridBagLayout
import java.awt.Insets
import java.nio.file.Path
import javax.swing.JButton
import javax.swing.JCheckBox
import javax.swing.JComboBox
import javax.swing.JComponent
import javax.swing.JLabel
import javax.swing.JPanel
import javax.swing.JTextField
import javax.swing.table.DefaultTableModel

class MsixPropertiesDialog(
    project: Project?,
    private val projectPath: Path,
    private val metadata: MsixSchemaMetadata,
) : DialogWrapper(project) {
    private val state = MsixProjectModel.loadProjectState(projectPath, metadata)
    private val fieldGetters = linkedMapOf<String, () -> String>()
    private val refsTableModel = DefaultTableModel(arrayOf("Project Path (Include)", "LayoutDir", "PublishTarget"), 0)
    private val contentsTableModel = DefaultTableModel(arrayOf("Source File (Include)", "PackagePath"), 0)

    init {
        title = "MSIX Packaging Properties — ${projectPath.fileName}"
        init()
    }

    override fun createCenterPanel(): JComponent {
        val tabs = JBTabbedPane()
        val pageProps = metadata.properties.filter { it.inPropertyPage }

        for (category in metadata.categories) {
            val panel = JPanel(GridBagLayout())
            val props = pageProps.filter { it.category == category.name }
            var row = 0
            for (prop in props) {
                val gbcLabel = GridBagConstraints().apply {
                    gridx = 0
                    gridy = row
                    anchor = GridBagConstraints.WEST
                    insets = Insets(4, 8, 4, 8)
                }
                val gbcInput = GridBagConstraints().apply {
                    gridx = 1
                    gridy = row
                    weightx = 1.0
                    fill = GridBagConstraints.HORIZONTAL
                    insets = Insets(4, 8, 4, 8)
                }

                val currentValue = state.properties[prop.name].orEmpty()
                val labelText = "${prop.displayName} (${prop.persistence})"
                panel.add(JLabel(labelText), gbcLabel)

                when (prop.type) {
                    "bool" -> {
                        val cb = JCheckBox("", currentValue.equals("true", ignoreCase = true))
                        cb.toolTipText = prop.description
                        fieldGetters[prop.name] = { if (cb.isSelected) "true" else "false" }
                        panel.add(cb, gbcInput)
                    }
                    "enum" -> {
                        val options = prop.enumValues.orEmpty().map { it.name }.toTypedArray()
                        val combo = JComboBox(options)
                        combo.selectedItem = currentValue
                        combo.toolTipText = prop.description
                        fieldGetters[prop.name] = { combo.selectedItem?.toString().orEmpty() }
                        panel.add(combo, gbcInput)
                    }
                    else -> {
                        val tf = JTextField(currentValue, 28)
                        tf.toolTipText = prop.description
                        fieldGetters[prop.name] = { tf.text }
                        panel.add(tf, gbcInput)
                    }
                }
                row++
            }
            tabs.addTab(category.displayName, JBScrollPane(panel))
        }

        for (ref in state.projectReferences) {
            refsTableModel.addRow(arrayOf(ref.include, ref.layoutDir, ref.publishTarget))
        }
        for (content in state.msixContents) {
            contentsTableModel.addRow(arrayOf(content.include, content.packagePath))
        }

        val itemsPanel = JPanel(BorderLayout(8, 8))
        val refsTable = JBTable(refsTableModel)
        val contentsTable = JBTable(contentsTableModel)

        val addRefBtn = JButton("Add Project Reference").apply {
            addActionListener { refsTableModel.addRow(arrayOf("", "", "")) }
        }
        val addContentBtn = JButton("Add MSIX Content").apply {
            addActionListener { contentsTableModel.addRow(arrayOf("", "")) }
        }
        val buttonBar = JPanel().apply {
            add(addRefBtn)
            add(addContentBtn)
        }

        val tablesContainer = JPanel(GridBagLayout())
        tablesContainer.add(JBScrollPane(refsTable), GridBagConstraints().apply {
            gridx = 0; gridy = 0; weightx = 1.0; weighty = 0.5; fill = GridBagConstraints.BOTH
        })
        tablesContainer.add(JBScrollPane(contentsTable), GridBagConstraints().apply {
            gridx = 0; gridy = 1; weightx = 1.0; weighty = 0.5; fill = GridBagConstraints.BOTH
        })

        itemsPanel.add(tablesContainer, BorderLayout.CENTER)
        itemsPanel.add(buttonBar, BorderLayout.SOUTH)
        tabs.addTab("References & Content", itemsPanel)

        tabs.preferredSize = Dimension(720, 480)
        return tabs
    }

    override fun doOKAction() {
        for ((name, getter) in fieldGetters) {
            state.properties[name] = getter()
        }

        state.projectReferences.clear()
        for (r in 0 until refsTableModel.rowCount) {
            val include = refsTableModel.getValueAt(r, 0)?.toString().orEmpty().trim()
            if (include.isNotEmpty()) {
                state.projectReferences.add(
                    MsixProjectRefEntry(
                        include = include,
                        layoutDir = refsTableModel.getValueAt(r, 1)?.toString().orEmpty().trim(),
                        publishTarget = refsTableModel.getValueAt(r, 2)?.toString().orEmpty().trim(),
                    ),
                )
            }
        }

        state.msixContents.clear()
        for (r in 0 until contentsTableModel.rowCount) {
            val include = contentsTableModel.getValueAt(r, 0)?.toString().orEmpty().trim()
            if (include.isNotEmpty()) {
                state.msixContents.add(
                    MsixContentEntry(
                        include = include,
                        packagePath = contentsTableModel.getValueAt(r, 1)?.toString().orEmpty().trim(),
                    ),
                )
            }
        }

        MsixProjectModel.saveProjectState(state, metadata)
        super.doOKAction()
    }
}
