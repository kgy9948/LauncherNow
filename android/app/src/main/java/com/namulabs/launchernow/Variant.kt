package com.namulabs.launchernow

import android.content.Context
import android.graphics.Bitmap
import android.os.Bundle
import androidx.compose.runtime.Composable
import kotlinx.coroutines.NonCancellable
import okhttp3.OkHttpClient
import org.json.JSONObject
import kotlin.coroutines.CoroutineContext

/** 화면에서 갈아 끼우거나 더할 수 있는 자리 */
enum class Slot { Root, Header, Self, Apps, AppMore, PcCard, Settings, Wizard }

/** 이름 · 저장소 · 색처럼 빌드마다 달라질 수 있는 것과 화면의 자리를 한데 모음. 기본값이 곧 LauncherNow */
open class Variant {
    open val name = "LauncherNow"
    open val selfRepo = Store.SELF_REPO
    open val selfApk = Regex("^LauncherNow-[\\d.]+\\.apk$", RegexOption.IGNORE_CASE)
    open val light: Pal get() = Light
    open val dark: Pal get() = Dark
    /** 목록에서 뺄 실험실 기능 */
    open val hiddenLabs: Set<String> = emptySet()
    /** 화면으로 돌아왔을 때 바로 새로 고칠지 */
    open val active get() = true
    /** 받기 · 설치를 돌릴 자리: 카드가 화면 밖으로 나가거나 화면을 돌려도 받던 것을 끊지 않음 */
    open val installContext: CoroutineContext = NonCancellable

    open fun text(s: String) = s
    open fun client(b: OkHttpClient.Builder) = b
    open fun apps(list: List<AppItem>) = list
    /** 새로 고칠 때 같이 할 일 (앱 목록이 바뀌었으면 true) */
    open suspend fun fetch(ctx: Context) = false
    /** 저장소를 읽지 못할 때의 안내 (code 0 = 묻기 전, null = 보통대로) */
    open fun repoError(repo: String, code: Int): String? = null
    open fun assetUrl(repo: String, asset: JSONObject): String = asset.optString("browser_download_url")
    open suspend fun icon(ctx: Context, a: AppItem): Bitmap? = Store.loadIcon(ctx, a.id)
    /** 폰 앱 목록 위에 Slot.Apps 를 둘지 */
    open val appsPart = false
    /** 고른 앱들(앱 id · Store.SELF)을 직접 받아 설치했거나 설치하는 중이면 true. false 면 앱마다 Android 설치 화면을 연다 */
    open suspend fun installAll(ctx: Context, keys: List<String>) = false
    /** 고른 패키지들을 직접 지웠거나 지우는 중이면 true (데이터까지 지우는 데 사용자가 이미 동의함). false 면 앱마다 Android 삭제 화면을 연다 */
    open suspend fun uninstallAll(ctx: Context, pkgs: List<String>) = false
    open fun boot(act: MainActivity, saved: Bundle?, dark: Boolean) = NowBoot.play(act, saved, dark)

    @Composable open fun Part(at: Slot, app: AppItem?, content: @Composable () -> Unit) { content() }

    companion object { var cur = Variant() }
}
