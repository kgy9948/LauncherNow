package com.namulabs.launchernow

import android.os.Bundle
import androidx.activity.ComponentActivity
import androidx.activity.SystemBarStyle
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.result.contract.ActivityResultContracts
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.asImageBitmap
import androidx.compose.ui.graphics.toArgb
import androidx.compose.ui.platform.LocalContext
import androidx.compose.foundation.text.selection.SelectionContainer
import androidx.compose.ui.text.font.FontFamily
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.lifecycleScope
import kotlinx.coroutines.launch

/** Now 앱 공통 '심플 라이트 · 심플 다크' (포인트 색만 LauncherNow 남색) */
class Pal(val dark: Boolean, val window: Color, val surface: Color, val border: Color, val text: Color, val sub: Color, val accent: Color, val good: Color, val warn: Color)
private fun c(rgb: Long) = Color(0xFF000000 or rgb)
internal val Light = Pal(false, c(0xF5F6FA), c(0xFFFFFF), c(0xE3E5EC), c(0x15171C), c(0x6A6F7E), c(0x147A52), c(0x2EA043), c(0xD68C00))
internal val Dark = Pal(true, c(0x111215), c(0x1B1C21), c(0x2E3038), c(0xECECF1), c(0x9A9CAA), c(0x1CAA72), c(0x46D17E), c(0xFFC14D))
internal val LocalPal = staticCompositionLocalOf { Dark }
internal val Shape = RoundedCornerShape(16.dp)
internal val Btn = RoundedCornerShape(11.dp)

class MainActivity : ComponentActivity() {
    private val installed = registerForActivityResult(ActivityResultContracts.StartActivityForResult()) { Updated.result(this, it.resultCode == RESULT_OK) }
    private val opener: (android.content.Intent) -> Unit = { installed.launch(it) }
    override fun onDestroy() { if (Store.installer === opener) Store.installer = null; super.onDestroy() }
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        Store.installer = opener; AfterUpdate.seen(this)
        enableEdgeToEdge()
        setContent {
            val dark = when (Store.theme) { "dark" -> true; "light" -> false; else -> isSystemInDarkTheme() }
            DisposableEffect(dark) {
                enableEdgeToEdge(statusBarStyle = SystemBarStyle.auto(android.graphics.Color.TRANSPARENT, android.graphics.Color.TRANSPARENT) { dark },
                    navigationBarStyle = SystemBarStyle.auto(0xE6FFFFFF.toInt(), 0x801B1B1B.toInt()) { dark })
                onDispose {}
            }
            val p = if (dark) Variant.cur.dark else Variant.cur.light
            CompositionLocalProvider(LocalPal provides p) {
                val scheme = if (dark) darkColorScheme(primary = p.accent, onPrimary = Color(0xFF101114), background = p.window, surface = p.window, onSurface = p.text, outline = p.border)
                             else lightColorScheme(primary = p.accent, background = p.window, surface = p.window, onSurface = p.text, outline = p.border)
                MaterialTheme(colorScheme = scheme) { Surface(Modifier.fillMaxSize(), color = p.window) { Variant.cur.Part(Slot.Root, null) { Screen(this) } } }
            }
        }
        Variant.cur.boot(this, savedInstanceState, when (Store.theme) { "dark" -> true; "light" -> false; else -> NowBoot.systemDark(this) })
        FreeDroidWarn.korean = { t("한", "en") == "한" }
        FreeDroidWarn.attach(this, savedInstanceState, { warnLook(this) }, ready = { Variant.cur.active && !Store.wizard && !NowBoot.showing })
    }
    override fun onNewIntent(intent: android.content.Intent) { super.onNewIntent(intent); FreeDroidWarn.newIntent(this, intent) }

    override fun onResume() {
        super.onResume()
        if (Variant.cur.active) sync()
    }

    /** 설치 · 지우기 화면에서 돌아오면 설치 상태를 다시 본다 */
    fun sync() {
        lifecycleScope.launch {
            if (Store.purging) Store.continuePurge(this@MainActivity)
            Store.refresh(this@MainActivity)
            if (Store.updateQueue.isNotEmpty()) Store.continueUpdateAll(this@MainActivity)
        }
    }
}

