package com.usermc.cityadmin.ui

import android.media.MediaPlayer
import android.widget.MediaController
import android.widget.VideoView
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.viewinterop.AndroidView
import com.usermc.cityadmin.AdminModel
import com.usermc.cityadmin.localTime
import com.usermc.cityadmin.rows
import java.io.File
import org.json.JSONObject

/** Television of players: reports, web videos to judge, channels and recordings. */
@Composable
fun TvScreen(model: AdminModel) {
    var banning by remember { mutableStateOf<String?>(null) }
    var rejecting by remember { mutableStateOf<JSONObject?>(null) }
    DisposableEffect(Unit) { onDispose { model.closeVideo() } }
    Page {
        val tv = model.answers["tv"]
        val reports = tv?.rows("reports").orEmpty()
        val videos = tv?.rows("videos").orEmpty()
        val channels = tv?.rows("channels").orEmpty()
        val recordings = tv?.rows("recordings").orEmpty()
        item { Problem(model.problems["tv"]) }
        item { Text("Reports", style = MaterialTheme.typography.titleLarge) }
        if (tv == null) item { Quiet("Looking...") }
        if (tv != null && reports.isEmpty()) item { Panel { Quiet("There are no open reports.") } }
        items(reports.size) { index ->
            val report = reports[index]
            Panel {
                Text(report.optString("name"), style = MaterialTheme.typography.titleMedium)
                Quiet("The ${report.optString("kind")} ${report.optLong("about")} of ${report.optString("owner")}, reported by ${report.optString("reporter")}, ${localTime(report.optString("at"))}")
                Text(report.optString("text").ifEmpty { "No reason with it." })
                when (report.optString("kind")) {
                    "channel" -> MainButton("Stop this channel now", model.working == 0) { model.cutChannel(report.optLong("about"), report.optString("name")) }
                    "recording" -> MainButton("Delete the recording", model.working == 0) { model.deleteRecording(report.optLong("about"), report.optString("name")) }
                    else -> MainButton("Reject and delete the video", model.working == 0) { rejecting = JSONObject().put("id", report.optLong("about")).put("name", report.optString("name")) }
                }
                SideButton("Ban from broadcasting", model.working == 0) { banning = report.optString("owner") }
                SideButton("Mark as handled", model.working == 0) { model.closeTvReport(report.optLong("id")) }
            }
        }
        item { Text("Web videos", style = MaterialTheme.typography.titleLarge) }
        if (tv != null && videos.isEmpty()) item { Panel { Quiet("Nobody sent in a video.") } }
        items(videos.size, key = { "video" + videos[it].optLong("id") }) { index -> VideoPanel(model, videos[index]) { rejecting = videos[index] } }
        item { Text("Channels", style = MaterialTheme.typography.titleLarge) }
        if (tv != null && channels.isEmpty()) item { Panel { Quiet("Nobody has a channel.") } }
        items(channels.size) { index ->
            val channel = channels[index]
            val cut = channel.optBoolean("cut")
            Panel {
                Text(channel.optString("name"), style = MaterialTheme.typography.titleMedium)
                if (channel.optBoolean("live")) Label("LIVE", Mood.Bad)
                if (cut) Label("Stopped by you", Mood.Attention)
                Quiet("Of ${channel.optString("owner")}. ${channel.optString("text")}. ${channel.optInt("watching")} watching.")
                if (cut) {
                    SideButton("Let it go on", model.working == 0) { model.openChannel(channel.optLong("id")) }
                } else {
                    MainButton("Stop it now", model.working == 0) { model.cutChannel(channel.optLong("id"), channel.optString("name")) }
                }
                SideButton("Ban from broadcasting", model.working == 0) { banning = channel.optString("owner") }
            }
        }
        item { More(channels.size, tv?.optInt("all_channels") ?: 0) }
        item { Text("Recordings", style = MaterialTheme.typography.titleLarge) }
        if (tv != null && recordings.isEmpty()) item { Panel { Quiet("There are no recordings.") } }
        items(recordings.size) { index ->
            val recording = recordings[index]
            Panel {
                Text(recording.optString("name"), style = MaterialTheme.typography.titleMedium)
                Quiet("Of ${recording.optString("owner")}, ${localTime(recording.optString("at"))}. ${recording.optString("text")}")
                SideButton("Delete it", model.working == 0) { model.deleteRecording(recording.optLong("id"), recording.optString("name")) }
            }
        }
        item { More(recordings.size, tv?.optInt("all_recordings") ?: 0) }
        item { Quiet("Somebody may broadcast again? Ban them for 0 days.") }
        item { SideButton("Ban or allow a player", model.working == 0) { banning = "" } }
    }
    banning?.let { name -> BanForm(model, name) { banning = null } }
    rejecting?.let { video -> RejectForm(model, video) { rejecting = null } }
}

