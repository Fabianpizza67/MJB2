package com.usermc.cityadmin.ui

import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import com.usermc.cityadmin.AdminModel
import com.usermc.cityadmin.localTime
import com.usermc.cityadmin.rows

@Composable
fun ReportsScreen(model: AdminModel) = Page {
    val reports = model.answers["reports"]?.rows("reports")
    val warnings = model.answers["warnings"]?.rows("warnings")
    item { Problem(model.problems["reports"] ?: model.problems["warnings"]) }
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
