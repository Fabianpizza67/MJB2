package com.usermc.cityadmin

import android.content.Context
import androidx.work.Constraints
import androidx.work.ExistingPeriodicWorkPolicy
import androidx.work.NetworkType
import androidx.work.PeriodicWorkRequest
import androidx.work.WorkManager
import androidx.work.Worker
import androidx.work.WorkerParameters
import java.util.concurrent.TimeUnit

/**
 * Looks about every 15 minutes (the shortest Android allows) whether the server can be reached from this phone, and tells it once when it cannot
 * and once when it can again. Only runs while the phone itself has a connection.
 */
class ReachWorker(context: Context, parameters: WorkerParameters) : Worker(context, parameters) {
    override fun doWork(): Result {
        val vault = KeyVault(applicationContext)
        if (vault.token == null) return Result.success()
        val api = ServerApi { null }
        var reachable = api.isReachable()
        var tries = 1
        while (!reachable && tries < TRIES && !isStopped) {
            Thread.sleep(PAUSE_MS)
            reachable = api.isReachable()
            tries++
        }
        if (isStopped || reachable != vault.toldUnreachable) return Result.success()
        vault.toldUnreachable = !reachable
        if (reachable) {
            Notices.show(applicationContext, TAG, "Server reachable again", "This phone can reach the server again.", "home")
        } else {
            Notices.show(applicationContext, TAG, "Server unreachable", "This phone cannot reach the server.", "home")
        }
        return Result.success()
    }

    companion object {
        private const val NAME = "reach"
        private const val TAG = "reach"
        private const val TRIES = 3
        private const val PAUSE_MS = 20_000L

        fun start(context: Context) {
            val work = PeriodicWorkRequest.Builder(ReachWorker::class.java, 15, TimeUnit.MINUTES)
                .setConstraints(Constraints.Builder().setRequiredNetworkType(NetworkType.CONNECTED).build())
                .build()
            WorkManager.getInstance(context).enqueueUniquePeriodicWork(NAME, ExistingPeriodicWorkPolicy.KEEP, work)
        }

        fun stop(context: Context) {
            WorkManager.getInstance(context).cancelUniqueWork(NAME)
        }
    }
}
