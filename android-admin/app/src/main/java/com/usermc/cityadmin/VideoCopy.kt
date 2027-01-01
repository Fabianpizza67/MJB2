package com.usermc.cityadmin

import android.content.Context
import java.io.File
import java.io.IOException
import java.security.MessageDigest

/** Gets the server's own copy of a web video, to look at on this phone. The link of the player is never opened. */
class VideoCopy(private val context: Context, private val api: ServerApi) {
    private val folder get() = File(context.cacheDir, "videos")

    /** Nothing that was looked at stays on the phone. */
    fun clear() {
        folder.listFiles()?.forEach { it.delete() }
    }

    /** The file, or null with the reason in [problem]. Blocking. */
    fun get(id: Long, bytes: Long, hash: String, ending: String, progress: (Int) -> Boolean, problem: (String) -> Unit): File? {
        if (bytes !in 1..LARGEST || ending !in setOf("mp4", "webm")) {
            problem("This copy cannot be shown.")
            return null
        }
        clear()
        folder.mkdirs()
        val file = File(folder, "$id.$ending")
        val digest = MessageDigest.getInstance("SHA-256")
        try {
            var from = 0L
            file.outputStream().use { out ->
                while (from < bytes) {
                    val (data, text) = api.part(id, from)
                    if (data == null || data.isEmpty() || from + data.size > bytes) {
                        problem(text ?: "The copy on the server changed. Look at the list again.")
                        file.delete()
                        return null
                    }
                    out.write(data)
                    digest.update(data)
                    from += data.size
                    if (!progress((from * 100 / bytes).toInt())) {
                        file.delete()
                        return null
                    }
                }
            }
        } catch (_: IOException) {
            file.delete()
            problem("There is no room on this phone for the video.")
            return null
        }
        if (digest.digest().joinToString("") { "%02x".format(it) } != hash) {
            file.delete()
            problem("The copy did not come over well. Try again.")
            return null
        }
        return file
    }

    private companion object {
        const val LARGEST = 1_000_000_000L
    }
}
