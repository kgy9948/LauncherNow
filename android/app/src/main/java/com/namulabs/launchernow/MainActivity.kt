package com.namulabs.launchernow

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.SystemBarStyle
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.lifecycleScope
import kotlinx.coroutines.launch

/** Now 앱 공통 '심플 라이트 · 심플 다크' (포인트 색만 LauncherNow 남색) */
class Pal(val dark: Boolean, val window: Color, val surface: Color, val border: Color, val text: Color, val sub: Color, val accent: Color, val good: Color, val warn: Color)
private fun c(rgb: Long) = Color(0xFF000000 or rgb)
private val Light = Pal(false, c(0xF5F6FA), c(0xFFFFFF), c(0xE3E5EC), c(0x15171C), c(0x6A6F7E), c(0x4F6BFF), c(0x2EA043), c(0xD68C00))
private val Dark = Pal(true, c(0x111215), c(0x1B1C21), c(0x2E3038), c(0xECECF1), c(0x9A9CAA), c(0x6F86FF), c(0x46D17E), c(0xFFC14D))
private val LocalPal = staticCompositionLocalOf { Dark }
private val Shape = RoundedCornerShape(16.dp)
private val Btn = RoundedCornerShape(11.dp)

class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        setContent {
            val dark = when (Store.theme) { "dark" -> true; "light" -> false; else -> isSystemInDarkTheme() }
            DisposableEffect(dark) {
                enableEdgeToEdge(statusBarStyle = SystemBarStyle.auto(android.graphics.Color.TRANSPARENT, android.graphics.Color.TRANSPARENT) { dark },
                    navigationBarStyle = SystemBarStyle.auto(0xE6FFFFFF.toInt(), 0x801B1B1B.toInt()) { dark })
                onDispose {}
            }
            val p = if (dark) Dark else Light
            CompositionLocalProvider(LocalPal provides p) {
                val scheme = if (dark) darkColorScheme(primary = p.accent, background = p.window, surface = p.window, onSurface = p.text, outline = p.border)
                             else lightColorScheme(primary = p.accent, background = p.window, surface = p.window, onSurface = p.text, outline = p.border)
                MaterialTheme(colorScheme = scheme) { Surface(Modifier.fillMaxSize(), color = p.window) { Screen(this) } }
            }
        }
    }

    override fun onResume() {
        super.onResume()
        // 설치 · 지우기 화면에서 돌아오면 설치 상태를 다시 본다
        lifecycleScope.launch {
            if (Store.purging) Store.continuePurge(this@MainActivity)
            Store.refresh(this@MainActivity)
            if (Store.updateQueue.isNotEmpty()) Store.continueUpdateAll(this@MainActivity)
        }
    }
}

@Composable
private fun Screen(act: MainActivity) {
    val p = LocalPal.current
    val ctx = LocalContext.current
    val scope = rememberCoroutineScope()
    var tab by remember { mutableStateOf(0) }
    fun rank(a: AppItem): Int {
        val have = Store.installed[a.pkg] ?: return 2
        val r = Store.releases[a.id]
        return if (r?.version != null && newer(r.version, parseVersion(have))) 0 else 1
    }
    val mobile = Store.apps.filter { it.mobile }.sortedBy { rank(it) }
    val updates = Store.updatable().size
    val pc = Store.apps.filter { it.group != "mobile" }
    LazyColumn(Modifier.fillMaxSize().systemBarsPadding(), contentPadding = PaddingValues(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
        item {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Column(Modifier.weight(1f)) {
                    Text("LauncherNow", fontSize = 26.sp, fontWeight = FontWeight.Bold, color = p.text)
                    Text(t("Now 시리즈 · RealCam 을 한곳에서 설치 · 업데이트", "Install and update the Now series and RealCam in one place"), fontSize = 13.sp, color = p.sub)
                }
                if (Store.loading) CircularProgressIndicator(Modifier.size(22.dp), strokeWidth = 2.dp)
                else TextButton(onClick = { scope.launch { Store.refresh(ctx, force = true) } }) { Text(t("새로 고침", "Refresh")) }
            }
        }
        item { SelfUpdate() }
        Store.status?.let { s -> item { Card(p) { Text(s, color = p.warn, fontSize = 14.sp); TextButton(onClick = { Store.status = null }) { Text(t("닫기", "Dismiss")) } } } }
        item {
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                FilterChip(tab == 0, { tab = 0 }, label = { Text(t("폰 · 태블릿 앱", "Phone & tablet apps") + " ${mobile.size}" + if (updates > 0) t(" · 업데이트 $updates", " · $updates updates") else "") })
                FilterChip(tab == 1, { tab = 1 }, label = { Text(t("PC 앱", "PC apps") + " ${pc.size}") })
            }
        }
        if (tab == 0) {
            if (updates > 1 || Store.updateQueue.isNotEmpty()) item {
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.CenterVertically) {
                    if (Store.updateQueue.isEmpty()) Button(onClick = { scope.launch { Store.startUpdateAll(ctx) } }, shape = Btn) { Text(t("모두 업데이트 ($updates)", "Update all ($updates)")) }
                    else {
                        Text(t("차례로 업데이트하는 중 · 남은 ${Store.updateQueue.size}개", "Updating one by one · ${Store.updateQueue.size} left"), fontSize = 13.sp, color = p.text, modifier = Modifier.weight(1f))
                        TextButton(onClick = { Store.stopUpdateAll() }) { Text(t("그만", "Stop")) }
                    }
                }
            }
            items(mobile, key = { it.id }) { MobileCard(it) }
            item { Text(t("앱은 GitHub 릴리스에서 직접 받습니다. 처음 설치할 때 'LauncherNow 에서 앱 설치 허용'을 한 번 켜야 합니다.", "Apps download straight from GitHub releases. The first install asks you to allow installs from LauncherNow."), fontSize = 12.sp, color = p.sub) }
        } else {
            items(pc, key = { it.id }) { PcCard(it) }
            item { Text(t("PC 앱은 PC 의 LauncherNow 로 설치하세요. 여기서는 소개 페이지를 엽니다.", "Install PC apps with LauncherNow on the PC. Here you can open their pages."), fontSize = 12.sp, color = p.sub) }
        }
        item { Settings() }
    }
}

