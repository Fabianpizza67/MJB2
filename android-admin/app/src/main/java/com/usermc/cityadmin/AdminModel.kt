package com.usermc.cityadmin

import android.app.Application
import android.os.Build
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateMapOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.lifecycle.AndroidViewModel
import androidx.lifecycle.viewModelScope
import com.usermc.cityadmin.widget.StatusWidget
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import java.io.File
import org.json.JSONObject

/** The screens. [path] is what the server is asked when the screen opens (null = nothing). */
enum class Screen(val title: String, val icon: Int, val paths: List<String>, val inBar: Boolean = true) {
    Home("Home", R.drawable.ic_home, listOf("status")),
    Players("Players", R.drawable.ic_players, listOf("players", "invites")),
    Plans("Plans", R.drawable.ic_plans, listOf("plans")),
    Reports("Reports", R.drawable.ic_reports, listOf("reports", "pictures", "warnings")),
    Economy("Economy", R.drawable.ic_economy, listOf("economy")),
    Console("Console", R.drawable.ic_console, emptyList()),

    /** Opened from Reports, Home or a notification. */
    Tv("Television", R.drawable.ic_tv, listOf("tv"), inBar = false);

    companion object {
        fun named(name: String?) = entries.firstOrNull { it.name.equals(name, ignoreCase = true) }
    }
}

/** A question the owner must answer before something is done. */
class Question(val title: String, val text: String, val button: String, val yes: () -> Unit)

/** A web video that is opened to look at; [file] is null while it comes. */
class OpenVideo(val id: Long, val percent: Int, val file: File?)

class ConsoleEntry(val command: String, val output: String, val good: Boolean)

/** Everything the screens show, and everything they can do. */
class AdminModel(application: Application) : AndroidViewModel(application) {
    private val vault = KeyVault(application)
    private var key: String? = vault.token
    private val api = ServerApi { key }
    private val copies = VideoCopy(application, api)

    var video by mutableStateOf<OpenVideo?>(null)
        private set

    var paired by mutableStateOf(key != null)
        private set
    var screen by mutableStateOf(Screen.Home)
        private set

    /** The last good answer per path. */
    val answers = mutableStateMapOf<String, JSONObject>()

    /** What went wrong at the last try per path. */
    val problems = mutableStateMapOf<String, String>()
    var working by mutableStateOf(0)
        private set
    var question by mutableStateOf<Question?>(null)

    /** A short text at the bottom of the screen. */
    var note by mutableStateOf<String?>(null)
    var pairProblem by mutableStateOf<String?>(null)
        private set
    var console by mutableStateOf(emptyList<ConsoleEntry>())
        private set
    var history by mutableStateOf(vault.history)
        private set

    /** A new invite code, shown until it is closed. */
    var newInvite by mutableStateOf<String?>(null)
    var seenWarning by mutableStateOf(vault.seenWarning)
        private set

    val status get() = answers["status"]
    val plansWaiting get() = maxOf(0, status?.optInt("plans_waiting") ?: 0)
    val reportsOpen get() = maxOf(0, status?.optInt("reports_open") ?: 0) + maxOf(0, status?.optInt("pictures_reported") ?: 0)
    val tvReports get() = maxOf(0, status?.optInt("tv_reports") ?: 0)
    val tvVideos get() = maxOf(0, status?.optInt("tv_videos") ?: 0)
    val newWarnings get() = (status?.optLong("newest_warning") ?: 0) > seenWarning

    init {
        if (paired) begin()
    }

    private fun begin() {
        viewModelScope.launch(Dispatchers.IO) { copies.clear() }
        PushService.register(getApplication())
        ReachWorker.start(getApplication())
    }

    fun open(next: Screen) {
        screen = next
        refresh()
    }

    /** Asks the server again for what this screen shows. The status is always asked, for the numbers at the bottom. */
    fun refresh() {
        if (!paired) return
        (screen.paths + "status").distinct().forEach { load(it) }
    }

