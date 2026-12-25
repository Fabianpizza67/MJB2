import groovy.json.JsonSlurper
import java.util.Properties
import org.jetbrains.kotlin.gradle.dsl.JvmTarget

plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
    id("org.jetbrains.kotlin.plugin.compose")
}

// Everything private is read from the git-ignored folder of the game project; nothing of it is copied into this one.
//   cityadmin.properties   server_url, key_alias, key_password, store_password
//   cityadmin.jks          the signing key
//   google-services.json   Firebase; without it the app is built without notifications from the server
val privateFolder: File = rootDir.resolve("../Assets/_Game/Settings/Local")
val settings = Properties().apply {
    val file = privateFolder.resolve("cityadmin.properties")
    if (file.exists()) file.inputStream().use { load(it) }
}
val serverUrl: String = (findProperty("serverUrl") ?: settings["server_url"] ?: "https://example.invalid").toString().trimEnd('/')
val appId = "com.usermc.cityadmin"

/** The four values the google-services plugin would make. Empty = no Firebase. */
val firebase: Map<String, String> = run {
    val file = privateFolder.resolve("google-services.json")
    if (!file.exists()) return@run emptyMap()
    val root = JsonSlurper().parse(file) as Map<*, *>
    val project = root["project_info"] as Map<*, *>
    val client = (root["client"] as List<*>).map { it as Map<*, *> }.firstOrNull {
        val info = it["client_info"] as Map<*, *>
        (info["android_client_info"] as Map<*, *>)["package_name"] == appId
    } ?: return@run emptyMap()
    val info = client["client_info"] as Map<*, *>
    val key = (client["api_key"] as List<*>).first() as Map<*, *>
    mapOf(
        "google_app_id" to info["mobilesdk_app_id"].toString(),
        "gcm_defaultSenderId" to project["project_number"].toString(),
        "project_id" to project["project_id"].toString(),
        "google_api_key" to key["current_key"].toString()
    )
}
if (firebase.isEmpty()) logger.lifecycle("google-services.json is missing: this app is built WITHOUT notifications from the server.")

android {
    namespace = appId
    compileSdk {
        version = release(36) { minorApiLevel = 1 }
    }

    defaultConfig {
        applicationId = appId
        minSdk = 30
        targetSdk = 36
        versionCode = 3
        versionName = "1.2"
        buildConfigField("String", "SERVER_URL", "\"$serverUrl\"")
        buildConfigField("boolean", "PUSH", firebase.isNotEmpty().toString())
        firebase.forEach { (name, value) -> resValue("string", name, value) }
    }

    val key = privateFolder.resolve("cityadmin.jks")
    if (key.exists()) {
        signingConfigs.create("release") {
            storeFile = key
            storePassword = settings["store_password"].toString()
            keyAlias = settings["key_alias"].toString()
            keyPassword = settings["key_password"].toString()
        }
    }

    buildTypes {
        release {
            isMinifyEnabled = true
            isShrinkResources = true
            proguardFiles(getDefaultProguardFile("proguard-android-optimize.txt"))
            signingConfig = signingConfigs.findByName("release")
        }
    }

    buildFeatures {
        compose = true
        buildConfig = true
        resValues = true
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
}

kotlin {
    compilerOptions {
        jvmTarget.set(JvmTarget.JVM_17)
        allWarningsAsErrors.set(true)
    }
}

dependencies {
    implementation(platform("androidx.compose:compose-bom:2025.10.01"))
    implementation("androidx.compose.material3:material3")
    implementation("androidx.compose.ui:ui")
    implementation("androidx.activity:activity-compose:1.11.0")
    implementation("androidx.lifecycle:lifecycle-viewmodel-compose:2.9.4")
    implementation("androidx.lifecycle:lifecycle-runtime-compose:2.9.4")
    implementation("androidx.core:core-ktx:1.17.0")
    implementation("androidx.work:work-runtime:2.10.5")
    implementation("com.google.firebase:firebase-messaging:25.0.1")
    // Firebase brings a very old one that breaks asking for permission.
    implementation("androidx.fragment:fragment:1.8.9")
}
