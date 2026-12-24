package com.usermc.cityadmin.widget

import android.app.AlarmManager
import android.app.PendingIntent
import android.appwidget.AppWidgetManager
import android.appwidget.AppWidgetProvider
import android.content.ComponentName
import android.content.Context
import android.content.Intent
import android.os.Bundle
import com.usermc.cityadmin.Reply

/** The widget on the home screen. The work is done by [WidgetWorker], the drawing by [WidgetView]. */
class StatusWidget : AppWidgetProvider() {
    override fun onReceive(context: Context, intent: Intent) {
        when (intent.action) {
            REFRESH -> {
                draw(context, refreshing = true)
                WidgetWorker.lookNow(context)
            }
            GROWN_OLD -> draw(context)
            else -> super.onReceive(context, intent)
        }
    }

    /** Also comes after a restart of the phone and after an update of the app. */
    override fun onUpdate(context: Context, manager: AppWidgetManager, ids: IntArray) {
        draw(context)
        WidgetWorker.start(context)
        // Work that ends can make Android send this again: without the pause that would go round and round.
        if (System.currentTimeMillis() - WidgetState.read(context).triedAt !in 0..PAUSE_MS) WidgetWorker.lookNow(context)
    }

    override fun onAppWidgetOptionsChanged(context: Context, manager: AppWidgetManager, id: Int, options: Bundle) = draw(context)

    override fun onDisabled(context: Context) {
        WidgetWorker.stop(context)
        context.getSystemService(AlarmManager::class.java).cancel(button(context, GROWN_OLD))
        WidgetState.forget(context)
    }

    companion object {
        private const val REFRESH = "com.usermc.cityadmin.WIDGET_REFRESH"
        private const val GROWN_OLD = "com.usermc.cityadmin.WIDGET_OLD"
        private const val PAUSE_MS = 60_000L

        /** The shortest Android allows. A sleeping phone gets it as soon as it wakes up. */
        private const val WINDOW_MS = 10 * 60_000L

        private fun ids(context: Context) = AppWidgetManager.getInstance(context).getAppWidgetIds(ComponentName(context, StatusWidget::class.java))

        fun isPlaced(context: Context) = ids(context).isNotEmpty()

        fun refreshButton(context: Context) = button(context, REFRESH)

        private fun button(context: Context, action: String): PendingIntent {
            val intent = Intent(context, StatusWidget::class.java).setAction(action)
            return PendingIntent.getBroadcast(context, 0, intent, PendingIntent.FLAG_UPDATE_CURRENT or PendingIntent.FLAG_IMMUTABLE)
        }

        /** A new answer to "status", of the background check or of the open app. */
        fun show(context: Context, reply: Reply) {
            if (!isPlaced(context)) return
            WidgetState.keep(context, reply)
            if (reply.ok) {
                val old = System.currentTimeMillis() + WidgetState.OLD_AFTER_MS + 1_000
                context.getSystemService(AlarmManager::class.java).setWindow(AlarmManager.RTC, old, WINDOW_MS, button(context, GROWN_OLD))
            }
            draw(context)
        }

        fun showNotPaired(context: Context) {
            if (!isPlaced(context)) return
            WidgetState.keepNotPaired(context)
            draw(context)
        }

        fun draw(context: Context, refreshing: Boolean = false) {
            val manager = AppWidgetManager.getInstance(context)
            ids(context).forEach { manager.updateAppWidget(it, WidgetView.make(context, manager.getAppWidgetOptions(it), refreshing)) }
        }
    }
}
