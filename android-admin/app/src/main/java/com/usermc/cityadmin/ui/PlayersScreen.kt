package com.usermc.cityadmin.ui

import android.content.ClipData
import android.content.ClipboardManager
import android.content.Context
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.FilterChip
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.unit.dp
import com.usermc.cityadmin.AdminModel
import com.usermc.cityadmin.duration
import com.usermc.cityadmin.localTime
import com.usermc.cityadmin.rows

private enum class Form { None, Kick, Ban, Unban, Invite, Costs }

/** What the server understands, and how it reads. */
private val banTimes = listOf("1h" to "1 hour", "1d" to "1 day", "7d" to "1 week", "30d" to "30 days", "perm" to "For good")

private val costCommands = listOf("homemoney" to "Look", "pausecosts" to "Pause", "resumecosts" to "Go on")

@Composable
fun PlayersScreen(model: AdminModel) {
    var form by remember { mutableStateOf(Form.None) }
    var target by remember { mutableStateOf("") }
    val players = model.answers["players"]?.rows("players")
    val invites = model.answers["invites"]?.rows("invites")
    Page {
        item { Problem(model.problems["players"] ?: model.problems["invites"]) }
        item {
            Panel("Online" + if (players != null) " (${players.size})" else "") {
                if (players == null) Quiet("Looking...")
                if (players?.isEmpty() == true) Quiet("Nobody is playing now.")
                players?.forEach { player ->
                    val name = player.optString("name")
                    Column(Modifier.fillMaxWidth(), Arrangement.spacedBy(4.dp)) {
                        Row(Modifier.fillMaxWidth(), Arrangement.SpaceBetween, Alignment.CenterVertically) {
                            Text(name, style = MaterialTheme.typography.titleMedium)
                            if (player.optBoolean("admin")) Label("Admin")
                        }
                        val character = player.optString("character").ifEmpty { "no character yet" }
                        Quiet("$character, online ${duration(player.optLong("minutes") * 60)}")
                        Buttons {
                            SideButton("Kick") {
                                target = name
                                form = Form.Kick
                            }
                            SideButton("Ban", color = MaterialTheme.colorScheme.error) {
                                target = name
                                form = Form.Ban
                            }
                            SideButton("Rent and loans") {
                                target = name
                                form = Form.Costs
                            }
                        }
                    }
                }
            }
        }
        item {
            Panel("Bans") {
                Quiet("For somebody who is not online now.")
                Buttons {
                    SideButton("Ban a player", color = MaterialTheme.colorScheme.error) {
                        target = ""
                        form = Form.Ban
                    }
                    SideButton("Lift a ban") {
                        target = ""
                        form = Form.Unban
                    }
                }
            }
        }
        item {
            Panel("Rent and loans") {
                Quiet("Stop the costs of somebody who is away for a while. The days in between are free, and nobody loses a home.")
                Buttons {
                    SideButton("Pause or go on") {
                        target = ""
                        form = Form.Costs
                    }
                }
            }
        }
        item {
            Panel("Invites") {
                MainButton("New invite") { form = Form.Invite }
                if (invites?.isEmpty() == true) Quiet("There are no invites that still work.")
                invites?.forEach { invite ->
                    val code = invite.optString("invite")
                    val ends = invite.optString("expires").let { if (it.isEmpty()) "never ends" else "until ${localTime(it)}" }
                    val by = invite.optString("made_by").ifEmpty { "the server" }
                    SelectionContainer { Text(code, style = MaterialTheme.typography.titleMedium) }
                    Quiet("Used ${invite.optInt("uses")} of ${invite.optInt("max_uses")}, $ends, by $by" + invite.optString("note").let { if (it.isEmpty()) "" else ": $it" })
                    Buttons {
                        val context = LocalContext.current
                        SideButton("Copy") { copy(context, code) }
                        SideButton("Cancel", color = MaterialTheme.colorScheme.error) { model.cancelInvite(code) }
                    }
                }
            }
        }
    }
    val close = { form = Form.None }
    when (form) {
        Form.None -> Unit
        Form.Kick -> KickForm(target, close) { model.kick(target, it) }
        Form.Ban -> BanForm(target, close) { name, time, reason -> model.ban(name, time, reason) }
        Form.Unban -> UnbanForm(close) { model.unban(it) }
        Form.Costs -> CostsForm(target, close) { command, name -> model.homeCosts(command, name) }
        Form.Invite -> InviteForm(close) { uses, days, note -> model.makeInvite(uses, days, note) }
    }
    model.newInvite?.let { NewInvite(it) { model.newInvite = null } }
}

