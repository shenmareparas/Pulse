package studio.pulse

import android.content.Context
import android.content.Intent
import android.net.Uri
import android.os.Build
import android.content.pm.PackageManager
import androidx.compose.runtime.*
import androidx.compose.material3.*
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.ui.platform.LocalContext
import com.google.android.gms.common.api.ApiException
import java.security.MessageDigest

const val READ_ADMOB="https://www.googleapis.com/auth/admob.readonly"

fun googleFailure(code:Int):String {
    val action=when(code){
        7 -> "Check your internet connection and retry."
        10,12500 -> "Check the Android OAuth client, package and SHA-1 in Google Cloud."
        4 -> "Sign into Google on this phone and retry."
        5,6 -> "Choose an available Google account and grant AdMob read access."
        15 -> "Google timed out. Retry with a stable connection."
        16,12501 -> "Consent did not finish. If you didn't cancel, check the OAuth client and test users."
        17,12502 -> "Check Google Play services and try again."
        else -> "Check Google Cloud setup and Google Play services, then retry."
    }
    return "Google sign-in ($code) · $action"
}
fun authFailure(e:Exception)=when(e){
    is ApiException -> googleFailure(e.statusCode)
    is java.io.IOException -> "Google could not be reached. Check your connection."
    else -> "Could not complete Google sign-in (${e.javaClass.simpleName}). Try again."
}

@Suppress("DEPRECATION")
fun Context.certificateFingerprint():String {
    val cert=if(Build.VERSION.SDK_INT>=28)
        packageManager.getPackageInfo(packageName,PackageManager.GET_SIGNING_CERTIFICATES)
            .signingInfo!!.apkContentsSigners.first()
    else packageManager.getPackageInfo(packageName,PackageManager.GET_SIGNATURES).signatures!!.first()
    return MessageDigest.getInstance("SHA-1").digest(cert.toByteArray()).joinToString(":"){"%02X".format(it)}
}

@Composable fun GoogleSetup(expand:Boolean){
    val context=LocalContext.current
    var open by remember(expand){ mutableStateOf(expand) }
    var missingBrowser by remember { mutableStateOf(false) }
    fun visit(path:String){
        val intent=Intent(Intent.ACTION_VIEW,Uri.parse("https://console.cloud.google.com/$path"))
        runCatching { context.startActivity(intent) }.onFailure { missingBrowser=true }
    }
    Panel {
        Text("One-time Google Cloud setup",style=MaterialTheme.typography.titleMedium)
        Text("Google requires an Android OAuth client for this app. Use the same project for each step.")
        TextButton({open=!open}){Text(if(open)"Hide instructions" else "Show instructions")}
        if(open){
            Text("1. Create or select a project and enable the AdMob API.")
            OutlinedButton({visit("apis/library/admob.googleapis.com")}){Text("Open AdMob API")}
            Text("2. In Google Auth Platform, select Get started if prompted. For a personal account choose External. While testing, add each Google email under Audience → Test users.")
            OutlinedButton({visit("auth/audience")}){Text("Set up audience")}
            Text("3. Under Data Access, add this read-only scope. Press and hold to copy.")
            SelectionContainer { Text(READ_ADMOB) }
            OutlinedButton({visit("auth/scopes")}){Text("Open Data Access")}
            Text("4. Create an Android client with these exact values. No client secret is needed.")
            Text("Package")
            SelectionContainer { Text(context.packageName) }
            Text("Signing certificate SHA-1")
            val sha=remember { runCatching { context.certificateFingerprint() }.getOrDefault("Unavailable") }
            SelectionContainer { Text(sha) }
            OutlinedButton({visit("auth/clients")}){Text("Create Android client")}
            Text("Allow a few minutes for changes to apply, then tap Connect Google account above.")
            if(missingBrowser)Text("Open console.cloud.google.com in a browser to complete setup.")
        }
    }
}
