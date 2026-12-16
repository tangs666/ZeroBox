plugins {
    id("com.android.application")
    id("org.jetbrains.kotlin.android")
}

android {
    namespace = "com.zerobox.sandbox"
    compileSdk = 35

    defaultConfig {
        applicationId = "com.zerobox.sandbox"
        // Universal Android compatibility: Android 5.0 (API 21) -> Android 15/16 (API 35)
        minSdk = 21
        targetSdk = 35
        versionCode = 24
        versionName = "2.4.0"

        vectorDrawables {
            useSupportLibrary = true
        }
    }

    signingConfigs {
        create("zeroboxRelease") {
            val ksFile = file("zerobox-release.jks")
            if (ksFile.exists()) {
                storeFile = ksFile
                storePassword = System.getenv("ZEROBOX_KEYSTORE_PASS") ?: "ZeroBox2026!"
                keyAlias = System.getenv("ZEROBOX_KEY_ALIAS") ?: "zerobox"
                keyPassword = System.getenv("ZEROBOX_KEY_PASS") ?: "ZeroBox2026!"
            }
        }
    }

    buildTypes {
        release {
            isMinifyEnabled = true
            isShrinkResources = true
            val ksFile = file("zerobox-release.jks")
            signingConfig = if (ksFile.exists()) {
                signingConfigs.getByName("zeroboxRelease")
            } else {
                signingConfigs.getByName("debug")
            }
            proguardFiles(
                getDefaultProguardFile("proguard-android-optimize.txt"),
                "proguard-rules.pro"
            )
        }
        debug {
            versionNameSuffix = "-debug"
        }
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    kotlinOptions {
        jvmTarget = "17"
    }

    buildFeatures {
        compose = true
    }

    composeOptions {
        kotlinCompilerExtensionVersion = "1.5.15"
    }

    packaging {
        resources {
            excludes += "/META-INF/{AL2.0,LGPL2.1}"
        }
    }
}

dependencies {
    val composeBom = platform("androidx.compose:compose-bom:2024.06.00")
    implementation(composeBom)

    implementation("androidx.core:core-ktx:1.13.1")
    implementation("androidx.lifecycle:lifecycle-runtime-ktx:2.8.4")
    implementation("androidx.activity:activity-compose:1.9.1")
    implementation("androidx.compose.ui:ui")
    implementation("androidx.compose.ui:ui-graphics")
    implementation("androidx.compose.ui:ui-tooling-preview")
    implementation("androidx.compose.material3:material3")
    implementation("androidx.compose.material:material-icons-extended")
}
