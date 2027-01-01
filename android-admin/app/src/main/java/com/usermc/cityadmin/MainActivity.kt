package com.usermc.cityadmin

import android.Manifest
import android.content.Intent
import android.os.Build
import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.compose.BackHandler
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.result.contract.ActivityResultContracts
import androidx.activity.viewModels
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.consumeWindowInsets
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.material3.Badge
import androidx.compose.material3.BadgedBox
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.NavigationBar
import androidx.compose.material3.NavigationBarItem
import androidx.compose.material3.NavigationBarItemDefaults
import androidx.compose.material3.Scaffold
import androidx.compose.material3.SnackbarHost
import androidx.compose.material3.SnackbarHostState
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.compose.LocalLifecycleOwner
import androidx.lifecycle.repeatOnLifecycle
import com.usermc.cityadmin.ui.Ask
import com.usermc.cityadmin.ui.CityAdminTheme
import com.usermc.cityadmin.ui.ConsoleScreen
import com.usermc.cityadmin.ui.EconomyScreen
import com.usermc.cityadmin.ui.HomeScreen
import com.usermc.cityadmin.ui.PairScreen
import com.usermc.cityadmin.ui.PlansScreen
import com.usermc.cityadmin.ui.PlayersScreen
import com.usermc.cityadmin.ui.ReportsScreen
import com.usermc.cityadmin.ui.TvScreen
import kotlinx.coroutines.delay

class MainActivity : ComponentActivity() {
    private val model: AdminModel by viewModels()
    private val askNotices = registerForActivityResult(ActivityResultContracts.RequestPermission()) { }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        if (savedInstanceState == null) openFrom(intent)
        setContent {
            CityAdminTheme {
                Surface(Modifier.fillMaxSize(), color = MaterialTheme.colorScheme.background) {
                    if (model.paired) {
                        LaunchedEffect(Unit) { askForNotices() }
                        Main(model)
                    } else {
                        PairScreen(model)
                    }
                }
            }
        }
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        openFrom(intent)
    }

    /** A tapped notification says which screen it is about. */
    private fun openFrom(intent: Intent?) {
        Screen.named(intent?.getStringExtra(Notices.SCREEN))?.let { model.open(it) }
    }

    private fun askForNotices() {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU && !Notices.allowed(this)) askNotices.launch(Manifest.permission.POST_NOTIFICATIONS)
    }
}

private const val STATUS_EVERY_MS = 20_000L

@Composable
private fun Main(model: AdminModel) {
    val snackbar = remember { SnackbarHostState() }
    val owner = LocalLifecycleOwner.current
    LaunchedEffect(owner) {
        owner.lifecycle.repeatOnLifecycle(Lifecycle.State.RESUMED) {
            model.refresh()
            while (true) {
                delay(STATUS_EVERY_MS)
                model.refreshStatus()
            }
        }
    }
    LaunchedEffect(model.note) {
        model.note?.let {
            snackbar.showSnackbar(it)
            model.note = null
        }
    }
    BackHandler(model.screen != Screen.Home) { model.open(Screen.Home) }
    Scaffold(
        topBar = { Header(model) },
        bottomBar = { Tabs(model) },
        snackbarHost = { SnackbarHost(snackbar) },
        contentWindowInsets = WindowInsets(0)
    ) { space ->
        Column(Modifier.fillMaxSize().padding(space).consumeWindowInsets(space).imePadding()) {
            when (model.screen) {
                Screen.Home -> HomeScreen(model)
                Screen.Players -> PlayersScreen(model)
                Screen.Plans -> PlansScreen(model)
                Screen.Reports -> ReportsScreen(model)
                Screen.Economy -> EconomyScreen(model)
                Screen.Console -> ConsoleScreen(model)
                Screen.Tv -> TvScreen(model)
            }
        }
    }
    model.question?.let { Ask(it) { model.question = null } }
}

@Composable
private fun Header(model: AdminModel) {
    Column(Modifier.statusBarsPadding()) {
        Row(Modifier.fillMaxWidth().padding(20.dp, 10.dp, 8.dp, 6.dp), Arrangement.SpaceBetween, Alignment.CenterVertically) {
            Text(model.screen.title, style = MaterialTheme.typography.headlineMedium)
            IconButton({ model.refresh() }) { Icon(painterResource(R.drawable.ic_refresh), "Refresh", tint = MaterialTheme.colorScheme.primary) }
        }
        if (model.working > 0) LinearProgressIndicator(Modifier.fillMaxWidth().height(2.dp)) else Text("", Modifier.height(2.dp))
    }
}

@Composable
private fun Tabs(model: AdminModel) {
    NavigationBar(containerColor = MaterialTheme.colorScheme.surfaceContainer) {
        Screen.entries.filter { it.inBar }.forEach { screen ->
            val count = when (screen) {
                Screen.Plans -> model.plansWaiting
                Screen.Reports -> model.reportsOpen + model.tvReports + model.tvVideos
                else -> 0
            }
            val dot = screen == Screen.Reports && model.newWarnings
            NavigationBarItem(
                selected = model.screen == screen || screen == Screen.Reports && model.screen == Screen.Tv,
                onClick = { model.open(screen) },
                icon = {
                    BadgedBox({ if (count > 0) Badge { Text(count.toString()) } else if (dot) Badge() }) { Icon(painterResource(screen.icon), null) }
                },
                label = { Text(screen.title, maxLines = 1, softWrap = false, overflow = TextOverflow.Visible, style = MaterialTheme.typography.labelSmall) },
                colors = NavigationBarItemDefaults.colors(
                    indicatorColor = MaterialTheme.colorScheme.primaryContainer, selectedTextColor = MaterialTheme.colorScheme.primary, selectedIconColor = MaterialTheme.colorScheme.onPrimaryContainer
                )
            )
        }
    }
}
