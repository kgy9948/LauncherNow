// 업데이트한 뒤 앱 실행: 앱 하나를 업데이트했으면 바로 열고, 런처가 앞에 없으면 알림의 '열기', 여러 앱이면 '열기' 목록 하나.
// (LauncherNow 자신은 AfterUpdate.kt)
package com.namulabs.launchernow

import android.app.Activity
import android.app.Application
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.content.IntentFilter
import android.content.pm.PackageManager
import android.os.Build
import android.os.Bundle
import android.os.Handler
import android.os.Looper
import androidx.compose.foundation.layout.*
import androidx.compose.material3.*
import androidx.compose.runtime.*
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.text.font.FontWeight
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.compose.ui.unit.sp
import androidx.core.app.NotificationCompat
import androidx.core.content.ContextCompat

object Updated {
    private const val NOTE = 7302
    /** 방금 업데이트해 '열기'로 권할 앱 (패키지 → 이름) */
    val list = mutableStateListOf<Pair<String, String>>()
    private var state by mutableStateOf<Boolean?>(null)
    val on get() = state ?: Store.prefs.getBoolean("run.after", true)
    fun saveOn(v: Boolean) { state = v; Store.prefs.edit().putBoolean("run.after", v).apply(); if (!v) list.clear() }
    /** 런처의 화면이 앞에 있음 */
    @Volatile var front = false; private set
    private val main = Handler(Looper.getMainLooper())

    fun init(app: Application) {
        app.registerActivityLifecycleCallbacks(object : Application.ActivityLifecycleCallbacks {
            override fun onActivityCreated(a: Activity, s: Bundle?) {}
            override fun onActivityStarted(a: Activity) {}
            override fun onActivityResumed(a: Activity) { if (a is MainActivity) { front = true; app.getSystemService(NotificationManager::class.java)?.cancel(NOTE) } }
            override fun onActivityPaused(a: Activity) { if (a is MainActivity) front = false }
            override fun onActivityStopped(a: Activity) {}
            override fun onActivitySaveInstanceState(a: Activity, s: Bundle) {}
            override fun onActivityDestroyed(a: Activity) {}
        })
        // 설치 화면이 결과를 돌려주지 않거나 사용자가 런처를 떠났을 때: 새 판이 깔린 것을 보고 알림으로
        ContextCompat.registerReceiver(app, object : BroadcastReceiver() {
            override fun onReceive(c: Context, i: Intent) { val pkg = i.data?.schemeSpecificPart ?: return; main.postDelayed({ if (waiting()?.pkg == pkg) finish(app, false) }, 2500) }
        }, IntentFilter(Intent.ACTION_PACKAGE_REPLACED).apply { addDataScheme("package") }, ContextCompat.RECEIVER_EXPORTED)
    }

    // ── Android 설치 화면에 넘긴 앱 하나 (런처가 꺼졌다 켜져도 이어지게 적어 둠) ──
    private class Wait(val pkg: String, val at: Long, val many: Boolean)
    private fun waiting(): Wait? = Store.prefs.getString("run.wait", null)?.split('|')?.takeIf { it.size == 3 }?.let { Wait(it[0], it[1].toLongOrNull() ?: 0, it[2] == "1") }
    private fun updatedAt(c: Context, pkg: String): Long? = runCatching { c.packageManager.getPackageInfo(pkg, 0).lastUpdateTime }.getOrNull()
    /** 설치 화면을 열기 바로 전. 새로 설치하는 앱은 기다리지 않음 (업데이트만) */
    fun expect(c: Context, pkg: String?, many: Boolean) {
        val at = if (pkg == null || pkg == c.packageName) null else updatedAt(c, pkg)
        Store.prefs.edit().apply { if (at == null) remove("run.wait") else putString("run.wait", "$pkg|$at|${if (many) 1 else 0}") }.apply()
        if (pkg == c.packageName) AfterUpdate.mark(c)
    }
    /** 설치 화면이 끝남 (ok = 설치했다고 함). 취소 · 실패면 아무것도 열지 않음 */
    fun result(c: Context, ok: Boolean) { if (ok) finish(c, true) else main.postDelayed({ if (front) Store.prefs.edit().remove("run.wait").apply() }, 3000) }
    private fun finish(c: Context, back: Boolean) {
        val w = waiting() ?: return; val now = updatedAt(c, w.pkg) ?: return; if (now <= w.at) return
        Store.prefs.edit().remove("run.wait").apply()
        done(c, listOf(w.pkg), w.many, back && System.currentTimeMillis() - now < 30_000)   // 한참 뒤에 돌아왔으면 갑자기 열지 않음
    }

