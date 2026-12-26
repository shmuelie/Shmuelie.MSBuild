package com.shmuelie.msbuild.msix

import com.intellij.codeInspection.LocalInspectionTool
import com.intellij.codeInspection.ProblemHighlightType
import com.intellij.codeInspection.ProblemsHolder
import com.intellij.psi.PsiElementVisitor
import com.intellij.psi.XmlElementVisitor
import com.intellij.psi.xml.XmlTag

class MsixPropertyValueInspection : LocalInspectionTool() {
    override fun buildVisitor(holder: ProblemsHolder, isOnTheFly: Boolean): PsiElementVisitor {
        val fileName = holder.file.name
        if (!fileName.endsWith(".msbuildproj", ignoreCase = true)
            && !fileName.endsWith(".msbuildproj.user", ignoreCase = true)
        ) {
            return PsiElementVisitor.EMPTY_VISITOR
        }

        val metadata = MsixMetadataLoader.load()
        return object : XmlElementVisitor() {
            override fun visitXmlTag(tag: XmlTag) {
                if (tag.parentTag?.name != "PropertyGroup") {
                    return
                }
                val error = MsixMetadataLoader.validatePropertyValue(metadata, tag.name, tag.value.trimmedText)
                if (error != null) {
                    holder.registerProblem(tag, error, ProblemHighlightType.GENERIC_ERROR)
                }
            }
        }
    }
}
