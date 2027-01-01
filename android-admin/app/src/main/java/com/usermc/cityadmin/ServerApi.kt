package com.usermc.cityadmin

import java.io.IOException
import java.net.HttpURLConnection
import java.net.URL
import org.json.JSONException
import org.json.JSONObject

/** An answer of the server. [status] 0 = it could not be reached. */
class Reply(val status: Int, val json: JSONObject) {
    val ok get() = status == 200 && json.optBoolean("ok")
    val code: String get() = json.optString("code")
    val message: String get() = json.optString("message")

    /** The server wants a yes from the owner first; [message] is the question. */
    val asksFirst get() = status == 409 && code == "confirm"

    /** This phone was removed on the server. */
    val notPaired get() = status == 401 && code == "not_paired"
}

/** The admin API over HTTPS. Blocking: call it from a worker thread. */
class ServerApi(private val token: () -> String?) {
    fun get(path: String) = call("GET", "/admin/$path", null, token())

    fun post(path: String, body: JSONObject) = call("POST", "/admin/$path", body, token())

    fun pair(email: String, password: String, device: String) =
        call("POST", "/admin/pair", JSONObject().put("email", email).put("password", password).put("device", device), null)

    /** A piece of the copy of a web video, or null and why not. */
    fun part(id: Long, from: Long): Pair<ByteArray?, String?> {
        var data: ByteArray? = null
        val reply = call("POST", "/admin/tv/videos/part", JSONObject().put("id", id).put("from", from), token()) { data = it }
        return data to if (data == null) reply.message else null
    }

    fun isReachable() = call("GET", "/health", null, null).status == 200

    private fun call(method: String, path: String, body: JSONObject?, key: String?, file: ((ByteArray) -> Unit)? = null): Reply {
        var connection: HttpURLConnection? = null
        return try {
            connection = URL(BuildConfig.SERVER_URL + path).openConnection() as HttpURLConnection
            connection.requestMethod = method
            connection.connectTimeout = CONNECT_MS
            connection.readTimeout = READ_MS
            connection.instanceFollowRedirects = false
            connection.useCaches = false
            connection.setRequestProperty("Accept", "application/json")
            if (key != null) connection.setRequestProperty("Authorization", "Bearer $key")
            if (body != null) {
                val bytes = body.toString().toByteArray(Charsets.UTF_8)
                connection.doOutput = true
                connection.setRequestProperty("Content-Type", "application/json; charset=utf-8")
                connection.setFixedLengthStreamingMode(bytes.size)
                connection.outputStream.use { it.write(bytes) }
            }
            val status = connection.responseCode
            val stream = if (status < 400) connection.inputStream else connection.errorStream
            if (file != null && status == 200) {
                file(stream.use { it.readBytes() })
                return Reply(status, JSONObject().put("ok", true))
            }
            val text = stream?.use { it.readBytes().toString(Charsets.UTF_8) }.orEmpty()
            Reply(status, readJson(text) ?: problem(textFor(status)))
        } catch (_: IOException) {
            Reply(0, problem("The server cannot be reached."))
        } finally {
            connection?.disconnect()
        }
    }

    private fun readJson(text: String): JSONObject? = try {
        JSONObject(text).takeIf { it.optString("message").isNotEmpty() || it.optBoolean("ok") }
    } catch (_: JSONException) {
        null
    }

    private fun textFor(status: Int) = when (status) {
        404 -> "The admin API is not switched on at the server."
        in 500..599 -> "The server is not running or is starting (HTTP $status)."
        else -> "Unexpected answer from the server (HTTP $status)."
    }

    private fun problem(text: String) = JSONObject().put("ok", false).put("code", "app").put("message", text)

    private companion object {
        const val CONNECT_MS = 10_000
        const val READ_MS = 25_000
    }
}