/** 켤 때 나오는 'Android 개발자 확인' 안내의 색 (설정 '안내 다시 보기'도 같이 씀) */
private fun warnLook(c: android.content.Context): FreeDroidWarn.Look {
    val dark = when (Store.theme) { "dark" -> true; "light" -> false; else -> NowBoot.systemDark(c) }
    val p = if (dark) Variant.cur.dark else Variant.cur.light
    return FreeDroidWarn.Look(p.surface.toArgb(), p.text.toArgb(), p.sub.toArgb(), p.border.toArgb(), p.accent.toArgb(), 16f)
}

@Composable
private fun Screen(act: MainActivity) {
    if (Store.wizard) { FirstRunWizard(); return }   // 첫 실행 · 설정 › '처음 설정 다시'
    val p = LocalPal.current
    val ctx = LocalContext.current
    val scope = rememberCoroutineScope()
    var tab by remember { mutableStateOf(0) }
    fun rank(a: AppItem): Int {
        val have = Store.installed[a.pkg] ?: return 2
        val r = Store.releases[a.id]
        return if (r?.version != null && newer(r.version, parseVersion(have))) 0 else 1
    }
    val byUse = Store.lab("sortByUse")   // 🧪 자주 여는 앱을 위로 (업데이트 있는 앱은 그대로 맨 위)
    val mobile = Store.apps.filter { it.mobile }.sortedWith(compareBy<AppItem> { rank(it) }.thenByDescending { if (byUse) Store.opens(it.pkg) else 0 })
    val updates = Store.updatable().size
    val pc = Store.apps.filter { it.group != "mobile" }
    LazyColumn(Modifier.fillMaxSize().systemBarsPadding(), contentPadding = PaddingValues(16.dp), verticalArrangement = Arrangement.spacedBy(12.dp)) {
        item {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Column(Modifier.weight(1f)) {
                    Text(Variant.cur.name, fontSize = 26.sp, fontWeight = FontWeight.Bold, color = p.text)
                    Text(t("Now 시리즈 · RawEye 를 한곳에서 설치 · 업데이트", "Install and update the Now series and RawEye in one place"), fontSize = 13.sp, color = p.sub)
                }
                if (Store.loading) CircularProgressIndicator(Modifier.size(22.dp), strokeWidth = 2.dp)
                else TextButton(onClick = { scope.launch { Store.refresh(ctx, force = true) } }) { Text(t("새로 고침", "Refresh")) }
                Variant.cur.Part(Slot.Header, null) {}
            }
        }
        item { Variant.cur.Part(Slot.Self, null) { SelfUpdate() } }
        if (Updated.list.isNotEmpty()) item { UpdatedCard() }
        Store.status?.let { s -> item { Card(p) { Text(s, color = p.warn, fontSize = 14.sp); TextButton(onClick = { Store.status = null }) { Text(t("닫기", "Dismiss")) } } } }
        item {
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                FilterChip(tab == 0, { tab = 0 }, label = { Text(t("폰 · 태블릿 앱", "Phone & tablet apps") + " ${mobile.size}" + if (updates > 0) t(" · 업데이트 $updates", " · $updates updates") else "") })
                FilterChip(tab == 1, { tab = 1 }, label = { Text(t("PC 앱", "PC apps") + " ${pc.size}") })
            }
        }
        if (tab == 0) {
            if (Variant.cur.appsPart) item { Variant.cur.Part(Slot.Apps, null) {} }
            if (updates > 1 || Store.updateQueue.isNotEmpty()) item {
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.CenterVertically) {
                    if (Store.updateQueue.isEmpty()) Button(onClick = { scope.launch { Store.startUpdateAll(ctx) } }, shape = Btn) { Text(t("모두 업데이트 ($updates)", "Update all ($updates)")) }
                    else {
                        Text(t("차례로 업데이트하는 중 · 남은 ${Store.updateQueue.size}개", "Updating one by one · ${Store.updateQueue.size} left"), fontSize = 13.sp, color = p.text, modifier = Modifier.weight(1f))
                        TextButton(onClick = { Store.stopUpdateAll() }) { Text(t("그만", "Stop")) }
                    }
                }
            }
            if (Store.overlaps.isNotEmpty()) item { Overlaps() }
            items(mobile, key = { it.id }) { MobileCard(it) }
            item { Text(t("앱은 GitHub 릴리스에서 직접 받습니다. 처음 설치할 때 'NowDock 에서 앱 설치 허용'을 한 번 켜야 합니다.", "Apps download straight from GitHub releases. The first install asks you to allow installs from NowDock."), fontSize = 12.sp, color = p.sub) }
        } else {
            items(pc, key = { it.id }) { a -> Variant.cur.Part(Slot.PcCard, a) { PcCard(a) } }
            item { Text(t("PC 앱은 PC 의 NowDock 으로 설치하세요. 여기서는 소개 페이지를 엽니다.", "Install PC apps with NowDock on the PC. Here you can open their pages."), fontSize = 12.sp, color = p.sub) }
        }
        item { Variant.cur.Part(Slot.Settings, null) { Settings() } }
    }
}