@Composable
private fun Card(p: Pal, content: @Composable ColumnScope.() -> Unit) {
    Surface(Modifier.fillMaxWidth(), shape = Shape, color = p.surface, border = if (p.dark) null else BorderStroke(1.dp, p.border)) {
        Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) { content() }
    }
}

@Composable
private fun Icon(a: AppItem) {
    val bmp = Store.icons[a.id]
    if (bmp != null) Image(bmp.asImageBitmap(), null, Modifier.size(48.dp).clip(RoundedCornerShape(12.dp)))
    else Box(Modifier.size(48.dp).clip(RoundedCornerShape(12.dp)).background(Color(a.color)), contentAlignment = Alignment.Center) {
        Text(a.name.take(1), color = Color.White, fontWeight = FontWeight.Bold, fontSize = 22.sp)
    }
}

@Composable
private fun MobileCard(a: AppItem) {
    val p = LocalPal.current
    val ctx = LocalContext.current
    val scope = rememberCoroutineScope()
    val pkg = a.pkg!!
    val have = Store.installed[pkg]
    val rel = Store.releases[a.id]
    val upd = have != null && rel?.version != null && newer(rel.version, parseVersion(have))
    val skip = upd && Store.skipped(a.id, rel)
    val prog = Store.progress[a.id]
    var notes by remember { mutableStateOf(false) }
    val compact = Store.lab("compact")
    Card(p) {
        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
            Icon(a)
            Column(Modifier.weight(1f)) {
                Text(a.name, fontWeight = FontWeight.Bold, fontSize = 17.sp, color = p.text)
                val state = when {
                    have == null -> t("설치 안 됨", "Not installed") + (rel?.version?.let { " · v" + rel.versionText } ?: "")
                    upd -> t("새 버전 ", "Update ") + "v${rel!!.versionText}" + t(" (지금 v$have)", " (now v$have)") + if (skip) t(" · 건너뜀", " · skipped") else ""
                    else -> t("설치됨 · v", "Installed · v") + have
                }
                Text(state, fontSize = 13.sp, color = if (upd && !skip) p.warn else if (have != null) p.good else p.sub)
            }
        }
        if (!compact) Text(a.description, fontSize = 14.sp, color = p.sub, maxLines = 3, overflow = TextOverflow.Ellipsis)
        if (rel?.error != null && have == null) Text(rel.error, fontSize = 12.sp, color = p.warn)
        if (prog != null) LinearProgressIndicator(progress = { prog / 100f }, Modifier.fillMaxWidth())
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            when {
                have == null -> Button(onClick = { rel?.let { scope.launch { Store.install(ctx, a.id, it) } } }, enabled = rel?.apkUrl != null && prog == null, shape = Btn) { Text(t("설치", "Install")) }
                upd -> Button(onClick = { scope.launch { Store.install(ctx, a.id, rel!!) } }, enabled = prog == null, shape = Btn) { Text(t("업데이트", "Update")) }
                else -> Button(onClick = { Store.open(ctx, pkg) }, shape = Btn) { Text(t("열기", "Open")) }
            }
            if (have != null && upd) OutlinedButton(onClick = { Store.open(ctx, pkg) }, shape = Btn) { Text(t("열기", "Open")) }
            if (have != null) OutlinedButton(onClick = { Store.uninstall(ctx, pkg) }, shape = Btn) { Text(t("삭제", "Remove")) }
            TextButton(onClick = { Store.openUrl(ctx, a.siteUrl) }) { Text(t("사이트", "Site")) }
        }
        if (upd) Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            TextButton(onClick = { notes = true }) { Text(t("변경 내역", "What's new")) }
            TextButton(onClick = { Store.setSkip(a.id, if (skip) null else rel!!.versionText) }) { Text(if (skip) t("다시 알리기", "Remind me") else t("이 업데이트 건너뛰기", "Skip this update")) }
        }
    }
    if (notes && rel != null) AlertDialog(onDismissRequest = { notes = false },
        title = { Text(a.name + " v" + rel.versionText) },
        text = { Text(notesPart(rel.notes).ifEmpty { t("(설명 없음)", "(no notes)") }, modifier = Modifier.heightIn(max = 420.dp).verticalScroll(rememberScrollState()), fontSize = 14.sp) },
        confirmButton = { TextButton(onClick = { notes = false }) { Text(t("닫기", "Close")) } })
}

