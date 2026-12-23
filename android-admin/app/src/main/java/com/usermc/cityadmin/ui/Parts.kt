package com.usermc.cityadmin.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Button
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import com.usermc.cityadmin.Question

/** The scrolling page every screen is made of. */
@Composable
fun Page(content: LazyListScope.() -> Unit) {
    LazyColumn(Modifier.fillMaxSize(), contentPadding = PaddingValues(16.dp, 4.dp, 16.dp, 24.dp), verticalArrangement = Arrangement.spacedBy(12.dp), content = content)
}

@Composable
fun Panel(title: String? = null, content: @Composable ColumnScope.() -> Unit) {
    Card(Modifier.fillMaxWidth(), shape = MaterialTheme.shapes.large, colors = CardDefaults.cardColors(MaterialTheme.colorScheme.surfaceContainerLow)) {
        Column(Modifier.padding(18.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            if (title != null) Text(title, style = MaterialTheme.typography.titleLarge)
            content()
        }
    }
}

@Composable
fun Quiet(text: String, modifier: Modifier = Modifier) {
    Text(text, modifier, color = MaterialTheme.colorScheme.onSurfaceVariant, style = MaterialTheme.typography.bodyMedium)
}

/** A name on the left and its value on the right. */
@Composable
fun Line(name: String, value: String, strong: Boolean = false) {
    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
        Text(name, Modifier.weight(1f), color = MaterialTheme.colorScheme.onSurfaceVariant)
        Text(value, fontWeight = if (strong) FontWeight.Bold else FontWeight.Medium)
    }
}

enum class Mood { Good, Attention, Bad, Plain }

@Composable
fun Label(text: String, mood: Mood = Mood.Plain) {
    val colors = MaterialTheme.colorScheme
    val (back, front) = when (mood) {
        Mood.Good -> colors.secondaryContainer to colors.onSecondaryContainer
        Mood.Attention -> colors.tertiaryContainer to colors.onTertiaryContainer
        Mood.Bad -> colors.errorContainer to colors.onErrorContainer
        Mood.Plain -> colors.surfaceVariant to colors.onSurfaceVariant
    }
    Surface(color = back, contentColor = front, shape = MaterialTheme.shapes.extraSmall) {
        Text(text, Modifier.padding(horizontal = 10.dp, vertical = 4.dp), style = MaterialTheme.typography.labelLarge)
    }
}

/** What went wrong, above whatever is still known from before. */
@Composable
fun Problem(text: String?) {
    if (text == null) return
    val colors = MaterialTheme.colorScheme
    Surface(Modifier.fillMaxWidth(), color = colors.errorContainer, contentColor = colors.onErrorContainer, shape = MaterialTheme.shapes.medium) {
        Text(text, Modifier.padding(16.dp))
    }
}

@Composable
fun Buttons(content: @Composable () -> Unit) {
    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(10.dp), verticalAlignment = Alignment.CenterVertically) { content() }
}

@Composable
fun MainButton(text: String, enabled: Boolean = true, modifier: Modifier = Modifier, onClick: () -> Unit) {
    Button(onClick, modifier, enabled = enabled, shape = MaterialTheme.shapes.medium) { Text(text) }
}

@Composable
fun SideButton(text: String, enabled: Boolean = true, modifier: Modifier = Modifier, color: Color = MaterialTheme.colorScheme.primary, onClick: () -> Unit) {
    OutlinedButton(onClick, modifier, enabled = enabled, shape = MaterialTheme.shapes.medium) { Text(text, color = if (enabled) color else Color.Unspecified) }
}

@Composable
fun Field(value: String, label: String, modifier: Modifier = Modifier.fillMaxWidth(), change: (String) -> Unit) {
    OutlinedTextField(value, change, modifier, label = { Text(label) }, singleLine = true, shape = MaterialTheme.shapes.medium)
}

@Composable
fun Ask(question: Question, close: () -> Unit) {
    AlertDialog(
        onDismissRequest = close,
        title = { Text(question.title, style = MaterialTheme.typography.titleLarge) },
        text = { Text(question.text) },
        confirmButton = {
            MainButton(question.button) {
                close()
                question.yes()
            }
        },
        dismissButton = { TextButton(close) { Text("No, go back") } }
    )
}

/** A small form in a dialog. */
@Composable
fun FormDialog(title: String, button: String, enabled: Boolean, close: () -> Unit, done: () -> Unit, content: @Composable ColumnScope.() -> Unit) {
    AlertDialog(
        onDismissRequest = close,
        title = { Text(title, style = MaterialTheme.typography.titleLarge) },
        text = { Column(verticalArrangement = Arrangement.spacedBy(10.dp), content = content) },
        confirmButton = {
            MainButton(button, enabled) {
                close()
                done()
            }
        },
        dismissButton = { TextButton(close) { Text("Cancel") } }
    )
}
