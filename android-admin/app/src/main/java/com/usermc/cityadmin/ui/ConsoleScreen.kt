package com.usermc.cityadmin.ui

import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.material3.AssistChip
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.unit.dp
import com.usermc.cityadmin.AdminModel

@Composable
fun ConsoleScreen(model: AdminModel) {
    var line by rememberSaveable { mutableStateOf("") }
    val list = rememberLazyListState()
    val mono = MaterialTheme.typography.bodySmall.copy(fontFamily = FontFamily.Monospace)
    LaunchedEffect(model.console.size) { if (model.console.isNotEmpty()) list.animateScrollToItem(model.console.size - 1) }
    fun send() {
        model.command(line)
        line = ""
    }
    Column(Modifier.fillMaxSize().padding(horizontal = 16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        Surface(Modifier.weight(1f).fillMaxWidth(), color = MaterialTheme.colorScheme.surfaceContainerLow, shape = MaterialTheme.shapes.large) {
            if (model.console.isEmpty()) {
                Quiet("Type a command, for example help or list. Commands that change something ask you first.", Modifier.padding(18.dp))
            }
            SelectionContainer {
                LazyColumn(Modifier.fillMaxSize().padding(horizontal = 14.dp), list, verticalArrangement = Arrangement.spacedBy(6.dp)) {
                    items(model.console) { entry ->
                        Text("> " + entry.command, Modifier.padding(top = 8.dp), color = MaterialTheme.colorScheme.primary, style = mono)
                        Text(
                            entry.output, Modifier.horizontalScroll(rememberScrollState()), style = mono, softWrap = false,
                            color = if (entry.good) MaterialTheme.colorScheme.onSurface else MaterialTheme.colorScheme.error
                        )
                    }
                }
            }
        }
        if (model.history.isNotEmpty()) {
            Row(Modifier.fillMaxWidth().horizontalScroll(rememberScrollState()), Arrangement.spacedBy(8.dp), Alignment.CenterVertically) {
                model.history.take(HISTORY_SHOWN).forEach { old -> AssistChip({ line = old }, { Text(old, maxLines = 1) }) }
                if (model.console.isNotEmpty()) TextButton({ model.clearConsole() }) { Text("Clear output") }
            }
        }
        Row(Modifier.fillMaxWidth().padding(bottom = 10.dp), Arrangement.spacedBy(8.dp), Alignment.CenterVertically) {
            OutlinedTextField(
                line, { line = it }, Modifier.weight(1f), placeholder = { Text("Command") }, singleLine = true, shape = MaterialTheme.shapes.medium, textStyle = mono,
                keyboardOptions = KeyboardOptions(KeyboardCapitalization.None, autoCorrectEnabled = false, imeAction = ImeAction.Send),
                keyboardActions = KeyboardActions(onSend = { send() })
            )
            MainButton("Run", line.isNotBlank() && model.working == 0) { send() }
        }
    }
}

private const val HISTORY_SHOWN = 12