    /** 업데이트가 끝난 앱들. many = 여러 앱을 함께 업데이트하는 중, here = 런처가 앞에 있음 */
    fun done(c: Context, pkgs: List<String>, many: Boolean, here: Boolean = front) {
        if (!on) return
        val l = pkgs.filter { it != c.packageName && c.packageManager.getLaunchIntentForPackage(it) != null }.map { it to Store.appName(c, it) }; if (l.isEmpty()) return
        if (!many && l.size == 1 && here) { Store.open(c, l[0].first); return }
        for (x in l) { list.removeAll { it.first == x.first }; list.add(x) }
        if (!here && !front && note(c) && list.size == 1) list.clear()   // 하나면 알림이 바로 그 앱을 엶
    }
    fun open(c: Context, pkg: String) { list.removeAll { it.first == pkg }; Store.open(c, pkg) }

    /** 알림을 띄웠으면 true (허용되지 않았으면 목록으로만) */
    private fun note(c: Context): Boolean {
        val n = c.getSystemService(NotificationManager::class.java) ?: return false; if (!n.areNotificationsEnabled()) return false; val l = list.toList(); val one = l.singleOrNull()
        n.createNotificationChannel(NotificationChannel("updated", t("앱 업데이트 결과", "Finished app updates"), NotificationManager.IMPORTANCE_DEFAULT).apply { setSound(null, null) })
        val to = (if (one != null) c.packageManager.getLaunchIntentForPackage(one.first) else null) ?: Intent(c, MainActivity::class.java).addFlags(Intent.FLAG_ACTIVITY_SINGLE_TOP)
        val go = PendingIntent.getActivity(c, NOTE, to.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK), PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT)
        val title = if (one != null) t("${one.second} 업데이트했습니다", "${one.second} is updated") else t("앱 ${l.size}개를 업데이트했습니다", "${l.size} apps are updated")
        return runCatching { n.notify(NOTE, NotificationCompat.Builder(c, "updated").setSmallIcon(android.R.drawable.stat_sys_download_done).setContentTitle(title).setContentText(if (one != null) t("눌러서 열기", "Tap to open") else l.joinToString(", ") { it.second }).setContentIntent(go).addAction(0, t("열기", "Open"), go).setAutoCancel(true).build()) }.isSuccess
    }
    /** 알림 허용을 한 번만 물음 (업데이트를 시작할 때. 거절해도 업데이트는 그대로) */
    fun ask(a: Activity) {
        if (Build.VERSION.SDK_INT < 33 || !on || Store.prefs.getBoolean("run.asked", false) || a.checkSelfPermission(android.Manifest.permission.POST_NOTIFICATIONS) == PackageManager.PERMISSION_GRANTED) return
        Store.prefs.edit().putBoolean("run.asked", true).apply(); runCatching { a.requestPermissions(arrayOf(android.Manifest.permission.POST_NOTIFICATIONS), 73) }
    }
}

/** 업데이트한 앱의 '열기' 목록 */
@Composable
internal fun UpdatedCard() {
    val p = LocalPal.current; val ctx = androidx.compose.ui.platform.LocalContext.current
    Card(p) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            Text(t("업데이트했습니다", "Updated"), Modifier.weight(1f), fontWeight = FontWeight.Bold, color = p.text)
            TextButton(onClick = { Updated.list.clear() }) { Text(t("닫기", "Dismiss")) }
        }
        for ((pkg, name) in Updated.list.toList()) Row(verticalAlignment = Alignment.CenterVertically) {
            Text(name, Modifier.weight(1f), color = p.text, fontSize = 15.sp, maxLines = 1, overflow = TextOverflow.Ellipsis)
            Button(onClick = { Updated.open(ctx, pkg) }, shape = Btn) { Text(t("열기", "Open")) }
        }
    }
}

/** 설정 안: 업데이트한 뒤 */
@Composable
internal fun AfterUpdateSettings() {
    val p = LocalPal.current; val ctx = androidx.compose.ui.platform.LocalContext.current
    Text(t("업데이트한 뒤", "After updating"), fontWeight = FontWeight.Bold, color = p.text)
    Row(verticalAlignment = Alignment.CenterVertically) { Text(t("업데이트한 뒤 앱 실행", "Open apps after updating"), Modifier.weight(1f), color = p.text); Toggle(Updated.on) { Updated.saveOn(it) } }
    Text(t("앱 하나를 업데이트하면 바로 엽니다. 여러 앱이면 '열기' 목록을, 다른 화면을 보고 있으면 알림을 보여 줍니다.", "A single updated app opens right away. Several apps give you a list to open, and you get a notification if you're elsewhere."), fontSize = 12.sp, color = p.sub)
    var self by remember { mutableStateOf(AfterUpdate.on(ctx)) }
    Row(verticalAlignment = Alignment.CenterVertically) { Text(t("LauncherNow 도 업데이트한 뒤 다시 켜기", "Reopen LauncherNow after its own update"), Modifier.weight(1f), color = p.text); Toggle(self) { self = it; AfterUpdate.setOn(ctx, it) } }
}