    fun refreshStatus() {
        if (paired) load("status", quiet = true)
    }

    private fun load(path: String, quiet: Boolean = false) = run(quiet, { api.get(path) }) { reply ->
        if (reply.ok) {
            answers[path] = reply.json
            problems.remove(path)
            if (path == "warnings") seeWarnings(reply.json)
        } else {
            problems[path] = reply.message
        }
        if (path == "status") {
            if (reply.ok && screen == Screen.Home) vault.seeErrors(reply.json.optInt("errors"), System.currentTimeMillis())
            StatusWidget.show(getApplication(), reply)
        }
    }

    private fun seeWarnings(json: JSONObject) {
        val newest = json.rows("warnings").maxOfOrNull { it.optLong("id") } ?: return
        if (newest > seenWarning) {
            seenWarning = newest
            vault.seenWarning = newest
            StatusWidget.draw(getApplication())
        }
    }

    private fun run(quiet: Boolean, work: () -> Reply, then: (Reply) -> Unit) {
        viewModelScope.launch {
            if (!quiet) working++
            try {
                val reply = withContext(Dispatchers.IO) { work() }
                if (reply.notPaired && paired) unpaired() else then(reply)
            } finally {
                if (!quiet) working--
            }
        }
    }

    fun pair(email: String, password: String) {
        pairProblem = null
        val device = (Build.MANUFACTURER + " " + Build.MODEL).replaceFirstChar { it.uppercase() }
        run(false, { api.pair(email.trim(), password, device) }) { reply ->
            val token = reply.json.optString("token")
            if (reply.ok && token.isNotEmpty()) {
                vault.token = token
                key = token
                paired = true
                screen = Screen.Home
                begin()
                refresh()
            } else {
                pairProblem = reply.message
            }
        }
    }

    /** The server does not know this phone any more. */
    private fun unpaired() {
        paired = false
        key = null
        vault.forgetEverything()
        answers.clear()
        problems.clear()
        console = emptyList()
        history = emptyList()
        seenWarning = 0
        question = null
        ReachWorker.stop(getApplication())
        StatusWidget.showNotPaired(getApplication())
        PushService.stop(getApplication())
        pairProblem = "This phone was removed on the server. Pair it again to go on."
    }

    /** Does something on the server, shows its answer and reads the lists again. A question of the server is asked first. */
    fun act(path: String, body: JSONObject, title: String = "Are you sure?", then: (Reply) -> Unit = {}) {
        run(false, { api.post(path, body) }) { reply ->
            if (reply.asksFirst) {
                question = Question(title, reply.message, "Yes") { act(path, JSONObject(body.toString()).put("confirm", true), title, then) }
                return@run
            }
            note = reply.message
            then(reply)
            refresh()
        }
    }

    fun restart() = act("restart", JSONObject())

    fun kick(name: String, reason: String) = act("kick", JSONObject().put("name", name).put("reason", reason))

    fun ban(name: String, duration: String, reason: String) = act("ban", JSONObject().put("name", name).put("duration", duration).put("reason", reason))

    /** Rent and loans of one player: "homemoney" looks, "pausecosts" stops them, "resumecosts" lets them go on. The server asks first when something changes. */
    fun homeCosts(command: String, name: String) = act("console", JSONObject().put("command", command + " " + name.trim()), "Rent and loans")

    fun unban(name: String) = act("unban", JSONObject().put("name", name.trim()))

    fun makeInvite(uses: String, days: String, noteText: String) {
        val body = JSONObject().put("uses", uses.trim()).put("days", days.trim()).put("note", noteText.trim())
        act("invites/make", body) { reply ->
            if (reply.ok) {
                newInvite = reply.code
                note = null
            }
        }
    }

    fun cancelInvite(code: String) {
        question = Question("Cancel this invite?", "Nobody can use $code any more. Accounts made with it stay.", "Cancel invite") {
            act("invites/cancel", JSONObject().put("code", code))
        }
    }

