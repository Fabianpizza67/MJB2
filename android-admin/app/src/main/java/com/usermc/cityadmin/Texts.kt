package com.usermc.cityadmin

import java.math.BigDecimal
import java.math.RoundingMode
import java.text.DecimalFormat
import java.text.DecimalFormatSymbols
import java.time.Instant
import java.time.ZoneId
import java.time.format.DateTimeFormatter
import java.time.format.DateTimeParseException
import java.util.Locale
import org.json.JSONObject

private val dayAndTime = DateTimeFormatter.ofPattern("d MMM, HH:mm", Locale.UK)
private val money = DecimalFormat("#,##0.00", DecimalFormatSymbols(Locale.forLanguageTag("nl-NL")))

/** The objects in a list of an answer. */
fun JSONObject.rows(name: String): List<JSONObject> {
    val list = optJSONArray(name) ?: return emptyList()
    return (0 until list.length()).mapNotNull { list.optJSONObject(it) }
}

fun JSONObject.lines(name: String): List<String> {
    val list = optJSONArray(name) ?: return emptyList()
    return (0 until list.length()).map { list.optString(it) }
}

/** Times come in UTC and are shown in the time of this phone. */
fun localTime(utc: String): String = try {
    dayAndTime.format(Instant.parse(utc).atZone(ZoneId.systemDefault()))
} catch (_: DateTimeParseException) {
    utc
}

fun euros(cents: Long): String = "€ " + money.format(BigDecimal.valueOf(cents, 2))

/** "1250", "1250,50" or "1250.50" in cents, or null. */
fun centsOf(typed: String): Long? {
    val text = typed.trim().replace(',', '.')
    if (!Regex("""\d{1,10}(\.\d{1,2})?""").matches(text)) return null
    return BigDecimal(text).movePointRight(2).setScale(0, RoundingMode.UNNECESSARY).toLong()
}

fun duration(seconds: Long): String {
    val minutes = seconds / 60
    val hours = minutes / 60
    return when {
        hours >= 24 -> "${hours / 24} d ${hours % 24} h"
        hours > 0 -> "$hours h ${minutes % 60} min"
        else -> "$minutes min"
    }
}

fun megabytes(mb: Long): String = when {
    mb <= 0 -> "unknown"
    mb >= 1024 -> String.format(Locale.UK, "%.1f GB", mb / 1024.0)
    else -> "$mb MB"
}