@Composable
internal fun Card(p: Pal, content: @Composable ColumnScope.() -> Unit) {
    Surface(Modifier.fillMaxWidth(), shape = Shape, color = p.surface, border = if (p.dark) null else BorderStroke(1.dp, p.border)) {
        Column(Modifier.padding(16.dp), verticalArrangement = Arrangement.spacedBy(6.dp)) { content() }
    }
}

@Composable
internal fun Icon(a: AppItem) {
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
        // 판 고르기 (예: PlayNow Duo · AllTimes · Compact — 판마다 다른 앱으로 설치됨, ✓ = 설치된 판)
        val ed = a.edition
        if (a.editions.size > 1) {
            Row(Modifier.horizontalScroll(rememberScrollState()), horizontalArrangement = Arrangement.spacedBy(6.dp)) {
                for (e in a.editions) FilterChip(e == ed, { Store.pickEdition(a, e.id) },
                    label = { Text(e.name.removePrefix(a.name.substringBefore(' ') + " ") + if (Store.installed[e.pkg] != null) " ✓" else "") })
            }
            if (ed != null && ed.description.isNotEmpty()) Text(ed.name + " · " + ed.description, fontSize = 12.sp, color = p.sub)
        }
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
        Variant.cur.Part(Slot.AppMore, a) {}
    }
    if (notes && rel != null) AlertDialog(onDismissRequest = { notes = false },
        title = { Text(a.name + " v" + rel.versionText) },
        text = { Text(notesPart(rel.notes).ifEmpty { t("(설명 없음)", "(no notes)") }, modifier = Modifier.heightIn(max = 420.dp).verticalScroll(rememberScrollState()), fontSize = 14.sp) },
        confirmButton = { TextButton(onClick = { notes = false }) { Text(t("닫기", "Close")) } })
}

