package com.usermc.cityadmin

import android.content.Context
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.util.Base64
import androidx.core.content.edit
import java.security.GeneralSecurityException
import java.security.KeyStore
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec

/**
 * Keeps the device's key for the server. It is encrypted with a key that never leaves the Android Keystore, so a copy of the app's files is
 * worthless on another phone. The password is never kept. Also holds a few small settings that are not secret.
 */
class KeyVault(context: Context) {
    private val prefs = context.applicationContext.getSharedPreferences("city_admin", Context.MODE_PRIVATE)

    /** Null when this phone is not paired, or when the stored key cannot be read any more. */
    var token: String?
        get() {
            val stored = prefs.getString(TOKEN, null) ?: return null
            return try {
                val bytes = Base64.decode(stored, Base64.NO_WRAP)
                val cipher = Cipher.getInstance(CIPHER)
                cipher.init(Cipher.DECRYPT_MODE, key(), GCMParameterSpec(TAG_BITS, bytes, 0, IV_BYTES))
                String(cipher.doFinal(bytes, IV_BYTES, bytes.size - IV_BYTES), Charsets.UTF_8)
            } catch (_: GeneralSecurityException) {
                null
            } catch (_: IllegalArgumentException) {
                null
            }
        }
        set(value) {
            if (value == null) {
                prefs.edit(commit = true) { remove(TOKEN) }
                return
            }
            val cipher = Cipher.getInstance(CIPHER)
            cipher.init(Cipher.ENCRYPT_MODE, key())
            val bytes = cipher.iv + cipher.doFinal(value.toByteArray(Charsets.UTF_8))
            prefs.edit(commit = true) { putString(TOKEN, Base64.encodeToString(bytes, Base64.NO_WRAP)) }
        }

    /** The newest warning the owner has looked at. */
    var seenWarning: Long
        get() = prefs.getLong(SEEN, 0)
        set(value) = prefs.edit { putLong(SEEN, value) }

    /** The number of errors the server had when the owner last looked at the home screen of the app, at [now]. */
    fun seeErrors(count: Int, now: Long) = prefs.edit {
        putInt(SEEN_ERRORS, count)
        putLong(SEEN_ERRORS_AT, now)
    }

    /** How many of the [count] errors at the time [at] came after that. The server counts from its start, so after a restart all of them are new. */
    fun newErrors(count: Int, uptimeSeconds: Long, at: Long): Int {
        val restarted = at - uptimeSeconds * 1000 > prefs.getLong(SEEN_ERRORS_AT, 0)
        return if (restarted) count else maxOf(0, count - prefs.getInt(SEEN_ERRORS, 0))
    }

    /** The background check found the server unreachable and said so. */
    var toldUnreachable: Boolean
        get() = prefs.getBoolean(UNREACHABLE, false)
        set(value) = prefs.edit { putBoolean(UNREACHABLE, value) }

    /** Earlier console commands, newest first. */
    var history: List<String>
        get() = prefs.getString(HISTORY, null)?.split('\n')?.filter { it.isNotEmpty() } ?: emptyList()
        set(value) = prefs.edit { putString(HISTORY, value.take(HISTORY_KEPT).joinToString("\n")) }

    fun forgetEverything() = prefs.edit(commit = true) { clear() }

    private fun key(): SecretKey {
        val store = KeyStore.getInstance(STORE).apply { load(null) }
        (store.getKey(ALIAS, null) as? SecretKey)?.let { return it }
        val generator = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, STORE)
        generator.init(
            KeyGenParameterSpec.Builder(ALIAS, KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT)
                .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
                .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE)
                .setKeySize(256)
                .build()
        )
        return generator.generateKey()
    }

    private companion object {
        const val STORE = "AndroidKeyStore"
        const val ALIAS = "city_admin_token"
        const val CIPHER = "AES/GCM/NoPadding"
        const val IV_BYTES = 12
        const val TAG_BITS = 128
        const val TOKEN = "token"
        const val SEEN = "seen_warning"
        const val SEEN_ERRORS = "seen_errors"
        const val SEEN_ERRORS_AT = "seen_errors_at"
        const val UNREACHABLE = "told_unreachable"
        const val HISTORY = "console_history"
        const val HISTORY_KEPT = 30
    }
}
