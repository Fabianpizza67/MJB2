package com.usermc.cityadmin.ui

import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.util.Base64
import androidx.compose.foundation.Image
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.unit.dp
import com.usermc.cityadmin.AdminModel
import com.usermc.cityadmin.Screen
import com.usermc.cityadmin.localTime
import com.usermc.cityadmin.rows

@Composable
fun ReportsScreen(model: AdminModel) = Page {
    val reports = model.answers["reports"]?.rows("reports")
    val warnings = model.answers["warnings"]?.rows("warnings")
    val pictures = model.answers["pictures"]?.rows("pictures")
    item { Problem(model.problems["reports"] ?: model.problems["pictures"] ?: model.problems["warnings"]) }
    item {
        Panel("Television") {
            Quiet("${model.tvReports} reports and ${model.tvVideos} web videos wait for you. Channels and recordings are here too.")
            MainButton("Open television") { model.open(Screen.Tv) }
        }
    }
    item { Text("Player reports", style = MaterialTheme.typography.titleLarge) }
    if (reports == null) item { Quiet("Looking...") }
    if (reports?.isEmpty() == true) item { Panel { Quiet("There are no open reports.") } }
    items(reports.orEmpty().size) { index ->
        val report = reports.orEmpty()[index]
        Panel {
            Text(report.optString("reported"), style = MaterialTheme.typography.titleMedium)
            Quiet("Reported by ${report.optString("reporter")}, ${localTime(report.optString("at"))}")
            HorizontalDivider(color = MaterialTheme.colorScheme.outlineVariant)
            Text(report.optString("text").ifEmpty { "No messages with it." }, style = MaterialTheme.typography.bodyMedium)
            MainButton("Mark as handled", model.working == 0) { model.clearReport(report.optLong("id")) }
        }
    }
    item { Text("Reported pictures", style = MaterialTheme.typography.titleLarge) }
    if (pictures?.isEmpty() == true) item { Panel { Quiet("There are no reported pictures.") } }
    items(pictures.orEmpty().size) { index ->
        val picture = pictures.orEmpty()[index]
        Panel {
            Text(picture.optString("name"), style = MaterialTheme.typography.titleMedium)
            val kind = if (picture.optBoolean("design")) "Clothing design" else "Picture"
            Quiet("$kind of ${picture.optString("owner")}, reported by ${picture.optString("reporter")}, ${localTime(picture.optString("at"))}")
            ReportedPicture(picture.optString("png"))
            MainButton("It is fine, show it again", model.working == 0) { model.keepPicture(picture.optLong("id")) }
            MainButton("Take it away for good", model.working == 0) { model.removePicture(picture.optLong("id"), picture.optString("name")) }
        }
    }
    item { Text("Cheat and money warnings", style = MaterialTheme.typography.titleLarge) }
    if (warnings?.isEmpty() == true) item { Panel { Quiet("There are no warnings.") } }
    if (!warnings.isNullOrEmpty()) {
        item {
            Panel {
                warnings.forEach { warning ->
                    Text(warning.optString("text"))
                    Quiet(localTime(warning.optString("at")))
                }
            }
        }
    }
}

@Composable
private fun ReportedPicture(png: String) {
    val shown: Bitmap? = remember(png) {
        runCatching { Base64.decode(png, Base64.DEFAULT) }.getOrNull()?.takeIf { it.isNotEmpty() }?.let { BitmapFactory.decodeByteArray(it, 0, it.size) }
    }
    if (shown == null) {
        Quiet("The picture could not be read.")
    } else {
        Image(shown.asImageBitmap(), "The reported picture", Modifier.fillMaxWidth().heightIn(max = 320.dp), contentScale = ContentScale.Fit)
    }
}
