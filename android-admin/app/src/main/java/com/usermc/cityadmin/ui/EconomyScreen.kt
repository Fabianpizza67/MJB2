package com.usermc.cityadmin.ui

import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import com.usermc.cityadmin.AdminModel
import com.usermc.cityadmin.euros
import com.usermc.cityadmin.localTime
import com.usermc.cityadmin.rows
import org.json.JSONObject

@Composable
fun EconomyScreen(model: AdminModel) = Page {
    val money = model.answers["economy"]
    item { Problem(model.problems["economy"]) }
    if (money == null) {
        item { Quiet("Looking...") }
        return@Page
    }
    item {
        Panel("All money") {
            Text(euros(money.optLong("total_cents")), style = MaterialTheme.typography.headlineMedium, color = MaterialTheme.colorScheme.primary)
            Line("Players, in the bank", euros(money.optLong("bank_cents")))
            Line("Players, in cash", euros(money.optLong("cash_cents")))
            Line("Companies", euros(money.optLong("company_cents")))
            Line("Shops", euros(money.optLong("shop_cents")))
            Line("Town", euros(money.optLong("town_cents")))
        }
    }
    item { Groups("New money, last 24 hours", "From town people, wages and the like.", money.optLong("day_in_cents"), money.rows("money_in")) }
    item { Groups("Spent money, last 24 hours", "Wholesale, fuel, fees and the like.", money.optLong("day_out_cents"), money.rows("money_out")) }
    item {
        Panel("Biggest moves") {
            Quiet("Of the last ${money.optInt("move_days")} days.")
            val moves = money.rows("biggest")
            if (moves.isEmpty()) Quiet("No money moved.")
            moves.forEach { move ->
                HorizontalDivider(color = MaterialTheme.colorScheme.outlineVariant)
                Line("${move.optString("from")} to ${move.optString("to")}", euros(move.optLong("cents")), strong = true)
                Quiet("${move.optString("reason")}, ${localTime(move.optString("at"))}")
            }
        }
    }
}

@Composable
private fun Groups(title: String, what: String, total: Long, groups: List<JSONObject>) = Panel(title) {
    Quiet(what)
    Line("Together", euros(total), strong = true)
    groups.forEach { Line("${it.optString("reason")} (${it.optLong("count")}x)", euros(it.optLong("cents"))) }
}
