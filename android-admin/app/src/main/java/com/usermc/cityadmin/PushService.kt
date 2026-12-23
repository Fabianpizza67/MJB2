package com.usermc.cityadmin

import android.content.Context
import com.google.firebase.FirebaseApp
import com.google.firebase.messaging.FirebaseMessaging
import com.google.firebase.messaging.FirebaseMessagingService
import com.google.firebase.messaging.RemoteMessage
import kotlin.concurrent.thread
import org.json.JSONObject

/** Notifications from the server through Firebase. While the app is closed Android shows them by itself. */
class PushService : FirebaseMessagingService() {
    override fun onMessageReceived(message: RemoteMessage) {
        val notice = message.notification ?: return
        Notices.show(this, notice.tag ?: "server", notice.title.orEmpty(), notice.body.orEmpty(), message.data[Notices.SCREEN] ?: "home")
    }

    override fun onNewToken(token: String) = tell(this, token)

    companion object {
        /** False when the app was built without google-services.json. */
        fun isBuiltIn(context: Context) = BuildConfig.PUSH && FirebaseApp.getApps(context).isNotEmpty()

        /** Tells the server where notifications for this phone go. Done at every start, so a missed time does no harm. */
        fun register(context: Context) {
            if (isBuiltIn(context)) {
                FirebaseMessaging.getInstance().token.addOnSuccessListener { tell(context, it) }
            }
        }

        fun stop(context: Context) {
            if (isBuiltIn(context)) {
                FirebaseMessaging.getInstance().deleteToken()
            }
        }

        private fun tell(context: Context, address: String) {
            val vault = KeyVault(context)
            thread(name = "push-address") {
                if (vault.token != null) {
                    ServerApi { vault.token }.post("push-token", JSONObject().put("push_token", address))
                }
            }
        }
    }
}
