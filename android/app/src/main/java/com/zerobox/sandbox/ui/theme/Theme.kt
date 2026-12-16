package com.zerobox.sandbox.ui.theme

import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.darkColorScheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.graphics.Color

val BgBase = Color(0xFF0B0F19)
val BgSurface = Color(0xFF0F1524)
val BgCard = Color(0xFF151D30)
val BgInput = Color(0xFF0D1322)
val BorderSubtle = Color(0xFF24304B)

val TextPrimary = Color(0xFFF1F5F9)
val TextSecondary = Color(0xFF94A3B8)
val TextMuted = Color(0xFF64748B)

val AccentCyan = Color(0xFF00E5FF)
val AccentEmerald = Color(0xFF10B981)
val AccentAmber = Color(0xFFF59E0B)
val AccentCrimson = Color(0xFFEF4444)
val AccentPurple = Color(0xFF8B5CF6)

private val ZeroBoxDarkColors = darkColorScheme(
    primary = AccentCyan,
    onPrimary = Color(0xFF071018),
    secondary = AccentEmerald,
    tertiary = AccentPurple,
    error = AccentCrimson,
    background = BgBase,
    surface = BgSurface,
    surfaceVariant = BgCard,
    onBackground = TextPrimary,
    onSurface = TextPrimary,
    onSurfaceVariant = TextSecondary,
    outline = BorderSubtle
)

@Composable
fun ZeroBoxTheme(content: @Composable () -> Unit) {
    MaterialTheme(
        colorScheme = ZeroBoxDarkColors,
        content = content
    )
}