    fun keepPicture(id: Long) = act("pictures/keep", JSONObject().put("id", id))

    fun removePicture(id: Long, name: String) {
        question = Question("Take this picture away?", "\"$name\" goes from everything that it is on, and the same picture cannot be added again.", "Take away") {
            act("pictures/remove", JSONObject().put("id", id))
        }
    }

    fun cutChannel(id: Long, name: String) {
        question = Question("Stop this channel?", "\"$name\" goes off the air at once, and nothing is on until you let it go on.", "Stop it") { act("tv/cut", JSONObject().put("id", id)) }
    }

    fun openChannel(id: Long) = act("tv/open", JSONObject().put("id", id))

    fun deleteRecording(id: Long, name: String) {
        question = Question("Delete this recording?", "\"$name\" is gone for good.", "Delete") { act("tv/recordings/delete", JSONObject().put("id", id)) }
    }

    fun closeTvReport(id: Long) = act("tv/reports/close", JSONObject().put("id", id))

    fun banFromTv(name: String, days: String) = act("tv/ban", JSONObject().put("name", name.trim()).put("days", days.trim()))

    fun fetchVideo(id: Long) = act("tv/videos/fetch", JSONObject().put("id", id))

    fun approveVideo(id: Long, name: String) {
        question = Question("Approve this video?", "Exactly the copy that the server has of \"$name\" can then be played by its owner.", "Approve") {
            closeVideo()
            act("tv/videos/approve", JSONObject().put("id", id))
        }
    }

    fun rejectVideo(id: Long, reason: String) {
        closeVideo()
        act("tv/videos/reject", JSONObject().put("id", id).put("reason", reason.trim()))
    }

    /** Gets the copy of the server and shows it. Only one at a time. */
    fun watchVideo(row: JSONObject) {
        val id = row.optLong("id")
        val mine = OpenVideo(id, 0, null)
        video = mine
        watching = mine
        viewModelScope.launch {
            val file = withContext(Dispatchers.IO) {
                copies.get(id, row.optLong("bytes"), row.optString("hash"), row.optString("ending"), { percent ->
                    viewModelScope.launch { if (watching === mine && video?.file == null) video = OpenVideo(id, percent, null) }
                    watching === mine
                }) { text -> viewModelScope.launch { note = text } }
            }
            if (watching === mine) video = file?.let { OpenVideo(id, 100, it) } else file?.delete()
        }
    }

    fun closeVideo() {
        watching = null
        video?.file?.delete()
        video = null
    }

    fun clearReport(id: Long) = act("reports/clear", JSONObject().put("id", id))

    fun approve(id: Long, title: String, cents: Long) {
        question = Question("Approve this plan?", "\"$title\" for ${euros(cents)}. This cannot be changed afterwards.", "Approve") {
            act("plans/approve", JSONObject().put("id", id).put("price_cents", cents))
        }
    }

    fun reject(id: Long, title: String) {
        question = Question("Reject this plan?", "\"$title\". This cannot be changed afterwards.", "Reject") { act("plans/reject", JSONObject().put("id", id)) }
    }

    fun command(line: String, confirmed: Boolean = false) {
        val text = line.trim()
        if (text.isEmpty()) return
        run(false, { api.post("console", JSONObject().put("command", text).put("confirm", confirmed)) }) { reply ->
            if (reply.asksFirst) {
                question = Question("Run this command?", reply.message, "Run") { command(text, true) }
                return@run
            }
            console = (console + ConsoleEntry(text, reply.message, reply.ok)).takeLast(CONSOLE_KEPT)
            history = (listOf(text) + history.filter { it != text })
            vault.history = history
        }
    }

    fun clearConsole() {
        console = emptyList()
    }

    /** The one that is wanted now; another thread looks at it between two pieces. */
    @Volatile
    private var watching: OpenVideo? = null

    private companion object {
        const val CONSOLE_KEPT = 100
    }
}
