pluginManagement {
    repositories { google(); mavenCentral(); gradlePluginPortal() }
    resolutionStrategy.eachPlugin {
        when(requested.id.id) {
            "com.android.application" -> useModule("com.android.tools.build:gradle:8.5.2")
            "org.jetbrains.kotlin.android" -> useModule("org.jetbrains.kotlin:kotlin-gradle-plugin:2.0.20")
        }
    }
}
dependencyResolutionManagement { repositories { google(); mavenCentral() } }
rootProject.name="LensBridge"
include(":app")
