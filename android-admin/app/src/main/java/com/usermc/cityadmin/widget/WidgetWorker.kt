package com.usermc.cityadmin.widget

import android.content.Context
import android.os.Build
import androidx.work.ExistingPeriodicWorkPolicy
import androidx.work.ExistingWorkPolicy
import androidx.work.OneTimeWorkRequest
import androidx.work.OutOfQuotaPolicy
import androidx.work.PeriodicWorkRequest
import androidx.work.WorkManager
import androidx.work.Worker
import androidx.work.WorkerParameters
import com.usermc.cityadmin.KeyVault
import com.usermc.cityadmin.ServerApi
import java.util.concurrent.TimeUnit

/**
 * Asks the server for its status (only that, and only to look) for the widget: about every 15 minutes while there is a widget, and after a tap on
 * its refresh button. Also runs without a connection, because then the widget has to say so.
 */
class WidgetWorker(context: Context, parameters: WorkerParameters) : Worker(context, parameters) {
    override fun doWork(): Result {
        if (!StatusWidget.isPlaced(applicationContext)) return Result.success()
        val key = KeyVault(applicationContext).token
        if (key == null) {
            StatusWidget.showNotPaired(applicationContext)
            return Result.success()
        }
        val api = ServerApi { key }
        var reply = api.get("status")
        if (reply.status == 0 && !isStopped) {
            Thread.sleep(PAUSE_MS)
            reply = api.get("status")
        }
        // The phone can be unpaired or paired again in the meantime: then this answer is not about the pairing of now.
        if (!isStopped && KeyVault(applicationContext).token == key) StatusWidget.show(applicationContext, reply)
        return Result.success()
    }

    companion object {
        private const val EVERY = "widget"
        private const val NOW = "widget-now"
        private const val PAUSE_MS = 3_000L

        fun start(context: Context) {
            val work = PeriodicWorkRequest.Builder(WidgetWorker::class.java, 15, TimeUnit.MINUTES).build()
            WorkManager.getInstance(context).enqueueUniquePeriodicWork(EVERY, ExistingPeriodicWorkPolicy.KEEP, work)
        }

        fun lookNow(context: Context) {
            val work = OneTimeWorkRequest.Builder(WidgetWorker::class.java)
            // Before Android 12 this would need a notification while it runs.
            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.S) work.setExpedited(OutOfQuotaPolicy.RUN_AS_NON_EXPEDITED_WORK_REQUEST)
            WorkManager.getInstance(context).enqueueUniqueWork(NOW, ExistingWorkPolicy.REPLACE, work.build())
        }

        fun stop(context: Context) {
            WorkManager.getInstance(context).cancelUniqueWork(EVERY)
            WorkManager.getInstance(context).cancelUniqueWork(NOW)
        }
    }
}
