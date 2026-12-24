package com.usermc.cityadmin.widget

import android.app.PendingIntent
import android.appwidget.AppWidgetManager
import android.content.Context
import android.content.Intent
import android.os.Build
import android.os.Bundle
import android.util.SizeF
import android.view.View
import android.widget.RemoteViews
import com.usermc.cityadmin.KeyVault
import com.usermc.cityadmin.MainActivity
import com.usermc.cityadmin.R
import com.usermc.cityadmin.duration
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId
import java.time.format.DateTimeFormatter
import java.util.Locale
import org.json.JSONObject

/** Draws the widget in the shape that fits its size. */
object WidgetView {
    /** Smallest size in dp with normal letters. [all] = also the lines a low widget has no room for. */
    private enum class Shape(val layout: Int, val width: Float, val height: Float, val all: Boolean) {
        Tiny(R.layout.widget_tiny, 100f, 50f, false),
        Low(R.layout.widget_narrow, 150f, 160f, false),
        Tall(R.layout.widget_narrow, 150f, 205f, true),
        Wide(R.layout.widget_wide, 260f, 145f, true),
        Big(R.layout.widget_big, 320f, 200f, true)
    }

    private val hour = DateTimeFormatter.ofPattern("HH:mm", Locale.UK)
    private val dayAndHour = DateTimeFormatter.ofPattern("d MMM HH:mm", Locale.UK)
    private const val NEARLY_FULL = 90

