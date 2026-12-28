plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
    id("org.jetbrains.kotlin.plugin.compose") version "2.0.20"
}
android {
    namespace="org.lensbridge"
    compileSdk=35
    defaultConfig {
        applicationId="org.lensbridge"
        minSdk=29
        targetSdk=35
        versionCode=1
        versionName="0.1.0"
        ndk { abiFilters += "arm64-v8a" }
    }
    buildFeatures { compose=true }
    compileOptions {
        sourceCompatibility=JavaVersion.VERSION_17
        targetCompatibility=JavaVersion.VERSION_17
    }
    kotlinOptions { jvmTarget="17" }
    val key=System.getenv("LB_KEYSTORE")
    if(key!=null) {
        signingConfigs.create("release"){
            storeFile=file(key)
            storePassword=System.getenv("LB_STORE_PASSWORD")
            keyAlias=System.getenv("LB_KEY_ALIAS")
            keyPassword=System.getenv("LB_KEY_PASSWORD")
        }
        buildTypes.getByName("release").signingConfig=signingConfigs.getByName("release")
    }
}
dependencies {
    implementation(platform("androidx.compose:compose-bom:2024.10.01"))
    implementation("androidx.compose.material3:material3")
    implementation("androidx.activity:activity-compose:1.9.3")
    if(project.hasProperty("typecheck")) compileOnly(files("../../.deps/classes.jar","../../.deps/zxing.jar"))
    else if(project.hasProperty("localRtc")) implementation(files("../../.deps/rtc.aar","../../.deps/zxing.jar"))
    else {
        implementation("io.github.webrtc-sdk:android:144.7559.15")
        implementation("com.google.zxing:core:3.5.3")
    }
}