/** 겹치는 앱: 여러 판이 깔린 앱과 새 앱으로 바뀐 옛 앱. 고른 것만 지움 (처음에는 아무것도 고르지 않음) */
@Composable
private fun Overlaps() {
    val p = LocalPal.current
    val ctx = LocalContext.current
    var open by remember { mutableStateOf(false) }
    val picks = remember { mutableStateListOf<String>() }
    val all = Store.overlaps
    Card(p) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            Column(Modifier.weight(1f)) {
                Text(t("겹치는 앱", "Overlapping apps"), fontWeight = FontWeight.Bold, color = p.text)
                Text(all.joinToString(" · ") { it.name }, fontSize = 13.sp, color = p.sub, maxLines = 2, overflow = TextOverflow.Ellipsis)
            }
            OutlinedButton(onClick = { picks.clear(); open = true }, enabled = !Store.purging, shape = Btn) { Text(t("골라서 지우기…", "Choose to remove…")) }
        }
    }
    if (open) AlertDialog(onDismissRequest = { open = false }, title = { Text(t("겹치는 앱", "Overlapping apps")) },
        text = {
            Column(Modifier.heightIn(max = 460.dp).verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(6.dp)) {
                for (g in all) {
                    val old = g.items.all { it.old }
                    Text(g.name, fontWeight = FontWeight.Bold, color = p.text)
                    Text(if (old) t("이 앱으로 합쳐진 옛 앱이 남아 있습니다.", "Older apps that this one replaced are still installed.") else t("여러 판이 함께 설치되어 있습니다. 판마다 데이터가 따로입니다.", "Several editions are installed. Each keeps its own data."), fontSize = 13.sp, color = p.sub)
                    for (i in g.items) Row(Modifier.fillMaxWidth().clickable(role = androidx.compose.ui.semantics.Role.Checkbox) { if (!picks.remove(i.pkg)) picks.add(i.pkg) }, verticalAlignment = Alignment.CenterVertically) {
                        Checkbox(i.pkg in picks, { if (!picks.remove(i.pkg)) picks.add(i.pkg) })
                        Text(i.name + "  v" + i.version + if (i.old && !old) t(" · 옛 앱", " · older app") else "", color = p.text, fontSize = 14.sp)
                    }
                }
                Text(t("지우면 그 앱의 설정과 데이터도 함께 지워지고 되돌릴 수 없습니다.", "Removing an app also deletes its settings and data. This can't be undone."), fontSize = 13.sp, color = p.warn)
            }
        },
        confirmButton = { TextButton(onClick = { val l = picks.toList(); open = false; Store.work.launch { Store.remove(ctx, l) } }, enabled = picks.isNotEmpty(), colors = ButtonDefaults.textButtonColors(contentColor = Color(0xFFE5484D))) { Text(if (picks.isEmpty()) t("지우기", "Remove") else t("${picks.size}개 지우기", "Remove ${picks.size}")) } },
        dismissButton = { TextButton(onClick = { open = false }) { Text(t("닫기", "Close")) } })
}

/** 한국어 + '---' + 영어 로 쓴 릴리스 노트에서 폰 언어 부분만 (### · ** 걷어냄) */
internal fun notesPart(body: String): String {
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
        Text(t("NowDock 새 버전 ", "NowDock update ") + "v${rel.versionText}", fontWeight = FontWeight.Bold, color = p.text)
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
    Text(t("NowDock 업데이트", "NowDock updates"), fontWeight = FontWeight.Bold, color = p.text)
    val line = when {
        Store.loading -> t("확인하는 중…", "Checking…")
        !upd && Store.checkErrors[Store.SELF] != null -> t("확인하지 못했습니다: ", "Couldn't check: ") + Store.checkErrors[Store.SELF]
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
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            listOf("system" to t("폰 언어", "Phone language"), "ko" to "한국어", "en" to "English").forEach { (k, l) ->
                FilterChip(Store.lang == k, { Store.saveLang(k) }, label = { Text(l) })
            }
        }
        var boot by androidx.compose.runtime.remember { androidx.compose.runtime.mutableStateOf(NowBoot.wanted(ctx)) }
        Row(verticalAlignment = Alignment.CenterVertically) { Text(t("앱을 켤 때 부팅 애니메이션 보기", "Play the startup animation when the app opens"), Modifier.weight(1f), color = p.text); Toggle(boot, { boot = it; NowBoot.setWanted(ctx, it) }) }
        OutlinedButton(onClick = { Store.wizard = true }, shape = Btn) { Text(t("처음 설정 다시…", "Run first-run setup again…")) }
        SelfVersion()
        AfterUpdateSettings()
        PurgeAll()
        Labs()
        Text(t("문의 · 후원", "Contact & support"), fontWeight = FontWeight.Bold, color = p.text)
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            OutlinedButton(onClick = { Store.openUrl(ctx, "mailto:kgy9948@naver.com?subject=" + android.net.Uri.encode("[NowDock Android]")) }, shape = Btn) { Text(t("이메일", "Email")) }
            OutlinedButton(onClick = { Store.openUrl(ctx, "https://x.com/daenamu_Labs") }, shape = Btn) { Text("X") }
            OutlinedButton(onClick = { Store.openUrl(ctx, "https://kgy9948.github.io/#support") }, shape = Btn) { Text(t("후원", "Support")) }
        }
        Text(t("Android 개발자 확인 안내", "Android developer verification notice"), fontWeight = FontWeight.Bold, color = p.text)
        OutlinedButton(onClick = { FreeDroidWarn.again(ctx) { warnLook(ctx) } }, shape = Btn) { Text(t("안내 다시 보기", "Show the notice again")) }
        Text(t("이 안내의 문장과 링크: ", "Text and links of this notice: ") + "FreeDroidWarn, woheller69, Apache License 2.0", fontSize = 12.sp, color = p.sub)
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
                        Text(t("NowDock 도 맨 마지막에 지우기", "Remove NowDock too, last"))
                    }
                }
            },
            confirmButton = { TextButton(onClick = { ask = false; scope.launch { Store.startPurge(ctx, self) } }, enabled = list.isNotEmpty() || self,
                colors = ButtonDefaults.textButtonColors(contentColor = Color(0xFFE5484D))) { Text(t("지우기", "Remove")) } },
            dismissButton = { TextButton(onClick = { ask = false }) { Text(t("취소", "Cancel")) } })
    }
}

