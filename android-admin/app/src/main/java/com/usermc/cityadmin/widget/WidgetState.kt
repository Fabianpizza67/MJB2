package com.usermc.cityadmin.widget

import android.content.Context
import android.net.ConnectivityManager
import android.net.NetworkCapabilities
import androidx.core.content.edit
import com.usermc.cityadmin.Reply
import org.json.JSONObject

/** How the last look at the server ended. Only [Online] and [NoDatabase] have numbers. */
enum class Look { Never, Online, NoDatabase, Offline, NoAnswer, PhoneOffline, NotPaired }

/**
 * What the widget knows. Only numbers are kept, never names, texts from the log or money. The numbers of an earlier look are thrown away as soon as
 * a newer one fails, so they cannot be shown by mistake.
 */
class WidgetState(val look: Look, val message: String, val triedAt: Long, val goodAt: Long, val numbers: JSONObject?) {
    /** Android can put off the look in the background. Numbers this old are not shown any more. */
    fun isOld(now: Long) = numbers != null && (now - goodAt > OLD_AFTER_MS || now < goodAt - CLOCK_SLACK_MS)

    companion object {
        const val OLD_AFTER_MS = 35 * 60_000L
        private const val CLOCK_SLACK_MS = 60_000L
        private const val LOOK = "look"
        private const val MESSAGE = "message"
        private const val TRIED = "tried_at"
        private const val GOOD = "good_at"
        private const val NUMBERS = "numbers"
        private val KEPT = listOf(
            "players", "max_players", "uptime_seconds", "memory_free_mb", "memory_total_mb", "disk_free_mb", "disk_total_mb",
            "errors", "reports_open", "plans_waiting", "newest_warning"
        )

        private fun prefs(context: Context) = context.applicationContext.getSharedPreferences("widget", Context.MODE_PRIVATE)

        fun read(context: Context): WidgetState {
            val prefs = prefs(context)
            val look = Look.entries.firstOrNull { it.name == prefs.getString(LOOK, null) } ?: Look.Never
            val numbers = prefs.getString(NUMBERS, null)?.let { JSONObject(it) }
            return WidgetState(look, prefs.getString(MESSAGE, null).orEmpty(), prefs.getLong(TRIED, 0), prefs.getLong(GOOD, 0), numbers)
        }

        /** Keeps the answer to "status". */
        fun keep(context: Context, reply: Reply) {
            val now = System.currentTimeMillis()
            val look = lookOf(context, reply)
            prefs(context).edit {
                putString(LOOK, look.name)
                putString(MESSAGE, messageOf(look, reply))
                putLong(TRIED, now)
                if (reply.ok) {
                    putLong(GOOD, now)
                    putString(NUMBERS, JSONObject().apply { KEPT.forEach { if (reply.json.has(it)) put(it, reply.json.get(it)) } }.toString())
                } else {
                    remove(NUMBERS)
                }
            }
        }

        fun keepNotPaired(context: Context) = prefs(context).edit {
            clear()
            putString(LOOK, Look.NotPaired.name)
            putString(MESSAGE, NOT_PAIRED)
            putLong(TRIED, System.currentTimeMillis())
        }

        fun forget(context: Context) = prefs(context).edit { clear() }

        private fun lookOf(context: Context, reply: Reply) = when {
            reply.ok -> if (reply.json.optBoolean("database_ok")) Look.Online else Look.NoDatabase
            reply.notPaired -> Look.NotPaired
            reply.status == 0 -> if (phoneIsOnline(context)) Look.Offline else Look.PhoneOffline
            // Written by something in front of the game server, which itself does not answer. Its own refusals have another code.
            reply.status in 500..599 && reply.code == "app" -> Look.Offline
            else -> Look.NoAnswer
        }

        private fun messageOf(look: Look, reply: Reply) = when {
            reply.ok -> ""
            look == Look.NotPaired -> NOT_PAIRED
            look == Look.PhoneOffline -> "This phone has no connection, so the server cannot be checked."
            reply.code == "app" -> reply.message
            else -> "The server is busy and gave no numbers."
        }

        private fun phoneIsOnline(context: Context): Boolean {
            val manager = context.getSystemService(ConnectivityManager::class.java)
            return manager.getNetworkCapabilities(manager.activeNetwork)?.hasCapability(NetworkCapabilities.NET_CAPABILITY_INTERNET) == true
        }

        private const val NOT_PAIRED = "This phone is not paired. Tap to open the app."
    }
}
