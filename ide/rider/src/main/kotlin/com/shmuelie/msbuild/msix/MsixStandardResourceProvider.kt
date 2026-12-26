package com.shmuelie.msbuild.msix

import com.intellij.javaee.ResourceRegistrar
import com.intellij.javaee.StandardResourceProvider

class MsixStandardResourceProvider : StandardResourceProvider {
    override fun registerResources(registrar: ResourceRegistrar) {
        val classLoader = javaClass.classLoader
        registrar.addStdResource(
            "https://shmuelie.github.io/Shmuelie.MSBuild/schemas/AppxFragment.xsd",
            "/schemas/AppxFragment.xsd",
            classLoader,
        )
        registrar.addStdResource(
            "https://shmuelie.github.io/Shmuelie.MSBuild/schemas/PackageBaseAppxManifest.xsd",
            "/schemas/PackageBaseAppxManifest.xsd",
            classLoader,
        )
        registrar.addStdResource(
            "https://shmuelie.github.io/Shmuelie.MSBuild/schemas/MsixPackaging.Project.xsd",
            "/schemas/MsixPackaging.Project.xsd",
            classLoader,
        )
        registrar.addStdResource(
            "https://shmuelie.github.io/Shmuelie.MSBuild/schemas/MsixPackaging.MSBuild.xsd",
            "/schemas/MsixPackaging.MSBuild.xsd",
            classLoader,
        )
        registrar.addStdResource(
            "http://schemas.microsoft.com/appx/manifest/foundation/windows10",
            "/schemas/PackageBaseAppxManifest.xsd",
            classLoader,
        )
    }
}
