package com.usermc.cityadmin.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import com.usermc.cityadmin.AdminModel
import com.usermc.cityadmin.Screen
import com.usermc.cityadmin.duration
import com.usermc.cityadmin.lines
import com.usermc.cityadmin.megabytes
import java.util.Locale
import kotlin.math.roundToInt

@Composable
fun HomeScreen(model: AdminModel) = Page {
    val status = model.status
    val problem = model.problems["status"]
    item {
        Panel {
            Row(Modifier.fillMaxWidth(), Arrangement.SpaceBetween, Alignment.CenterVertically) {
                Text("Server", style = MaterialTheme.typography.titleLarge)
                when {
                    problem != null -> Label("Not reachable", Mood.Bad)
                    status == null -> Label("Looking...")
                    !status.optBoolean("database_ok") -> Label("Database is away", Mood.Bad)
                    else -> Label("Running", Mood.Good)
                }
            }
            if (problem != null) Quiet(problem)
            if (status != null) {
                Line("Players online", "${status.optInt("players")} of ${status.optInt("max_players")}", strong = true)
                Line("Running for", duration(status.optLong("uptime_seconds")))
                Line("Version", "build ${status.optInt("build")}, protocol ${status.optInt("protocol")}")
            }
        }
    }
    if (status == null) return@Page
    item {
        Panel("Waiting for you") {
            val plans = model.plansWaiting
            val reports = model.reportsOpen
            if (plans == 0 && reports == 0 && model.tvReports == 0 && model.tvVideos == 0 && !model.newWarnings) Quiet("Nothing. Everything is calm.")
            if (plans > 0) Waiting(if (plans == 1) "1 council plan" else "$plans council plans") { model.open(Screen.Plans) }
            if (reports > 0) Waiting(if (reports == 1) "1 player report" else "$reports player reports") { model.open(Screen.Reports) }
            if (model.tvReports > 0) Waiting(if (model.tvReports == 1) "1 television report" else "${model.tvReports} television reports") { model.open(Screen.Tv) }
            if (model.tvVideos > 0) Waiting(if (model.tvVideos == 1) "1 web video" else "${model.tvVideos} web videos") { model.open(Screen.Tv) }
            if (model.newWarnings) Waiting("New warnings") { model.open(Screen.Reports) }
        }
    }
    item {
        Panel("Health") {
            val tick = status.optDouble("tick_ms", 0.0)
            Line("Time between ticks", "${tick.roundToInt()} ms (goal ${1000 / maxOf(1, status.optInt("target_tick_rate"))})")
            Line("Longest in the last minutes", "${status.optDouble("worst_tick_ms", 0.0).roundToInt()} ms")
            Line("Memory of the server", megabytes(status.optLong("memory_used_mb")))
            Line("Memory free", outOf(status.optLong("memory_free_mb"), status.optLong("memory_total_mb")))
            Line("Disk free", outOf(status.optLong("disk_free_mb"), status.optLong("disk_total_mb")))
            Line("Changes not saved yet", status.optInt("changes_waiting").toString())
            Line("Errors and warnings", "${status.optInt("errors")} and ${status.optInt("warnings")}")
            Line("Notifications", if (status.optBoolean("push_on")) "on" else "off")
        }
    }
    val problems = status.lines("problems")
    if (problems.isNotEmpty()) {
        item {
            Panel("Last problems in the log") { problems.take(PROBLEMS_SHOWN).forEach { Quiet(it) } }
        }
    }
    item {
        Panel("Restart") {
            Quiet("Players get a message first. The server saves everything and is back in about a minute.")
            MainButton("Restart the server", model.working == 0) { model.restart() }
        }
    }
}

private const val PROBLEMS_SHOWN = 8

private fun outOf(free: Long, total: Long) = if (total <= 0) "unknown" else String.format(Locale.UK, "%s of %s", megabytes(free), megabytes(total))

@Composable
private fun Waiting(text: String, open: () -> Unit) {
    Row(Modifier.fillMaxWidth(), Arrangement.SpaceBetween, Alignment.CenterVertically) {
        Label(text, Mood.Attention)
        SideButton("Look", onClick = open)
    }
}
