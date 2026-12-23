package com.usermc.cityadmin.ui

import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Shapes
import androidx.compose.material3.Typography
import androidx.compose.material3.darkColorScheme
import androidx.compose.material3.lightColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.text.TextStyle
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp

/** Cream paper, terracotta and brown ink; at night the same room with the lamps low. */
private val Day = lightColorScheme(
    primary = Color(0xFFB4532F), onPrimary = Color(0xFFFFFAF1), primaryContainer = Color(0xFFF6D9C8), onPrimaryContainer = Color(0xFF6B2C14),
    secondary = Color(0xFF5F7352), onSecondary = Color(0xFFFFFAF1), secondaryContainer = Color(0xFFDFE7D3), onSecondaryContainer = Color(0xFF34452A),
    tertiary = Color(0xFF9A6A14), onTertiary = Color(0xFFFFFAF1), tertiaryContainer = Color(0xFFF8E3B4), onTertiaryContainer = Color(0xFF5C3F08),
    error = Color(0xFFA5281F), onError = Color(0xFFFFFAF1), errorContainer = Color(0xFFF8D5CF), onErrorContainer = Color(0xFF6E140E),
    background = Color(0xFFFBF3E6), onBackground = Color(0xFF3B2A20), surface = Color(0xFFFBF3E6), onSurface = Color(0xFF3B2A20),
    surfaceVariant = Color(0xFFF1E4D0), onSurfaceVariant = Color(0xFF6E5848), outline = Color(0xFFA58E7A), outlineVariant = Color(0xFFE5D5BE),
    surfaceContainerLowest = Color(0xFFFFFDF8), surfaceContainerLow = Color(0xFFFFFAF1), surfaceContainer = Color(0xFFFFF7EA), surfaceContainerHigh = Color(0xFFFFF7EA),
    surfaceContainerHighest = Color(0xFFF1E4D0), inverseSurface = Color(0xFF3B2A20), inverseOnSurface = Color(0xFFFBF3E6), inversePrimary = Color(0xFFE99A78)
)

private val Night = darkColorScheme(
    primary = Color(0xFFE99A78), onPrimary = Color(0xFF45190A), primaryContainer = Color(0xFF6B3520), onPrimaryContainer = Color(0xFFFFDCCB),
    secondary = Color(0xFFB3C6A3), onSecondary = Color(0xFF22311A), secondaryContainer = Color(0xFF3D4D33), onSecondaryContainer = Color(0xFFDCE9CF),
    tertiary = Color(0xFFE9C06C), onTertiary = Color(0xFF402C03), tertiaryContainer = Color(0xFF5B4312), onTertiaryContainer = Color(0xFFFBE5B8),
    error = Color(0xFFF2A297), onError = Color(0xFF560E09), errorContainer = Color(0xFF722A22), onErrorContainer = Color(0xFFFFDAD4),
    background = Color(0xFF211813), onBackground = Color(0xFFF1E3D3), surface = Color(0xFF211813), onSurface = Color(0xFFF1E3D3),
    surfaceVariant = Color(0xFF43342A), onSurfaceVariant = Color(0xFFD0BBA7), outline = Color(0xFF9A8472), outlineVariant = Color(0xFF4B3B30),
    surfaceContainerLowest = Color(0xFF1B130F), surfaceContainerLow = Color(0xFF2D221B), surfaceContainer = Color(0xFF31251E), surfaceContainerHigh = Color(0xFF392C24),
    surfaceContainerHighest = Color(0xFF43342A), inverseSurface = Color(0xFFF1E3D3), inverseOnSurface = Color(0xFF3B2A20), inversePrimary = Color(0xFFB4532F)
)

private val Rounded = Shapes(
    extraSmall = RoundedCornerShape(10.dp), small = RoundedCornerShape(14.dp), medium = RoundedCornerShape(20.dp), large = RoundedCornerShape(26.dp), extraLarge = RoundedCornerShape(30.dp)
)

private val Letters = Typography().run {
    copy(
        headlineMedium = TextStyle(fontFamily = FontFamily.Serif, fontWeight = FontWeight.SemiBold, fontSize = 30.sp, lineHeight = 36.sp),
        titleLarge = TextStyle(fontFamily = FontFamily.Serif, fontWeight = FontWeight.SemiBold, fontSize = 21.sp, lineHeight = 27.sp),
        titleMedium = titleMedium.copy(fontWeight = FontWeight.SemiBold)
    )
}

@Composable
fun CityAdminTheme(content: @Composable () -> Unit) {
    MaterialTheme(colorScheme = if (isSystemInDarkTheme()) Night else Day, shapes = Rounded, typography = Letters, content = content)
}
