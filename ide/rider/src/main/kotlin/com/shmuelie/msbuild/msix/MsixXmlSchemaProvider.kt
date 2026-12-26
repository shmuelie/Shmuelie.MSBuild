package com.shmuelie.msbuild.msix

import com.intellij.openapi.module.Module
import com.intellij.openapi.vfs.VfsUtil
import com.intellij.psi.PsiFile
import com.intellij.psi.PsiManager
import com.intellij.psi.xml.XmlFile
import com.jetbrains.xml.XmlSchemaProvider

class MsixXmlSchemaProvider : XmlSchemaProvider() {
    override fun isAvailable(file: XmlFile): Boolean {
        return MsixMetadataLoader.resolveSchemaResourceForFileName(file.name) != null
    }

    override fun getSchema(url: String, module: Module?, baseFile: PsiFile): XmlFile? {
        val resourcePath = MsixMetadataLoader.resolveSchemaResourceForFileName(baseFile.name) ?: return null
        val resourceUrl = javaClass.getResource(resourcePath) ?: return null
        val virtualFile = VfsUtil.findFileByURL(resourceUrl) ?: return null
        return PsiManager.getInstance(baseFile.project).findFile(virtualFile) as? XmlFile
    }
}