/** 한국어 + '---' + 영어 로 쓴 릴리스 노트에서 폰 언어 부분만 (### · ** 걷어냄) */
private fun notesPart(body: String): String {
    val b = body.replace("\r\n", "\n").trim()
    val m = Regex("(?m)^-{3,}\\s*$").find(b)
    val part = if (m == null) b else if (t("ko", "en") == "en") b.substring(m.range.last + 1) else b.substring(0, m.range.first)
    return part.replace(Regex("(?m)^#{1,6}\\s*"), "").replace("**", "").replace("`", "").trim()
}

@Composable
private fun PcCard(a: AppItem) {
    val p = LocalPal.current
    val ctx = LocalContext.current
    Card(p) {
        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
            Icon(a)
            Column(Modifier.weight(1f)) {
                Text(a.name, fontWeight = FontWeight.Bold, fontSize = 17.sp, color = p.text)
                Text(a.description, fontSize = 13.sp, color = p.sub, maxLines = 2, overflow = TextOverflow.Ellipsis)
            }
        }
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            OutlinedButton(onClick = { Store.openUrl(ctx, a.siteUrl) }, shape = Btn) { Text(t("사이트", "Site")) }
            TextButton(onClick = { Store.openUrl(ctx, "https://github.com/${a.repo}") }) { Text("GitHub") }
        }
    }
}

/** LauncherNow (폰) 자신의 새 버전 */
@Composable
private fun SelfUpdate() {
    val p = LocalPal.current
    val ctx = LocalContext.current
    val scope = rememberCoroutineScope()
    val rel = Store.releases[Store.SELF] ?: return
    val cur = Store.installed[ctx.packageName]
    if (rel.apkUrl == null || !newer(rel.version, parseVersion(cur))) return
    Card(p) {
        Text(t("LauncherNow 새 버전 ", "LauncherNow update ") + "v${rel.versionText}", fontWeight = FontWeight.Bold, color = p.text)
        val prog = Store.progress[Store.SELF]
        if (prog != null) LinearProgressIndicator(progress = { prog / 100f }, Modifier.fillMaxWidth())
        Button(onClick = { scope.launch { Store.install(ctx, Store.SELF, rel) } }, enabled = prog == null, shape = Btn) { Text(t("받아서 설치", "Download & install")) }
    }
}

