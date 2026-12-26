package com.shmuelie.msbuild.msix

import com.intellij.codeInsight.completion.CompletionContributor
import com.intellij.codeInsight.completion.CompletionParameters
import com.intellij.codeInsight.completion.CompletionProvider
import com.intellij.codeInsight.completion.CompletionResultSet
import com.intellij.codeInsight.completion.CompletionType
import com.intellij.codeInsight.lookup.LookupElementBuilder
import com.intellij.patterns.PlatformPatterns
import com.intellij.psi.util.PsiTreeUtil
import com.intellij.psi.xml.XmlAttribute
import com.intellij.psi.xml.XmlAttributeValue
import com.intellij.psi.xml.XmlTag
import com.intellij.util.ProcessingContext

class MsixXmlCompletionContributor : CompletionContributor() {
    init {
        extend(
            CompletionType.BASIC,
            PlatformPatterns.psiElement(),
            object : CompletionProvider<CompletionParameters>() {
                override fun addCompletions(
                    parameters: CompletionParameters,
                    context: ProcessingContext,
                    result: CompletionResultSet,
                ) {
                    val fileName = parameters.originalFile.name
                    if (!fileName.endsWith(".msbuildproj", ignoreCase = true)
                        && !fileName.endsWith(".msbuildproj.user", ignoreCase = true)
                    ) {
                        return
                    }

                    val metadata = MsixMetadataLoader.load()
                    val position = parameters.position

                    val attrValue = PsiTreeUtil.getParentOfType(position, XmlAttributeValue::class.java)
                    if (attrValue != null) {
                        val attr = PsiTreeUtil.getParentOfType(attrValue, XmlAttribute::class.java) ?: return
                        val tag = attr.parent ?: return
                        val item = metadata.items.firstOrNull { it.name == tag.name } ?: return
                        val field = item.metadata.firstOrNull { it.name == attr.name } ?: return
                        val values = when {
                            field.type == "bool" -> listOf("true", "false")
                            field.type == "enum" -> field.enumValues.orEmpty()
                            else -> emptyList()
                        }
                        for (v in values) {
                            result.addElement(LookupElementBuilder.create(v).withTypeText(field.name))
                        }
                        return
                    }

                    val tag = PsiTreeUtil.getParentOfType(position, XmlTag::class.java) ?: return
                    val prop = metadata.properties.firstOrNull { it.name == tag.name }
                    if (prop != null) {
                        val values = when {
                            prop.type == "bool" -> listOf("true", "false")
                            prop.type == "enum" -> prop.enumValues.orEmpty().map { it.name }.filter { it.isNotEmpty() }
                            else -> emptyList()
                        }
                        for (v in values) {
                            result.addElement(LookupElementBuilder.create(v).withTypeText(prop.displayName))
                        }
                        return
                    }

                    if (tag.name == "PropertyGroup") {
                        for (p in metadata.properties) {
                            result.addElement(
                                LookupElementBuilder.create(p.name)
                                    .withTypeText(p.persistence)
                                    .withTailText(" — ${p.displayName}", true),
                            )
                        }
                    } else if (tag.name == "ItemGroup") {
                        for (item in metadata.items) {
                            result.addElement(
                                LookupElementBuilder.create(item.name)
                                    .withTypeText("MSIX Item"),
                            )
                        }
                    }
                }
            },
        )
    }
}