/** 스위치: 꺼져 있을 때도 손잡이와 테두리가 배경에서 뚜렷이 보이게 */
@Composable
internal fun Toggle(on: Boolean, change: (Boolean) -> Unit) {
    val p = LocalPal.current
    Switch(on, change, colors = SwitchDefaults.colors(uncheckedThumbColor = p.sub, uncheckedBorderColor = p.sub, uncheckedTrackColor = p.surface))
}

/** 실험실의 켜기/끄기 기능 (아이디, 이름, 설명) — 설정 · 처음 설정 마법사가 같이 씀 */
internal fun labItems() = listOf(
        Triple("beta", t("🧪 베타(사전 릴리스) 받기", "🧪 Get betas (pre-releases)"), t("새 버전 확인 · 업데이트에 사전 릴리스도 넣습니다. 버그가 있을 수 있습니다.", "Includes pre-releases in update checks. They may have bugs.")),
        Triple("wifiOnly", t("🧪 Wi‑Fi 에서만 받기", "🧪 Download on Wi‑Fi only"), t("모바일 데이터 · 핫스팟처럼 요금이 드는 연결에서는 앱을 받지 않습니다.", "Doesn't download apps on metered connections such as mobile data or hotspots.")),
        Triple("compact", t("🧪 촘촘한 목록", "🧪 Compact list"), t("앱 카드에서 설명을 숨겨 한 화면에 더 많이 보여 줍니다.", "Hides descriptions on app cards to fit more on screen.")),
        Triple("sortByUse", t("🧪 자주 여는 앱을 위로", "🧪 Most-opened apps first"), t("NowDock 에서 '열기'를 많이 누른 앱을 목록 위쪽에 둡니다 (업데이트가 있는 앱은 그대로 맨 위).", "Puts the apps you open most from NowDock higher in the list (apps with updates stay on top).")),
        Triple("shortcuts", t("🧪 아이콘 바로 가기", "🧪 Icon shortcuts"), t("NowDock 아이콘을 길게 누르면 자주 여는 Now 앱 4개를 바로 열 수 있습니다.", "Long-press the NowDock icon to open your 4 most-used Now apps directly.")),
).filter { it.first !in Variant.cur.hiddenLabs }

