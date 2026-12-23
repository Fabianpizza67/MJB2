package com.usermc.cityadmin.ui

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import com.usermc.cityadmin.AdminModel
import com.usermc.cityadmin.centsOf
import com.usermc.cityadmin.euros
import com.usermc.cityadmin.localTime
import com.usermc.cityadmin.rows
import org.json.JSONObject

@Composable
fun PlansScreen(model: AdminModel) {
    var pricing by remember { mutableStateOf<JSONObject?>(null) }
    val plans = model.answers["plans"]?.rows("plans")
    Page {
        item { Problem(model.problems["plans"]) }
        if (plans == null) item { Quiet("Looking...") }
        if (plans?.isEmpty() == true) item { Panel("No plans yet") { Quiet("When the town council agrees on a plan, it waits here for you.") } }
        items(plans.orEmpty().size) { index -> Plan(plans.orEmpty()[index], model) { pricing = it } }
    }
    pricing?.let { plan ->
        var price by remember(plan) { mutableStateOf("") }
        val cents = centsOf(price)
        FormDialog("What does it cost?", "Next", cents != null, { pricing = null }, { model.approve(plan.optLong("id"), plan.optString("title"), cents ?: 0) }) {
            Text(plan.optString("title"))
            Field(price, "Price in euros") { price = it }
        }
    }
}

@Composable
private fun Plan(plan: JSONObject, model: AdminModel, approve: (JSONObject) -> Unit) = Panel {
    val status = plan.optString("status")
    Row(Modifier.fillMaxWidth(), Arrangement.SpaceBetween, Alignment.CenterVertically) {
        Text(plan.optString("title"), Modifier.weight(1f), style = MaterialTheme.typography.titleLarge)
        when (status) {
            "waiting" -> Label("Waiting", Mood.Attention)
            "approved" -> Label("Approved", Mood.Good)
            else -> Label("Rejected", Mood.Bad)
        }
    }
    if (plan.optString("description").isNotEmpty()) Text(plan.optString("description"))
    if (plan.optString("plot").isNotEmpty()) Line("Place", plan.optString("plot"))
    Line("Sent in", localTime(plan.optString("created")))
    if (plan.optString("decided").isNotEmpty()) Line("Decided", localTime(plan.optString("decided")))
    if (plan.optLong("price_cents", -1) >= 0) Line("Price", euros(plan.optLong("price_cents")), strong = true)
    if (status == "waiting") {
        Buttons {
            MainButton("Approve") { approve(plan) }
            SideButton("Reject", color = MaterialTheme.colorScheme.error) { model.reject(plan.optLong("id"), plan.optString("title")) }
        }
    }
}