/** 설정 안: LauncherNow 자신의 버전 · 업데이트 확인 · 업데이트 */
@Composable
private fun SelfVersion() {
    val p = LocalPal.current
    val ctx = LocalContext.current
    val scope = rememberCoroutineScope()
    val cur = Store.installed[ctx.packageName] ?: ""
    val rel = Store.releases[Store.SELF]
    val upd = rel?.apkUrl != null && newer(rel.version, parseVersion(cur))
    val prog = Store.progress[Store.SELF]
    Text(t("LauncherNow 업데이트", "LauncherNow updates"), fontWeight = FontWeight.Bold, color = p.text)
    val line = when {
        Store.loading -> t("확인하는 중…", "Checking…")
        rel?.error != null -> t("확인하지 못했습니다: ", "Couldn't check: ") + rel.error
        upd -> t("새 버전 v${rel!!.versionText} 이 있습니다 (지금 v$cur)", "Version ${rel!!.versionText} is available (now $cur)")
        rel != null -> t("최신 버전입니다 · v$cur", "Up to date · v$cur")
        else -> t("지금 v$cur", "Now v$cur")
    }
    Text(line, fontSize = 14.sp, color = if (upd) p.warn else if (rel?.error != null) p.warn else p.sub)
    if (Store.checkedAt > 0) Text(t("마지막 확인 ", "Last checked ") + android.text.format.DateFormat.getTimeFormat(ctx).format(java.util.Date(Store.checkedAt)), fontSize = 12.sp, color = p.sub)
    if (prog != null) LinearProgressIndicator(progress = { prog / 100f }, Modifier.fillMaxWidth())
    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        if (upd) Button(onClick = { scope.launch { Store.install(ctx, Store.SELF, rel!!) } }, enabled = prog == null, shape = Btn) { Text(t("업데이트", "Update")) }
        OutlinedButton(onClick = { scope.launch { Store.refresh(ctx, force = true) } }, enabled = !Store.loading && prog == null, shape = Btn) { Text(t("업데이트 확인", "Check for updates")) }
    }
}

@Composable
private fun Settings() {
    val p = LocalPal.current
    val ctx = LocalContext.current
    Card(p) {
        Text(t("화면", "Appearance"), fontWeight = FontWeight.Bold, color = p.text)
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            listOf("system" to t("시스템 따라가기", "System"), "light" to t("심플 라이트", "Simple light"), "dark" to t("심플 다크", "Simple dark")).forEach { (k, l) ->
                FilterChip(Store.theme == k, { Store.saveTheme(k) }, label = { Text(l) })
            }
        }
        SelfVersion()
        PurgeAll()
        Labs()
        Text(t("문의 · 후원", "Contact & support"), fontWeight = FontWeight.Bold, color = p.text)
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            OutlinedButton(onClick = { Store.openUrl(ctx, "mailto:kgy9948@naver.com?subject=" + android.net.Uri.encode("[LauncherNow Android]")) }, shape = Btn) { Text(t("이메일", "Email")) }
            OutlinedButton(onClick = { Store.openUrl(ctx, "https://x.com/daenamu_Labs") }, shape = Btn) { Text("X") }
            OutlinedButton(onClick = { Store.openUrl(ctx, "https://kgy9948.github.io/#support") }, shape = Btn) { Text(t("후원", "Support")) }
        }
        Text("NAMU.LABS · MIT · " + t("버전 ", "version ") + (Store.installed[ctx.packageName] ?: ""), fontSize = 12.sp, color = p.sub)
    }
}