@Composable
private fun More(shown: Int, all: Int) {
    if (all > shown) Quiet("$shown of $all are shown. The console commands channels and recordings show those of one player.")
}

@Composable
private fun VideoPanel(model: AdminModel, video: JSONObject, reject: () -> Unit) = Panel {
    val id = video.optLong("id")
    val kind = video.optString("kind")
    Text(video.optString("name"), style = MaterialTheme.typography.titleMedium)
    when (kind) {
        "sent" -> Label("Only a link")
        "fetching" -> Label("The server is getting it", Mood.Attention)
        "waiting" -> Label("Watch it, then decide", Mood.Attention)
        "approved" -> Label("Approved", Mood.Good)
        "rejected" -> Label("Rejected", Mood.Bad)
        else -> Label("Did not work", Mood.Bad)
    }
    Quiet("From ${video.optString("owner")}, ${localTime(video.optString("at"))}. ${video.optString("text")}")
    Quiet(video.optString("link"))
    val free = model.working == 0
    if (kind == "sent" || kind == "failed") MainButton("Let the server fetch it", free) { model.fetchVideo(id) }
    if (kind == "waiting" || kind == "approved") {
        val open = model.video
        when {
            open == null || open.id != id -> MainButton("Watch the copy of the server", free) { model.watchVideo(video) }
            open.file == null -> {
                Quiet("Getting it: ${open.percent}%")
                SideButton("Stop") { model.closeVideo() }
            }
            else -> {
                Player(open.file)
                SideButton("Close") { model.closeVideo() }
            }
        }
    }
    if (kind == "waiting") MainButton("Approve this copy", free) { model.approveVideo(id, video.optString("name")) }
    if (kind != "rejected" && kind != "fetching") SideButton("Reject", free, color = MaterialTheme.colorScheme.error, onClick = reject)
}

@Composable
private fun Player(file: File) {
    var broken by remember(file) { mutableStateOf(false) }
    if (broken) {
        Quiet("This phone cannot play it.")
        return
    }
    AndroidView(
        factory = { context ->
            VideoView(context).apply {
                setMediaController(MediaController(context).also { it.setAnchorView(this) })
                setOnErrorListener { _: MediaPlayer, _, _ ->
                    broken = true
                    true
                }
                setVideoPath(file.path)
                start()
            }
        },
        modifier = Modifier.fillMaxWidth().aspectRatio(16f / 9f),
        onRelease = { it.stopPlayback() }
    )
}

@Composable
private fun BanForm(model: AdminModel, first: String, close: () -> Unit) {
    var name by remember { mutableStateOf(first) }
    var days by remember { mutableStateOf("7") }
    FormDialog("Ban from broadcasting", "Do it", name.isNotBlank() && days.toIntOrNull() != null, close, { model.banFromTv(name, days) }) {
        Quiet("They cannot go live, record or send in videos. What is on stops at once. 0 days lets them go on.")
        Field(name, "Player") { name = it }
        Field(days, "Days") { days = it }
    }
}

@Composable
private fun RejectForm(model: AdminModel, video: JSONObject, close: () -> Unit) {
    var reason by remember { mutableStateOf("") }
    FormDialog("Reject \"${video.optString("name")}\"?", "Reject", true, close, { model.rejectVideo(video.optLong("id"), reason) }) {
        Quiet("The copy on the server is deleted at once. The player reads your reason.")
        Field(reason, "Why not") { reason = it }
    }
}
