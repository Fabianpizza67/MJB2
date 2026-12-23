package com.usermc.cityadmin

import android.app.Application

class CityAdminApp : Application() {
    override fun onCreate() {
        super.onCreate()
        Notices.makeChannel(this)
    }
}