    fun make(context: Context, options: Bundle, refreshing: Boolean): RemoteViews {
        val state = WidgetState.read(context)
        val letters = maxOf(1f, context.resources.configuration.fontScale)
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) {
            return RemoteViews(Shape.entries.associate { SizeF(it.width * letters, it.height * letters) to fill(context, it, state, refreshing) })
        }
        val width = options.getInt(AppWidgetManager.OPTION_APPWIDGET_MIN_WIDTH) / letters
        val height = options.getInt(AppWidgetManager.OPTION_APPWIDGET_MAX_HEIGHT) / letters
        return fill(context, Shape.entries.lastOrNull { it.width <= width && it.height <= height } ?: Shape.Tiny, state, refreshing)
    }

    private fun fill(context: Context, shape: Shape, state: WidgetState, refreshing: Boolean): RemoteViews {
        val views = RemoteViews(context.packageName, shape.layout)
        val open = Intent(context, MainActivity::class.java).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK or Intent.FLAG_ACTIVITY_SINGLE_TOP or Intent.FLAG_ACTIVITY_CLEAR_TOP)
        views.setOnClickPendingIntent(android.R.id.background, PendingIntent.getActivity(context, 0, open, PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE))
        views.setOnClickPendingIntent(R.id.refresh, StatusWidget.refreshButton(context))

        val old = state.isOld(System.currentTimeMillis())
        val numbers = state.numbers.takeUnless { old }
        label(views, state.look, old)
        views.setTextViewText(R.id.time, timeText(state, numbers != null, refreshing))
        if (shape == Shape.Tiny) {
            views.setTextViewText(R.id.players, numbers?.let { playersText(it) + if (alerts(context, it).isEmpty()) " players" else ", new alerts" } ?: shortText(state.look, old))
            return views
        }
        views.setViewVisibility(R.id.lines, if (numbers != null) View.VISIBLE else View.GONE)
        views.setViewVisibility(R.id.message, if (numbers == null) View.VISIBLE else View.GONE)
        if (numbers == null) {
            views.setTextViewText(R.id.message, if (old) "No fresh numbers. Tap the refresh button." else state.message)
        } else {
            lines(context, views, shape, numbers)
        }
        return views
    }

    private fun label(views: RemoteViews, look: Look, old: Boolean) {
        val (id, text) = when {
            old -> R.id.label_plain to "Not known now"
            look == Look.Online -> R.id.label_good to "Online"
            look == Look.NoDatabase -> R.id.label_bad to "Database away"
            look == Look.Offline -> R.id.label_bad to "Offline"
            look == Look.NoAnswer -> R.id.label_attention to "No answer"
            look == Look.PhoneOffline -> R.id.label_attention to "No connection"
            look == Look.NotPaired -> R.id.label_attention to "Not paired"
            else -> R.id.label_plain to "Looking..."
        }
        listOf(R.id.label_good, R.id.label_attention, R.id.label_bad, R.id.label_plain).forEach { views.setViewVisibility(it, if (it == id) View.VISIBLE else View.GONE) }
        views.setTextViewText(id, text)
    }

    private fun shortText(look: Look, old: Boolean) = when {
        old -> "No fresh numbers"
        look == Look.Offline -> "Server not reachable"
        look == Look.NoAnswer -> "No numbers"
        look == Look.PhoneOffline -> "Phone is offline"
        look == Look.NotPaired -> "Tap to pair"
        else -> ""
    }

    private fun lines(context: Context, views: RemoteViews, shape: Shape, numbers: JSONObject) {
        views.setTextViewText(R.id.players, playersText(numbers))
        views.setTextViewText(R.id.uptime, duration(numbers.optLong("uptime_seconds")))
        used(context, views, R.id.memory_line, R.id.memory, numbers.optLong("memory_free_mb"), numbers.optLong("memory_total_mb"), shape.all)
        used(context, views, R.id.disk_line, R.id.disk, numbers.optLong("disk_free_mb"), numbers.optLong("disk_total_mb"), shape.all)
        val alerts = alerts(context, numbers)
        // -1 = the server could not look that up, because its database is away.
        val none = if (numbers.optLong("newest_warning") < 0) "not known" else "nothing"
        views.setTextViewText(R.id.alerts, if (alerts.isEmpty()) none else alerts.joinToString(", "))
        color(context, views, R.id.alerts, if (alerts.isEmpty()) R.color.widget_ink else R.color.widget_alert)
    }

    /** A server that does not know the size says 0: then the line is left out. */
    private fun used(context: Context, views: RemoteViews, line: Int, value: Int, free: Long, total: Long, room: Boolean) {
        views.setViewVisibility(line, if (room && total > 0) View.VISIBLE else View.GONE)
        if (total <= 0) return
        val percent = (100 * (total - free) / total).toInt().coerceIn(0, 100)
        views.setTextViewText(value, "$percent% used")
        color(context, views, value, if (percent >= NEARLY_FULL) R.color.widget_alert else R.color.widget_ink)
    }

    private fun playersText(numbers: JSONObject) = "${numbers.optInt("players")} of ${numbers.optInt("max_players")}"

    /** What came since the owner last looked in the app, and what still waits for an answer. */
    private fun alerts(context: Context, numbers: JSONObject): List<String> {
        val vault = KeyVault(context)
        val readAt = WidgetState.read(context).goodAt
        val errors = vault.newErrors(numbers.optInt("errors"), numbers.optLong("uptime_seconds"), readAt)
        val reports = numbers.optInt("reports_open")
        val plans = numbers.optInt("plans_waiting")
        return listOfNotNull(
            if (errors > 0) count(errors, "error") else null,
            if (numbers.optLong("newest_warning") > vault.seenWarning) "warnings" else null,
            if (reports > 0) count(reports, "report") else null,
            if (plans > 0) count(plans, "plan") else null
        )
    }

    private fun count(number: Int, name: String) = if (number == 1) "1 $name" else "$number ${name}s"

    private fun timeText(state: WidgetState, fresh: Boolean, refreshing: Boolean) = when {
        refreshing && fresh -> "${clock(state.goodAt)}, refreshing..."
        refreshing -> "Refreshing..."
        fresh -> "Updated ${clock(state.goodAt)}"
        state.triedAt == 0L -> ""
        state.look == Look.NotPaired -> "Checked ${clock(state.triedAt)}"
        state.goodAt == 0L -> "Tried ${clock(state.triedAt)}"
        state.numbers != null -> "Last contact ${clock(state.goodAt)}"
        else -> "Tried ${clock(state.triedAt)}, last contact ${clock(state.goodAt)}"
    }

    private fun clock(millis: Long): String {
        val time = Instant.ofEpochMilli(millis).atZone(ZoneId.systemDefault())
        return (if (time.toLocalDate() == LocalDate.now()) hour else dayAndHour).format(time)
    }

    /** From Android 12 the home screen picks the light or dark colour itself, also when that changes later. */
    private fun color(context: Context, views: RemoteViews, view: Int, color: Int) {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) views.setColor(view, "setTextColor", color) else views.setTextColor(view, context.getColor(color))
    }
}
