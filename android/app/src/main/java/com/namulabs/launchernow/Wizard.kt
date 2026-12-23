package com.namulabs.launchernow

import android.content.Intent
import android.net.Uri
import android.os.Build
import android.provider.Settings
import androidx.activity.compose.BackHandler
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.*
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.RoundedCornerShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.LifecycleEventObserver
import kotlinx.coroutines.launch

/**
 * 1.4.0: 처음 설정 마법사 — 처음 켤 때 한 번 (설정 › '처음 설정 다시…' 로 언제든 다시).
 * ① 모양 → ② 앱 설치 허용 → ③ Now 앱 고르기 → ④ 실험실 → ⑤ 준비 끝.
 * '다음'을 눌러야 그 단계의 값이 저장되고 '건너뛰기'는 그대로 둔다 (아무것도 안 고르면 동작이 예전과 같음).
 * 실험실 단계는 설정과 같은 화면(켜는 즉시 적용, 시스템 기능은 원래의 경고 창)을 그대로 쓴다.
 */
private const val STEPS = 5

@Composable
fun FirstRunWizard() {
    val p = LocalPal.current
    val ctx = LocalContext.current
    var step by rememberSaveable { mutableIntStateOf(0) }
    LaunchedEffect(Unit) { Store.markFirstRunSeen() }   // 중간에 닫아도 '본 것'

    // 단계별로 고르는 값 (다음을 눌러야 저장)
    var theme by rememberSaveable { mutableStateOf(Store.theme) }
    var lang by rememberSaveable { mutableStateOf(Store.lang) }
    val picks = remember { mutableStateListOf<String>().apply { addAll(Store.wizardPicks) } }
    var tick by remember { mutableIntStateOf(0) }   // 설정 화면에서 돌아오면 권한 다시 확인

    val owner = androidx.compose.ui.platform.LocalLifecycleOwner.current
    DisposableEffect(owner) {
        val o = LifecycleEventObserver { _, e -> if (e == Lifecycle.Event.ON_RESUME) tick++ }
        owner.lifecycle.addObserver(o)
        onDispose { owner.lifecycle.removeObserver(o) }
    }

    fun finish() {
        Store.wizard = false
        val ids = Store.wizardPicks.toList()
        Store.wizardPicks = emptyList()
        if (ids.isNotEmpty()) Store.work.launch {   // 마법사 화면은 바로 닫히므로 화면의 scope 를 쓰면 끊김
            // 고른 앱을 '모두 업데이트'와 같은 차례 설치로 (앱마다 Android 설치 화면)
            if (Store.releases.isEmpty()) Store.refresh(ctx)
            val ok = ids.filter { id -> Store.releases[id]?.apkUrl != null && Store.apps.firstOrNull { it.id == id }?.pkg?.let { Store.installed[it] } == null }
            val none = ids.filter { id -> Store.releases[id]?.apkUrl == null }.mapNotNull { id -> Store.apps.firstOrNull { it.id == id }?.name }
            if (none.isNotEmpty()) Store.status = t("받을 수 있는 릴리스가 없어 건너뛰었습니다: ", "Skipped (no release to download): ") + none.joinToString(", ")
            Store.updateQueue.clear(); Store.updateQueue.addAll(ok)
            Store.continueUpdateAll(ctx)
        }
    }
    fun next() {
        when (step) {
            0 -> { if (theme != Store.theme) Store.saveTheme(theme); if (lang != Store.lang) Store.saveLang(lang) }
            2 -> Store.wizardPicks = picks.toList()
        }
        if (step >= STEPS - 1) finish() else step++
    }
    BackHandler { if (step > 0) step-- else Store.wizard = false }

    val titles = listOf(t("모양", "Look"), t("앱 설치 허용", "Allow installs"), t("Now 앱 고르기", "Pick Now apps"), t("실험실", "Labs"), t("준비 끝", "All set"))
    val descs = listOf(
        t("테마와 언어를 고릅니다. 기본은 폰 설정을 따릅니다.", "Choose the theme and language. By default they follow the phone."),
        t("LauncherNow 가 받은 Now 앱의 설치 화면을 열려면 Android 의 '이 출처의 앱 설치 허용'이 한 번 필요합니다.", "To open the install screen for Now apps it downloads, LauncherNow needs Android's 'Allow from this source' once."),
        t("처음 쓸 Now 앱을 골라 두면 마치고 나서 차례로 설치 화면을 엽니다. 아무것도 고르지 않아도 됩니다.", "Pick the Now apps you want and their install screens open one by one when you finish. You don't have to pick any."),
        t("먼저 써 보는 실험 기능입니다. 모두 기본 꺼짐이고, 켜고 끄는 즉시 적용됩니다.", "Experimental features to try early. All are off by default and take effect as soon as you switch them."),
        t("고른 내용입니다. 설정에서 언제든 바꿀 수 있습니다.", "Here's what you chose. You can change any of it in Settings."),
    )

    Column(Modifier.fillMaxSize().systemBarsPadding().padding(horizontal = 20.dp, vertical = 16.dp)) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            Text(t("${step + 1} / $STEPS 단계", "Step ${step + 1} of $STEPS"), color = p.accent, fontWeight = FontWeight.Bold, fontSize = 14.sp, modifier = Modifier.weight(1f))
            if (step < STEPS - 1) TextButton(onClick = { Store.wizard = false }) { Text(t("모두 건너뛰기", "Skip all")) }
        }
        Row(Modifier.padding(top = 4.dp, bottom = 14.dp), horizontalArrangement = Arrangement.spacedBy(6.dp)) {
            for (i in 0 until STEPS) Box(Modifier.width(36.dp).height(6.dp).clip(RoundedCornerShape(3.dp)).background(if (i <= step) p.accent else p.border))
        }
        Text(titles[step], fontSize = 26.sp, fontWeight = FontWeight.Bold, color = p.text)
        Text(descs[step], fontSize = 14.sp, color = p.sub, modifier = Modifier.padding(top = 4.dp, bottom = 12.dp))
        Column(Modifier.weight(1f).verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(10.dp)) {
            when (step) {
                0 -> {
                    Text(t("테마", "Theme"), fontWeight = FontWeight.Bold, color = p.text)
                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        listOf("system" to t("시스템 따라가기", "System"), "light" to t("심플 라이트", "Simple light"), "dark" to t("심플 다크", "Simple dark")).forEach { (k, l) ->
                            FilterChip(theme == k, { theme = k }, label = { Text(l) })
                        }
                    }
                    Text(t("언어", "Language"), fontWeight = FontWeight.Bold, color = p.text)
                    Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                        listOf("system" to t("폰 언어", "Phone language"), "ko" to "한국어", "en" to "English").forEach { (k, l) ->
                            FilterChip(lang == k, { lang = k }, label = { Text(l) })
                        }
                    }
                    Text(t("바꾸면 '다음'을 누를 때 바로 적용됩니다.", "Changes apply when you tap 'Next'."), fontSize = 12.sp, color = p.sub)
                }
                1 -> {
                    val can = remember(tick) { Build.VERSION.SDK_INT < 26 || ctx.packageManager.canRequestPackageInstalls() }
                    Card(p) {
                        Text(if (can) t("✓ 허용되어 있습니다", "✓ Allowed") else t("아직 허용하지 않았습니다", "Not allowed yet"), color = if (can) p.good else p.warn, fontWeight = FontWeight.Bold)
                        Text(t("허용해도 앱이 저절로 설치되지는 않습니다. 설치할 때마다 Android 설치 화면에서 직접 '설치'를 누릅니다. 나중에 처음 설치할 때 허용해도 됩니다.",
                            "Allowing this never installs anything by itself — you still tap 'Install' on Android's screen each time. You can also allow it later, on your first install."), fontSize = 13.sp, color = p.sub)
                        if (!can) Button(onClick = {
                            runCatching { ctx.startActivity(Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES, Uri.parse("package:" + ctx.packageName))) }
                        }, shape = Btn) { Text(t("설정 열기", "Open settings")) }
                    }
                }
                2 -> {
                    val cands = Store.apps.filter { it.mobile && Store.installed[it.pkg] == null }
                    val have = Store.apps.filter { it.mobile && Store.installed[it.pkg] != null }.map { it.name }
                    if (cands.isEmpty()) Text(t("설치할 수 있는 Now 앱이 모두 설치되어 있습니다.", "Every Now app you can install is already installed."), color = p.sub)
                    for (a in cands) {
                        val on = a.id in picks
                        Card(p) {
                            Row(Modifier.fillMaxWidth().clickable { if (on) picks.remove(a.id) else picks.add(a.id) }, verticalAlignment = Alignment.CenterVertically) {
                                Checkbox(on, { if (it) picks.add(a.id) else picks.remove(a.id) })
                                Column(Modifier.weight(1f)) {
                                    Text(a.name + (Store.releases[a.id]?.version?.let { "  v" + Store.releases[a.id]!!.versionText } ?: ""), fontWeight = FontWeight.Bold, color = p.text)
                                    Text(a.description, fontSize = 13.sp, color = p.sub, maxLines = 2, overflow = TextOverflow.Ellipsis)
                                }
                            }
                        }
                    }
                    if (have.isNotEmpty()) Text(t("이미 설치됨: ", "Already installed: ") + have.joinToString(", "), fontSize = 12.sp, color = p.sub)
                    Text(t("PC 앱은 PC 의 LauncherNow 로 설치하세요.", "Install PC apps with LauncherNow on the PC."), fontSize = 12.sp, color = p.sub)
                }
                3 -> Card(p) { Labs() }
                else -> {
                    val themeName = mapOf("system" to t("시스템 따라가기", "System"), "light" to t("심플 라이트", "Simple light"), "dark" to t("심플 다크", "Simple dark"))[Store.theme] ?: Store.theme
                    val langName = mapOf("system" to t("폰 언어", "Phone language"), "ko" to "한국어", "en" to "English")[Store.lang] ?: Store.lang
                    val can = remember(tick) { Build.VERSION.SDK_INT < 26 || ctx.packageManager.canRequestPackageInstalls() }
                    val apps = Store.wizardPicks.mapNotNull { id -> Store.apps.firstOrNull { it.id == id }?.name }
                    val labs = labItems().filter { Store.lab(it.first) }.map { it.second } + Tune.all.filter { Store.lab(it.id) }.map { it.name }
                    Card(p) {
                        for ((k, v) in listOf(
                            t("테마", "Theme") to themeName,
                            t("언어", "Language") to langName,
                            t("앱 설치 허용", "Allow installs") to (if (can) t("허용됨", "Allowed") else t("아직 안 함", "Not yet")),
                            t("설치할 앱", "Apps to install") to (if (apps.isEmpty()) t("없음", "None") else apps.joinToString(", ")),
                            t("켠 실험 기능", "Labs turned on") to (if (labs.isEmpty()) t("없음", "None") else labs.joinToString(", ")),
                        )) Row {
                            Text(k, fontSize = 14.sp, color = p.sub, modifier = Modifier.width(120.dp))
                            Text(v, fontSize = 14.sp, color = p.text)
                        }
                    }
                    Text(if (apps.isNotEmpty()) t("'시작하기'를 누르면 고른 앱의 설치 화면을 차례로 엽니다.", "'Get started' opens the install screen for each app you picked.") else t("'시작하기'를 누르면 LauncherNow 를 엽니다.", "'Get started' opens LauncherNow."), fontSize = 13.sp, color = p.sub)
                    Text(t("이 마법사는 설정 › '처음 설정 다시…'로 언제든 다시 열 수 있습니다.", "You can open this wizard again any time with Settings › 'Run first-run setup again…'."), fontSize = 13.sp, color = p.sub)
                }
            }
        }
        Row(Modifier.fillMaxWidth().padding(top = 12.dp), verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(6.dp)) {
            Spacer(Modifier.weight(1f))
            if (step > 0) OutlinedButton(onClick = { step-- }, shape = Btn) { Text(t("이전", "Back")) }
            if (step < STEPS - 1) TextButton(onClick = { step++ }) { Text(t("건너뛰기", "Skip")) }
            Button(onClick = { next() }, shape = Btn) { Text(if (step == STEPS - 1) t("시작하기", "Get started") else t("다음", "Next")) }
        }
    }
}