@Composable
private fun KickForm(name: String, close: () -> Unit, done: (String) -> Unit) {
    var reason by remember { mutableStateOf("") }
    FormDialog("Kick $name?", "Kick", true, close, { done(reason) }) {
        Text("They can log in again right away.")
        Field(reason, "Reason (they can read it)") { reason = it }
    }
}

@Composable
private fun BanForm(target: String, close: () -> Unit, done: (String, String, String) -> Unit) {
    var name by remember { mutableStateOf(target) }
    var time by remember { mutableStateOf("1d") }
    var reason by remember { mutableStateOf("") }
    var sure by remember { mutableStateOf(false) }
    val words = banTimes.first { it.first == time }.second.lowercase()
    if (sure) {
        FormDialog("Ban ${name.trim()}?", "Ban", true, close, { done(name.trim(), time, reason) }) {
            Text("They cannot play: $words. Reason: ${reason.trim()}.")
        }
        return
    }
    AlertDialog(
        onDismissRequest = close,
        title = { Text("Ban a player", style = MaterialTheme.typography.titleLarge) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                if (target.isEmpty()) Field(name, "Username") { name = it } else Text(target, style = MaterialTheme.typography.titleMedium)
                FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    banTimes.forEach { (value, label) -> FilterChip(time == value, { time = value }, { Text(label) }) }
                }
                Field(reason, "Reason (they can read it)") { reason = it }
            }
        },
        confirmButton = { MainButton("Next", name.isNotBlank() && reason.isNotBlank()) { sure = true } },
        dismissButton = { TextButton(close) { Text("Cancel") } }
    )
}

@Composable
private fun CostsForm(target: String, close: () -> Unit, done: (String, String) -> Unit) {
    var name by remember { mutableStateOf(target) }
    var command by remember { mutableStateOf("homemoney") }
    FormDialog("Rent and loans", "Do it", name.isNotBlank(), close, { done(command, name) }) {
        if (target.isEmpty()) Field(name, "Username") { name = it } else Text(target, style = MaterialTheme.typography.titleMedium)
        FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            costCommands.forEach { (value, label) -> FilterChip(command == value, { command = value }, { Text(label) }) }
        }
    }
}

@Composable
private fun UnbanForm(close: () -> Unit, done: (String) -> Unit) {
    var name by remember { mutableStateOf("") }
    FormDialog("Lift a ban", "Lift the ban", name.isNotBlank(), close, { done(name) }) { Field(name, "Username") { name = it } }
}

@Composable
private fun InviteForm(close: () -> Unit, done: (String, String, String) -> Unit) {
    var uses by remember { mutableStateOf("1") }
    var days by remember { mutableStateOf("7") }
    var note by remember { mutableStateOf("") }
    FormDialog("New invite", "Make it", uses.isNotBlank() && days.isNotBlank(), close, { done(uses, days, note) }) {
        Field(uses, "How many people") { uses = it }
        Field(days, "Days (or never)") { days = it }
        Field(note, "Note for yourself") { note = it }
    }
}

@Composable
private fun NewInvite(code: String, close: () -> Unit) {
    val context = LocalContext.current
    AlertDialog(
        onDismissRequest = close,
        title = { Text("The invite is ready", style = MaterialTheme.typography.titleLarge) },
        text = { SelectionContainer { Text(code, style = MaterialTheme.typography.headlineMedium) } },
        confirmButton = {
            MainButton("Copy") {
                copy(context, code)
                close()
            }
        },
        dismissButton = { TextButton(close) { Text("Close") } }
    )
}

private fun copy(context: Context, text: String) {
    context.getSystemService(ClipboardManager::class.java).setPrimaryClip(ClipData.newPlainText("Invite", text))
}