/** 설정 안: 이 기기의 Now 앱 모두 지우기 (앱마다 Android 삭제 확인) */
@Composable
private fun PurgeAll() {
    val p = LocalPal.current
    val ctx = LocalContext.current
    val scope = rememberCoroutineScope()
    var ask by remember { mutableStateOf(false) }
    var self by remember { mutableStateOf(false) }
    Text(t("모든 Now 앱 지우기", "Remove all Now apps"), fontWeight = FontWeight.Bold, color = p.text)
    Text(t("이 기기의 Now 앱을 모두 지웁니다. 앱을 지우면 그 앱의 설정 · 기록 · 캐시도 함께 지워집니다 (사진처럼 공용 폴더에 저장한 파일은 남습니다). 앱마다 Android 삭제 확인이 차례로 뜹니다.",
        "Removes every Now app on this device, with its settings, history and cache (files saved to shared folders, like photos, stay). Android asks to confirm each app in turn."), fontSize = 13.sp, color = p.sub)
    if (Store.purging) {
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.CenterVertically) {
            CircularProgressIndicator(Modifier.size(18.dp), strokeWidth = 2.dp)
            Text(t("지우는 중… 남은 ${Store.purgeQueue.size}개", "Removing… ${Store.purgeQueue.size} left"), fontSize = 13.sp, color = p.text, modifier = Modifier.weight(1f))
            TextButton(onClick = { Store.stopPurge() }) { Text(t("그만", "Stop")) }
        }
    } else OutlinedButton(onClick = { ask = true }, shape = Btn, colors = ButtonDefaults.outlinedButtonColors(contentColor = Color(0xFFE5484D))) { Text(t("모두 지우기…", "Remove all…")) }
    if (ask) {
        val list = remember { Store.nowPackages(ctx).map { Store.appName(ctx, it) } }
        AlertDialog(onDismissRequest = { ask = false },
            title = { Text(t("모든 Now 앱 지우기", "Remove all Now apps")) },
            text = {
                Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                    Text(if (list.isEmpty()) t("이 기기에 다른 Now 앱이 없습니다.", "No other Now apps on this device.")
                         else t("지울 앱 (${list.size}개): ", "Apps to remove (${list.size}): ") + list.joinToString(", "))
                    Text(t("설정 · 기록도 함께 지워져 되돌릴 수 없습니다.", "Their settings and history go too. This can't be undone."), color = p.warn, fontSize = 13.sp)
                    Row(verticalAlignment = Alignment.CenterVertically, modifier = Modifier.fillMaxWidth()) {
                        Checkbox(self, { self = it })
                        Text(t("LauncherNow 도 맨 마지막에 지우기", "Remove LauncherNow too, last"))
                    }
                }
            },
            confirmButton = { TextButton(onClick = { ask = false; scope.launch { Store.startPurge(ctx, self) } }, enabled = list.isNotEmpty() || self,
                colors = ButtonDefaults.textButtonColors(contentColor = Color(0xFFE5484D))) { Text(t("지우기", "Remove")) } },
            dismissButton = { TextButton(onClick = { ask = false }) { Text(t("취소", "Cancel")) } })
    }
}

/** 설정 안: 🧪 실험실 (기본 꺼짐) */
@Composable
private fun Labs() {
    val p = LocalPal.current
    val ctx = LocalContext.current
    val scope = rememberCoroutineScope()
    var ask by remember { mutableStateOf<String?>(null) }
    Text(t("실험실", "Labs"), fontWeight = FontWeight.Bold, color = p.text)
    Text(t("실험 기능은 불안정하거나 예고 없이 바뀌거나 빠질 수 있습니다. 문제가 생기면 끄세요.", "Experimental features can be unstable and may change or disappear without notice. Turn them off if something goes wrong."), fontSize = 13.sp, color = p.warn)
    val items = listOf(
        Triple("beta", t("🧪 베타(사전 릴리스) 받기", "🧪 Get betas (pre-releases)"), t("새 버전 확인 · 업데이트에 사전 릴리스도 넣습니다. 버그가 있을 수 있습니다.", "Includes pre-releases in update checks. They may have bugs.")),
        Triple("wifiOnly", t("🧪 Wi‑Fi 에서만 받기", "🧪 Download on Wi‑Fi only"), t("모바일 데이터 · 핫스팟처럼 요금이 드는 연결에서는 앱을 받지 않습니다.", "Doesn't download apps on metered connections such as mobile data or hotspots.")),
        Triple("compact", t("🧪 촘촘한 목록", "🧪 Compact list"), t("앱 카드에서 설명을 숨겨 한 화면에 더 많이 보여 줍니다.", "Hides descriptions on app cards to fit more on screen.")),
    )
    for ((id, name, desc) in items) {
        Row(verticalAlignment = Alignment.CenterVertically, modifier = Modifier.fillMaxWidth()) {
            Column(Modifier.weight(1f)) {
                Text(name, fontSize = 14.sp, color = p.text)
                Text(desc, fontSize = 12.sp, color = p.sub)
            }
            Switch(Store.lab(id), { on -> if (on && id == "beta") ask = id else { Store.setLab(id, on); if (id == "beta") scope.launch { Store.refresh(ctx, force = true) } } })
        }
    }
    if (ask != null) AlertDialog(onDismissRequest = { ask = null },
        title = { Text(t("🧪 베타(사전 릴리스) 받기", "🧪 Get betas (pre-releases)")) },
        text = { Text(t("사전 릴리스는 시험 중인 판이라 앱이 멈추거나 설정이 바뀔 수 있습니다. 켤까요?", "Pre-releases are test builds; apps may freeze or settings may change. Turn this on?")) },
        confirmButton = { TextButton(onClick = { Store.setLab("beta", true); ask = null; scope.launch { Store.refresh(ctx, force = true) } }) { Text(t("켜기", "Turn on")) } },
        dismissButton = { TextButton(onClick = { ask = null }) { Text(t("취소", "Cancel")) } })
}
