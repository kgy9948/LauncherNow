package com.namulabs.launchernow

import android.content.Context
import android.content.pm.PackageManager
import android.net.Uri
import android.provider.Settings

/**
 * 1.3.0 🧪 실험실 시스템 튜닝 (Android Settings.Global).
 * WRITE_SECURE_SETTINGS 가 있을 때만 (adb 로 한 번 주어야 함). 켜기 전 값을 lab.sys.<이름>.<키> 에 그대로 백업하고
 * (없던 값이면 '없음' 표시) 끄기 · '모두 되돌리기' · LauncherNow 모두 지우기 때 정확히 되돌린다. 보안 관련 값은 건드리지 않는다.
 */
object Tune {
    const val PERM = "android.permission.WRITE_SECURE_SETTINGS"
    const val ANIM = "sysAnim"
    const val BATTERY = "sysAdaptiveBattery"
    private const val ABSENT = "<absent>"   // 원래 값이 없었음 (XML 설정 파일에 넣을 수 있는 글자만)
    /** 시스템을 건드리지 않는 실험 기능들 (모두 되돌리기 때 끔) */
    val LABS = listOf("beta", "wifiOnly", "compact", "sortByUse", "shortcuts")

    class Tweak(val id: String, val name: String, val desc: String, val values: List<Pair<String, String>>, val risk: String, val undo: String)

    val all: List<Tweak> get() = listOf(
        Tweak(ANIM, t("🧪 ⚠ 애니메이션 빠르게 (0.5배 · 시스템)", "🧪 ⚠ Faster animations (0.5x · system)"),
            t("창 · 화면 전환 · 앱 애니메이션을 절반 길이로 줄여 앱이 더 빨리 열리는 것처럼 보입니다 (개발자 옵션의 애니메이션 배율과 같은 값).",
              "Halves window, transition and app animations so apps feel quicker to open (the same values as the animation scales in Developer options)."),
            listOf(Settings.Global.WINDOW_ANIMATION_SCALE to "0.5", Settings.Global.TRANSITION_ANIMATION_SCALE to "0.5", Settings.Global.ANIMATOR_DURATION_SCALE to "0.5"),
            t("기기 전체의 애니메이션이 빨라집니다. 일부 앱의 애니메이션이 어색하게 보일 수 있습니다.", "Every animation on the device gets faster; some apps' animations may look odd."),
            t("직접 되돌리려면 설정 › 개발자 옵션 › 창 · 전환 · Animator 애니메이션 배율을 원래대로 (기본 1x).", "To undo by hand: Settings › Developer options › Window / Transition / Animator duration scale (default 1x).")),
        Tweak(BATTERY, t("🧪 ⚠ 적응형 배터리 끄기 (시스템)", "🧪 ⚠ Turn off Adaptive Battery (system)"),
            t("자주 안 쓰는 앱을 백그라운드에서 묶어 두는 기능을 꺼, Now 앱이 덜 정리되고 다시 열 때 처음부터 시작하지 않게 합니다 (알림 · 연결 유지에도 도움).",
              "Stops Android from holding back apps it thinks you rarely use, so Now apps are kept around and reopen without a cold start (helps notifications and connections too)."),
            listOf("adaptive_battery_management_enabled" to "0"),
            t("배터리가 조금 더 빨리 닳을 수 있습니다. 다른 앱도 백그라운드에서 덜 제한됩니다.", "Battery may drain somewhat faster; other apps are less restricted in the background too."),
            t("직접 되돌리려면 설정 › 배터리 › 적응형 배터리(또는 '배터리 사용 최적화')를 켜세요.", "To undo by hand, turn Adaptive Battery back on in Settings › Battery.")),
    )

    fun find(id: String) = all.firstOrNull { it.id == id }
    fun canWrite(ctx: Context) = ctx.checkSelfPermission(PERM) == PackageManager.PERMISSION_GRANTED
    fun grantCmd(ctx: Context) = "adb shell pm grant ${ctx.packageName} $PERM"

    private fun bkey(id: String, k: String) = "lab.sys.$id.$k"
    fun hasBackup(tw: Tweak) = tw.values.any { Store.prefs.contains(bkey(tw.id, it.first)) }
    fun current(ctx: Context, k: String): String? = runCatching { Settings.Global.getString(ctx.contentResolver, k) }.getOrNull()
    fun show(v: String?) = if (v == null || v == ABSENT) t("(없음 · 기본값)", "(not set · default)") else v

    /** 켜기: 원래 값 백업(이미 있으면 그대로 — 처음 값이 진짜 원래 값) → 바꾸기. 오류 문구 또는 null */
    fun enable(ctx: Context, tw: Tweak): String? {
        if (!canWrite(ctx)) return t("권한(WRITE_SECURE_SETTINGS)이 없습니다", "Missing permission (WRITE_SECURE_SETTINGS)")
        return try {
            if (!hasBackup(tw)) Store.prefs.edit().apply { for ((k, _) in tw.values) putString(bkey(tw.id, k), current(ctx, k) ?: ABSENT) }.commit()
            for ((k, v) in tw.values) check(Settings.Global.putString(ctx.contentResolver, k, v)) { k }
            Store.setLab(tw.id, true)
            null
        } catch (e: Exception) { disable(ctx, tw); e.message ?: e.toString() }
    }

    /** 끄기: 백업한 값으로 정확히 (없던 값은 지움). 오류 문구 또는 null */
    fun disable(ctx: Context, tw: Tweak): String? {
        var err: String? = null
        for ((k, _) in tw.values) {
            val b = Store.prefs.getString(bkey(tw.id, k), null) ?: continue
            try {
                if (b == ABSENT) delete(ctx, k) else check(Settings.Global.putString(ctx.contentResolver, k, b)) { k }
                Store.prefs.edit().remove(bkey(tw.id, k)).commit()
            } catch (e: Exception) { err = e.message ?: e.toString() }
        }
        if (err == null) Store.setLab(tw.id, false)
        return err
    }

    /** 값 지우기 ('settings delete global' 과 같음). 안 되면 빈 값으로 */
    private fun delete(ctx: Context, k: String) {
        val ok = runCatching { ctx.contentResolver.call(Uri.parse("content://settings/global"), "DELETE_global", k, null); current(ctx, k) == null }.getOrDefault(false)
        if (!ok) Settings.Global.putString(ctx.contentResolver, k, null)
    }

    /** 실험실 › 모두 되돌리기: 시스템 값 복원 + 실험 기능 모두 끔. 되돌리지 못한 것들 */
    fun revertAll(ctx: Context): List<String> {
        val errs = mutableListOf<String>()
        val failed = mutableSetOf<String>()
        for (tw in all) if (Store.lab(tw.id) || hasBackup(tw)) disable(ctx, tw)?.let { errs += tw.name + ": " + it; failed += tw.id }
        for (id in (Store.labs.keys.toList() + LABS).distinct()) if (id !in failed) Store.setLab(id, false)
        Store.updateShortcuts(ctx)
        return errs
    }

    /** LauncherNow 없이 PC 에서 되돌리는 명령 (백업한 원래 값으로) */
    fun manualRestore(ctx: Context, tw: Tweak): String = tw.values.joinToString("\n") { (k, _) ->
        val b = Store.prefs.getString(bkey(tw.id, k), null) ?: current(ctx, k)
        if (b == null || b == ABSENT) "adb shell settings delete global $k" else "adb shell settings put global $k $b"
    }
}
