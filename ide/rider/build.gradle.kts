plugins {
    id("java")
    id("org.jetbrains.kotlin.jvm") version "2.1.10"
    id("org.jetbrains.intellij.platform") version "2.3.0"
}

group = "com.shmuelie.msbuild"
version = "1.1.0"

repositories {
    mavenCentral()
    intellijPlatform {
        defaultRepositories()
    }
}

dependencies {
    intellijPlatform {
        intellijIdeaCommunity("2024.3")
        bundledPlugin("com.intellij.modules.xml")
    }
    implementation("com.google.code.gson:gson:2.12.1")
    testImplementation("org.junit.jupiter:junit-jupiter:5.12.0")
    testRuntimeOnly("org.junit.platform:junit-platform-launcher")
}

kotlin {
    jvmToolchain(21)
}

val syncMsixSchemas by tasks.registering(Copy::class) {
    from("../../src/Shmuelie.MSBuild.MsixPackaging/schemas") {
        include("*.xsd", "catalog.xml", "msix-metadata.json")
    }
    into(layout.buildDirectory.dir("generated-resources/schemas"))
}

sourceSets {
    main {
        resources.srcDir(layout.buildDirectory.dir("generated-resources"))
    }
}

tasks {
    processResources {
        dependsOn(syncMsixSchemas)
    }

    test {
        useJUnitPlatform()
    }

    patchPluginXml {
        sinceBuild.set("243")
        untilBuild.set("253.*")
    }
}