/** 설정 안: 🧪 실험실 (기본 꺼짐) */
@Composable
internal fun Labs() {
    val p = LocalPal.current
    val ctx = LocalContext.current
    val scope = rememberCoroutineScope()
    var ask by remember { mutableStateOf<String?>(null) }
    var warn by remember { mutableStateOf<Tune.Tweak?>(null) }
    var revert by remember { mutableStateOf(false) }
    var tick by remember { mutableStateOf(0) }
    Text(t("실험실", "Labs"), fontWeight = FontWeight.Bold, color = p.text)
    Text(t("실험 기능은 불안정하거나 예고 없이 바뀌거나 빠질 수 있습니다. 문제가 생기면 끄세요.", "Experimental features can be unstable and may change or disappear without notice. Turn them off if something goes wrong."), fontSize = 13.sp, color = p.warn)
    val items = labItems()
    for ((id, name, desc) in items) {
        Row(verticalAlignment = Alignment.CenterVertically, modifier = Modifier.fillMaxWidth()) {
            Column(Modifier.weight(1f)) {
                Text(name, fontSize = 14.sp, color = p.text)
                Text(desc, fontSize = 12.sp, color = p.sub)
            }
            Toggle(Store.lab(id), { on ->
                if (on && id == "beta") ask = id
                else {
                    Store.setLab(id, on)
                    if (id == "beta") scope.launch { Store.refresh(ctx, force = true) }
                    if (id == "shortcuts") Store.updateShortcuts(ctx)
                }
            })
        }
    }
    // 시스템 튜닝: 켤 때 경고(바꾸는 값 · 문제 · 되돌리는 법 · 권한) → 원래 값 백업 → 바꾸기. 끄면 정확히 복원
    for (tw in Tune.all) {
        Row(verticalAlignment = Alignment.CenterVertically, modifier = Modifier.fillMaxWidth()) {
            Column(Modifier.weight(1f)) {
                Text(tw.name, fontSize = 14.sp, color = p.text)
                Text(tw.desc, fontSize = 12.sp, color = p.sub)
            }
            Toggle(Store.lab(tw.id), { on ->
                if (on) { tick++; warn = tw }
                else Tune.disable(ctx, tw)?.let { e ->
                    Store.status = tw.name + ": " + e + "\n" + t("PC 에서 되돌리기:", "Undo from a PC:") + "\n" + Tune.manualRestore(ctx, tw)
                    android.widget.Toast.makeText(ctx, e, android.widget.Toast.LENGTH_LONG).show()
                }
            })
        }
    }
    Text(t("⚠ 표시는 Android 시스템 설정을 바꾸는 기능입니다. 켜기 전 값을 저장해 두었다가 끄거나 '모두 되돌리기' · 'NowDock 도 지우기' 때 정확히 되돌립니다. NowDock 을 그냥 지우면 되돌릴 수 없으니 먼저 끄세요.",
        "⚠ marks features that change Android system settings. The previous values are saved and put back exactly when you turn them off, press 'Revert all' or use 'Remove NowDock too'. Uninstalling NowDock another way can't undo them, so turn them off first."), fontSize = 12.sp, color = p.sub)
    OutlinedButton(onClick = { revert = true }, shape = Btn) { Text(t("모두 되돌리기", "Revert all")) }

    if (ask != null) AlertDialog(onDismissRequest = { ask = null },
        title = { Text(t("🧪 베타(사전 릴리스) 받기", "🧪 Get betas (pre-releases)")) },
        text = { Text(t("사전 릴리스는 시험 중인 판이라 앱이 멈추거나 설정이 바뀔 수 있습니다. 켤까요?", "Pre-releases are test builds; apps may freeze or settings may change. Turn this on?")) },
        confirmButton = { TextButton(onClick = { Store.setLab("beta", true); ask = null; scope.launch { Store.refresh(ctx, force = true) } }) { Text(t("켜기", "Turn on")) } },
        dismissButton = { TextButton(onClick = { ask = null }) { Text(t("취소", "Cancel")) } })

    warn?.let { tw ->
        val can = remember(tick) { Tune.canWrite(ctx) }
        val mono = Modifier.fillMaxWidth()
        AlertDialog(onDismissRequest = { warn = null },
            title = { Text(tw.name) },
            text = {
                Column(Modifier.heightIn(max = 480.dp).verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(6.dp)) {
                    Text(t("이 기능은 Android 시스템 설정을 바꿉니다.", "This feature changes Android system settings."), color = p.warn, fontWeight = FontWeight.Bold)
                    Text(t("바꾸는 값 (지금 → 바꿀 값)", "What changes (now → new)"), fontWeight = FontWeight.Bold)
                    Text(tw.values.joinToString("\n") { (k, v) -> "Settings.Global $k: ${Tune.show(Tune.current(ctx, k))} → $v" }, fontSize = 12.sp, fontFamily = FontFamily.Monospace, modifier = mono)
                    Text(t("생길 수 있는 문제", "Possible problems"), fontWeight = FontWeight.Bold)
                    Text(tw.risk, fontSize = 14.sp)
                    Text(t("되돌리는 법", "How to undo"), fontWeight = FontWeight.Bold)
                    Text(t("끄거나 설정 › 실험실 › '모두 되돌리기'를 누르면 지금 값(켜기 전에 저장해 둠)으로 정확히 되돌립니다. NowDock 을 지우기 전에 꼭 끄세요. ", "Turn it off or press Settings › Labs › 'Revert all' to put back exactly the current values (saved before turning on). Turn it off before removing NowDock. ") + tw.undo, fontSize = 14.sp)
                    Text(t("PC 에서 되돌리는 명령 (USB 디버깅):", "Undo from a PC (USB debugging):"), fontSize = 13.sp)
                    SelectionContainer { Text(Tune.manualRestore(ctx, tw), fontSize = 12.sp, fontFamily = FontFamily.Monospace) }
                    if (!can) {
                        Text(t("이 기능에는 'WRITE_SECURE_SETTINGS' 권한이 필요합니다. 일반 앱은 스스로 받을 수 없어, 개발자 옵션 › USB 디버깅을 켜고 PC 에 연결한 뒤 아래 명령을 한 번 실행하세요 (NowDock 을 지우면 권한도 없어집니다).",
                            "This needs the 'WRITE_SECURE_SETTINGS' permission, which apps can't get on their own. Turn on Developer options › USB debugging, connect to a PC and run this once (removing NowDock removes the permission too)."), color = p.warn, fontSize = 13.sp)
                        SelectionContainer { Text(Tune.grantCmd(ctx), fontSize = 12.sp, fontFamily = FontFamily.Monospace) }
                        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                            TextButton(onClick = {
                                ctx.getSystemService(android.content.ClipboardManager::class.java)?.setPrimaryClip(android.content.ClipData.newPlainText("adb", Tune.grantCmd(ctx)))
                                android.widget.Toast.makeText(ctx, t("명령을 복사했습니다", "Command copied"), android.widget.Toast.LENGTH_SHORT).show()
                            }) { Text(t("명령 복사", "Copy command")) }
                            TextButton(onClick = { tick++ }) { Text(t("권한 다시 확인", "Check again")) }
                        }
                    }
                }
            },
            confirmButton = {
                TextButton(onClick = {
                    warn = null
                    Tune.enable(ctx, tw)?.let { e -> Store.status = tw.name + ": " + e; android.widget.Toast.makeText(ctx, e, android.widget.Toast.LENGTH_LONG).show() }
                }, enabled = can, colors = ButtonDefaults.textButtonColors(contentColor = Color(0xFFE5484D))) { Text(t("이해했고 켭니다", "I understand, turn on")) }
            },
            dismissButton = { TextButton(onClick = { warn = null }) { Text(t("취소", "Cancel")) } })
    }

    if (revert) AlertDialog(onDismissRequest = { revert = false },
        title = { Text(t("모두 되돌리기", "Revert all")) },
        text = { Text(t("모든 실험 기능을 끄고, 실험실이 바꾼 시스템 값을 바꾸기 전 값으로 되돌립니다. 계속할까요?", "Turns off every Labs feature and puts the system values Labs changed back to what they were. Continue?")) },
        confirmButton = {
            TextButton(onClick = {
                revert = false
                val errs = Tune.revertAll(ctx)
                if (errs.isNotEmpty()) Store.status = errs.joinToString("\n")
                android.widget.Toast.makeText(ctx, if (errs.isEmpty()) t("실험 기능을 모두 끄고 시스템 값을 원래대로 되돌렸습니다.", "All Labs features are off and system values are back to how they were.") else errs.joinToString("\n"), android.widget.Toast.LENGTH_LONG).show()
                scope.launch { Store.refresh(ctx, force = true) }
            }) { Text(t("모두 되돌리기", "Revert all")) }
        },
        dismissButton = { TextButton(onClick = { revert = false }) { Text(t("취소", "Cancel")) } })
}
