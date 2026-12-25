package com.namulabs.launchernow

import android.app.Application
import android.content.Context
import android.content.Intent
import android.content.SharedPreferences
import android.content.pm.PackageManager
import android.graphics.Bitmap
import android.graphics.BitmapFactory
import android.net.Uri
import android.os.Build
import android.provider.Settings
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateMapOf
import androidx.compose.runtime.mutableStateListOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.core.content.FileProvider
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.withContext
import okhttp3.OkHttpClient
import okhttp3.Request
import org.json.JSONObject
import java.io.File
import java.util.Locale
import java.util.concurrent.TimeUnit

open class App : Application() {
    override fun onCreate() { super.onCreate(); Store.init(this); AfterUpdate.korean = { t("ko", "en") == "ko" }; Updated.init(this) }
}

/** 한국어 · English: 설정 언어 (기본 = 폰 언어를 따름) */
fun t(ko: String, en: String) = Variant.cur.text(when (Store.lang) { "ko" -> ko; "en" -> en; else -> if (Locale.getDefault().language == "ko") ko else en })

/** 한 앱의 판 (mobile.editions — 예: PlayNow Duo · AllTimes · Compact, 판마다 패키지 · APK 가 다름) */
data class Edition(val id: String, val name: String, val desc: String, val descEn: String, val pkg: String, val apkPattern: Regex?) {
    val description get() = t(desc, descEn.ifEmpty { desc })
}

/** 카탈로그의 앱 하나 (PC LauncherNow 와 같은 catalog.json — mobile 이 있으면 폰 앱) */
data class AppItem(
    val id: String, val name: String, val repo: String, val color: Long, val group: String,
    val desc: String, val descEn: String, val site: String?, val basePkg: String?, val baseApk: Regex?,
    val editions: List<Edition> = emptyList(),
    /** 이 앱이 대신하는 옛 앱의 패키지 (카탈로그의 replaces) · 이 앱을 대신하는 새 앱 id (replacedBy) */
    val replaces: List<String> = emptyList(), val replacedBy: String? = null,
) {
    val mobile get() = basePkg != null || editions.isNotEmpty()
    /** 지금 보여 주는 판 (판이 없으면 null) — 고른 판, 없으면 설치된 판, 없으면 기본 판 */
    val edition: Edition? get() = Store.editionOf(this)
    val pkg: String? get() = edition?.pkg ?: basePkg
    val apkPattern: Regex? get() = edition?.apkPattern ?: baseApk
    /** 이 앱의 모든 패키지 (모든 판) */
    val allPkgs: List<String> get() = (listOfNotNull(basePkg) + editions.map { it.pkg }).distinct()
    val description get() = t(desc, descEn.ifEmpty { desc })
    val siteUrl get() = site ?: if (id == "ClientNow") "https://kgy9948.github.io/ServerNow/client/" else "https://kgy9948.github.io/$id/"
}

data class Release(val tag: String, val version: List<Int>?, val apkUrl: String?, val apkName: String?, val apkSize: Long, val error: String? = null, val notes: String = "",
    /** 파일의 SHA-256 (소문자 16진수, 모르면 null) */ val sha256: String? = null) {
    val versionText get() = version?.joinToString(".") ?: tag
}

/** 겹치는 앱 묶음. old = 새 앱으로 바뀐 옛 앱 */
data class OverlapItem(val pkg: String, val name: String, val version: String, val old: Boolean)
data class Overlap(val id: String, val name: String, val items: List<OverlapItem>)

/** 릴리스 파일 정보의 "digest": "sha256:…" */
fun sha256Of(asset: JSONObject): String? = asset.optString("digest").lowercase().removePrefix("sha256:").takeIf { Regex("[0-9a-f]{64}").matches(it) }

fun sha256(f: File): String { val d = java.security.MessageDigest.getInstance("SHA-256"); f.inputStream().use { i -> val b = ByteArray(64 * 1024); while (true) { val n = i.read(b); if (n < 0) break; d.update(b, 0, n) } }; return d.digest().joinToString("") { "%02x".format(it) } }

fun parseVersion(s: String?): List<Int>? {
    val m = Regex("""(\d+)\.(\d+)(?:\.(\d+))?""").find(s ?: "") ?: return null
    return listOf(m.groupValues[1].toInt(), m.groupValues[2].toInt(), m.groupValues[3].ifEmpty { "0" }.toInt())
}
fun newer(a: List<Int>?, b: List<Int>?): Boolean {
    if (a == null) return false; if (b == null) return true
    for (i in 0 until 3) if (a[i] != b[i]) return a[i] > b[i]
    return false
}

object Store {
    const val CATALOG_URL = "https://kgy9948.github.io/NowDock/catalog.json"
    /** 사이트가 30분마다 만드는 모든 저장소의 최근 릴리스 목록 */
    const val RELEASES_URL = "https://kgy9948.github.io/releases.json"
    const val ICON_URL = "https://kgy9948.github.io/NowDock/icons/"
    const val SELF_REPO = "kgy9948/NowDock"
    /** releases · progress 에서 LauncherNow 자신을 가리키는 키 */
    const val SELF = "self"
    private lateinit var p: SharedPreferences
    private lateinit var appCtx: Context
    val http: OkHttpClient by lazy { Variant.cur.client(OkHttpClient.Builder().connectTimeout(15, TimeUnit.SECONDS).readTimeout(30, TimeUnit.SECONDS)).build() }

    var apps by mutableStateOf<List<AppItem>>(emptyList()); private set
    private var catalogApps: List<AppItem> = emptyList()
    private fun setCatalog(list: List<AppItem>) { catalogApps = list; apps = Variant.cur.apps(list) }
    val releases = mutableStateMapOf<String, Release>()
    /** 마지막 확인에서 알아보지 못한 것과 까닭 (알고 있던 새 버전은 releases 에 그대로 남음) */
    val checkErrors = mutableStateMapOf<String, String>()
    val installed = mutableStateMapOf<String, String?>()     // 패키지 → 설치된 versionName (없으면 null)
    val icons = mutableStateMapOf<String, Bitmap>()
    /** 받는 중: 앱 id → 0..100 */
    val progress = mutableStateMapOf<String, Int>()
    var status by mutableStateOf<String?>(null)
    var loading by mutableStateOf(false)
    /** 마지막으로 새 버전을 확인한 시각 (ms, 0 = 아직) */
    var checkedAt by mutableStateOf(0L)
    var theme by mutableStateOf("system")
    /** 언어: system · ko · en (1.4.0) */
    var lang by mutableStateOf("system")
    /** 처음 설정 마법사를 보여 줄 차례 (첫 실행 · 설정 › '처음 설정 다시') */
    var wizard by mutableStateOf(false)
    /** 마법사에서 고른 '설치할 폰 앱' (마치면 차례로 설치) */
    var wizardPicks by mutableStateOf<List<String>>(emptyList())

    fun init(ctx: Context) {
        appCtx = ctx.applicationContext
        p = ctx.getSharedPreferences("launchernow", Context.MODE_PRIVATE)
        // 첫 실행: 완료 표시가 없고 저장된 설정도 없을 때만 (업데이트한 사용자는 본 것으로 침)
        if (!p.getBoolean("firstRun.done", false)) {
            if (p.all.isEmpty()) wizard = true else p.edit().putBoolean("firstRun.done", true).apply()
        }
        theme = p.getString("theme", "system") ?: "system"
        lang = p.getString("lang", "system") ?: "system"
        // 받아 둔 카탈로그가 내장본보다 새 판이면 그것, 아니면 내장본
        val builtIn = ctx.assets.open("catalog.json").bufferedReader().use { it.readText() }
        val cached = p.getString("catalog", null)
        val use = if (cached != null && JSONObject(cached).optInt("version") > JSONObject(builtIn).optInt("version")) cached else builtIn
        setCatalog(parse(use))
        File(ctx.cacheDir, "apk").listFiles()?.forEach { it.delete() }
    }

    fun saveTheme(v: String) { theme = v; p.edit().putString("theme", v).apply() }
    fun saveLang(v: String) { lang = v; p.edit().putString("lang", v).apply() }
    /** 마법사를 열면 바로 '본 것' (중간에 닫아도 다시 뜨지 않음) */
    fun markFirstRunSeen() { p.edit().putBoolean("firstRun.done", true).apply() }

    // ── 실험실 (lab.<이름>, 기본 꺼짐) ──
    /** 설정 화면이 다시 그려지도록 상태로 들고 있음 */
    val labs = mutableStateMapOf<String, Boolean>()
    fun lab(id: String): Boolean = labs[id] ?: p.getBoolean("lab.$id", false).also { labs[id] = it }
    fun setLab(id: String, on: Boolean) { labs[id] = on; p.edit().putBoolean("lab.$id", on).apply() }
    /** 실험실 시스템 튜닝의 원래 값 백업 (Tune) */
    val prefs: SharedPreferences get() = p

    // ── 🧪 자주 여는 순서: 열 때마다 opens.<패키지> +1 ──
    fun opens(pkg: String?): Int = if (pkg == null) 0 else p.getInt("opens.$pkg", 0)

    // ── 판 고르기: edition.<앱> = 판 id (없으면 설치된 판 → 기본 판) ──
    val editionPicks = mutableStateMapOf<String, String>()
    fun editionOf(a: AppItem): Edition? {
        if (a.editions.isEmpty()) return null
        val pick = editionPicks[a.id] ?: p.getString("edition.${a.id}", "")   // 화면을 그리는 중에 읽으므로 여기서는 상태를 쓰지 않음
        return a.editions.firstOrNull { it.id == pick }
            ?: a.editions.firstOrNull { installed[it.pkg] != null && it.pkg == a.basePkg }
            ?: a.editions.firstOrNull { installed[it.pkg] != null }
            ?: a.editions.firstOrNull { it.pkg == a.basePkg } ?: a.editions.first()
    }
    fun pickEdition(a: AppItem, id: String) { editionPicks[a.id] = id; p.edit().putString("edition.${a.id}", id).apply(); syncEditions() }
    /** releases[앱] = 지금 판의 릴리스 (판마다 releases["앱/판"] 에 따로 받아 둠) */
    private fun syncEditions() {
        for (a in apps) a.edition?.let { e -> val r = releases["${a.id}/${e.id}"]; if (r != null) releases[a.id] = r else releases.remove(a.id) }
    }

    // ── 업데이트 건너뛰기: skip.<앱> = 건너뛴 버전 ──
    val skips = mutableStateMapOf<String, String>()
    fun skipped(id: String, r: Release?): Boolean {
        val v = skips[id] ?: p.getString("skip.$id", "")!!.also { skips[id] = it }
        return r?.version != null && v.isNotEmpty() && v == r.versionText
    }
    fun setSkip(id: String, ver: String?) { skips[id] = ver ?: ""; p.edit().apply { if (ver == null) remove("skip.$id") else putString("skip.$id", ver) }.apply() }

    /** 업데이트가 있는 폰 앱 (건너뛴 버전 빼고) */
    fun updatable(): List<AppItem> = apps.filter { a ->
        val have = a.pkg?.let { installed[it] } ?: return@filter false
        val r = releases[a.id]
        r?.apkUrl != null && newer(r.version, parseVersion(have)) && !skipped(a.id, r)
    }

    /** 화면이 닫혀도 이어 갈 일을 돌릴 자리 */
    internal val work = CoroutineScope(SupervisorJob() + Dispatchers.Main.immediate)

    // ── 모두 업데이트: 앱마다 Android 설치 화면이 차례로 뜬다 (화면으로 돌아올 때마다 다음 앱) ──
    val updateQueue = mutableStateListOf<String>()
    /** 여러 앱을 차례로 업데이트하는 중 (끝나도 앱을 저절로 열지 않고 목록으로) */
    private var batch = false
    suspend fun startUpdateAll(ctx: Context) = startQueue(ctx, updatable().map { it.id })
    /** 여러 앱을 차례로 설치 · 업데이트 */
    suspend fun startQueue(ctx: Context, ids: List<String>) {
        updateQueue.clear(); if (ids.isEmpty() || Variant.cur.installAll(ctx, ids)) return
        batch = ids.size > 1; failed.clear(); asked = false; updateQueue.addAll(ids); continueUpdateAll(ctx)
    }
    fun stopUpdateAll() { updateQueue.clear() }
    /** 차례로 하다가 받지 못한 앱 */
    private val failed = mutableListOf<String>()
    private var asked = false
    suspend fun continueUpdateAll(ctx: Context) {
        if (progress.isNotEmpty()) return
        // 설치 허용이 아직이면 그것부터 (첫 앱을 잃지 않게). 켜지 않고 돌아왔으면 그만둠
        if (updateQueue.isNotEmpty() && !allowed(ctx, !asked)) { if (asked) updateQueue.clear(); asked = true; return }
        while (updateQueue.isNotEmpty()) {
            val next = updateQueue.removeAt(0); val r = releases[next] ?: continue
            if (installHere(ctx, next, r)) return   // 설치 화면이 열림 → 돌아오면 다음 앱
            failed.add(apps.firstOrNull { it.id == next }?.name ?: next)   // 하나를 받지 못해도 나머지는 이어 감
        }
        if (failed.isNotEmpty()) { status = t("받지 못한 앱: ", "Couldn't download: ") + failed.joinToString(", ") + (status?.let { " · $it" } ?: ""); failed.clear() }
    }
    private fun allowed(ctx: Context, ask: Boolean): Boolean {
        if (Build.VERSION.SDK_INT < 26 || ctx.packageManager.canRequestPackageInstalls()) return true
        status = t("설치하려면 '이 출처의 앱 설치 허용'을 켜고 돌아와 다시 누르세요", "Allow 'Install unknown apps' for NowDock, then come back and tap again")
        if (ask) runCatching { ctx.startActivity(Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES, Uri.parse("package:" + ctx.packageName)).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)) }
        return false
    }

    internal fun parse(json: String): List<AppItem> {
        val a = JSONObject(json).optJSONArray("apps") ?: return emptyList()
        return (0 until a.length()).map { a.getJSONObject(it) }.map { o ->
            val m = o.optJSONObject("mobile")
            val eds = m?.optJSONArray("editions")
            AppItem(
                id = o.optString("id"), name = o.optString("name"), repo = o.optString("repo"),
                color = runCatching { java.lang.Long.parseLong(o.optString("color", "#4F6BFF").removePrefix("#"), 16) or 0xFF000000 }.getOrDefault(0xFF4F6BFF),
                group = o.optString("group"), desc = o.optString("desc"), descEn = o.optString("descEn"),
                site = o.optString("site").ifEmpty { null }, basePkg = m?.optString("package")?.ifEmpty { null },
                baseApk = m?.optString("apk")?.ifEmpty { null }?.let { regex(it) },
                editions = if (eds == null) emptyList() else (0 until eds.length()).map { eds.getJSONObject(it) }.map { e ->
                    Edition(e.optString("id"), e.optString("name"), e.optString("desc"), e.optString("descEn"), e.optString("package"), e.optString("apk").ifEmpty { null }?.let { regex(it) })
                }.filter { it.id.isNotEmpty() && it.pkg.isNotEmpty() },
                replaces = (m?.optJSONArray("replaces") ?: o.optJSONArray("replaces")).let { r -> if (r == null) emptyList() else (0 until r.length()).map { r.optString(it) }.filter { it.matches(Regex("[A-Za-z][\\w.]*")) } },
                replacedBy = o.optString("replacedBy").ifEmpty { null })
        }.filter { it.id.isNotEmpty() }
    }

    private fun regex(s: String) = runCatching { Regex(s, RegexOption.IGNORE_CASE) }.getOrNull()

    /** 웹 카탈로그 · 설치 상태 · 최신 릴리스 · 아이콘을 다시 읽는다 */
    suspend fun refresh(ctx: Context, force: Boolean = false) {
        loading = true
        try { refreshAll(ctx, force) } finally { loading = false }   // 화면을 떠나 중간에 끊겨도 '확인하는 중'으로 남지 않게
    }
    private suspend fun refreshAll(ctx: Context, force: Boolean) {
        if (Variant.cur.fetch(ctx)) setCatalog(catalogApps)
        withContext(Dispatchers.IO) {
            runCatching {
                http.newCall(Request.Builder().url(CATALOG_URL + "?t=" + System.currentTimeMillis() / 600_000).build()).execute().use { r ->
                    if (r.isSuccessful) {
                        val j = r.body!!.string()
                        if (JSONObject(j).optInt("version") >= JSONObject(ctx.assets.open("catalog.json").bufferedReader().use { it.readText() }).optInt("version")) {
                            val list = parse(j)
                            if (list.isNotEmpty()) { p.edit().putString("catalog", j).apply(); withContext(Dispatchers.Main) { setCatalog(list) } }
                        }
                    }
                }
            }
        }
        checkInstalled(ctx)
        // 릴리스는 앱마다 (ServerNow · ClientNow 처럼 한 저장소에 APK 가 여럿이어도 각자 맞는 것). 같은 저장소는 한 번만 묻는다
        // 판이 있는 앱은 판마다 "앱/판" (같은 저장소라 한 번만 묻는다)
        val keys = apps.filter { it.mobile }.flatMap { a -> if (a.editions.isEmpty()) listOf(a.id) else a.editions.map { "${a.id}/${it.id}" } } + SELF
        val fetched = HashMap<String, org.json.JSONArray?>()
        // 먼저 사이트의 releases.json (모든 저장소의 최근 릴리스 · GitHub API 시간당 60회 한도와 무관). 없으면 저장소마다 API 로
        withContext(Dispatchers.IO) {
            runCatching {
                http.newCall(Request.Builder().url(RELEASES_URL + "?t=" + System.currentTimeMillis() / 300_000).build()).execute().use { r ->
                    if (r.isSuccessful) {
                        val m = JSONObject(r.body!!.string())
                        val repos = m.optJSONObject("repos")
                        // 3시간보다 오래된 목록은 믿지 않는다 (자동 갱신이 멈췄을 때) → 저장소마다 API 로
                        val fresh = System.currentTimeMillis() / 1000 - m.optLong("generated") < 3 * 3600
                        if (repos != null && fresh) for (name in repos.keys()) fetched["kgy9948/$name"] = repos.getJSONArray(name)
                    }
                }
            }
        }
        for (key in keys) {
            val cachedAt = p.getLong("rel.at.$key", 0)
            if (!force && releases.containsKey(key) && System.currentTimeMillis() - cachedAt < 30 * 60_000) continue
            val app = apps.firstOrNull { it.id == key.substringBefore('/') }
            val repo = if (key == SELF) Variant.cur.selfRepo else app!!.repo
            val pattern = if (key == SELF) Variant.cur.selfApk
                else if (key.contains('/')) app!!.editions.first { it.id == key.substringAfter('/') }.apkPattern else app!!.apkPattern
            val r = latest(repo, pattern, fetched)
            // 잠깐 끊긴 것 때문에 알고 있던 새 버전까지 잊지 않음
            if (r.error == null || releases[key]?.takeIf { it.error == null } == null) releases[key] = r
            if (r.error == null) { checkErrors.remove(key); p.edit().putLong("rel.at.$key", System.currentTimeMillis()).apply() } else checkErrors[key] = r.error
        }
        syncEditions()
        if (checkErrors.isEmpty()) checkedAt = System.currentTimeMillis()
        else if (force) status = t("새 버전을 확인하지 못했습니다: ", "Couldn't check for new versions: ") + checkErrors.values.first()
        for (a in apps) if (!icons.containsKey(a.id)) Variant.cur.icon(ctx, a)?.let { icons[a.id] = it }
        if (lab("shortcuts")) updateShortcuts(ctx)
    }

    fun checkInstalled(ctx: Context) {
        val pm = ctx.packageManager
        for (a in apps) for (pkg in a.allPkgs) installed[pkg] = runCatching { pm.getPackageInfo(pkg, 0).versionName ?: "?" }.getOrNull()
        syncEditions()   // 다른 판을 설치 · 삭제했으면 보여 주는 판이 바뀜
        installed[ctx.packageName] = runCatching { pm.getPackageInfo(ctx.packageName, 0).versionName }.getOrNull()
        val l = overlap(apps) { pkg -> installed[pkg] ?: if (apps.any { pkg in it.allPkgs }) null else runCatching { pm.getPackageInfo(pkg, 0).versionName ?: "?" }.getOrNull() }
        if (l != overlaps) overlaps = l
    }

    // ── 겹치는 앱: 한 앱의 여러 판 · 새 앱이 대신하는 옛 앱 (새 앱이 설치되어 있을 때만) ──
    var overlaps by mutableStateOf<List<Overlap>>(emptyList()); private set
    internal fun overlap(apps: List<AppItem>, have: (String) -> String?): List<Overlap> = apps.mapNotNull { a ->
        val eds = a.editions.filter { have(it.pkg) != null }
        val old = (a.replaces + apps.filter { it.replacedBy == a.id }.flatMap { it.allPkgs }).distinct().filter { it !in a.allPkgs && have(it) != null }
        val now = a.allPkgs.filter { have(it) != null }
        val items = (if (eds.size > 1) eds.map { OverlapItem(it.pkg, it.name, have(it.pkg)!!, false) } else emptyList()) +
            (if (now.isNotEmpty()) old.map { p -> OverlapItem(p, apps.firstNotNullOfOrNull { x -> x.editions.firstOrNull { it.pkg == p }?.name ?: x.name.takeIf { x.basePkg == p } } ?: p, have(p)!!, true) } else emptyList())
        if (items.isEmpty()) null else Overlap(a.id, a.name, items)
    }
    /** 고른 앱 지우기 (고르는 창에서 데이터가 함께 지워진다고 알린 뒤에만) */
    suspend fun remove(ctx: Context, pkgs: List<String>) {
        if (pkgs.isEmpty() || Variant.cur.uninstallAll(ctx, pkgs)) return
        purgeQueue.clear(); purgeKept.clear(); purgeDone = 0; purgeAsked = null; purgeSelf = false; purgeQueue.addAll(pkgs); continuePurge(ctx)
    }

    /** 저장소의 최신 릴리스 (APK 는 패턴이 맞는 것, LauncherNow 자신은 LauncherNow-버전.apk) */
    /**
     * 저장소의 최근 릴리스들에서 패턴이 맞는 APK 중 가장 높은 버전.
     * (PC 앱만 새로 낸 릴리스가 '최신'이어도, 그 전 릴리스의 APK 를 찾는다 — LauncherNow 자신도 마찬가지)
     */
    private suspend fun latest(repo: String, pattern: Regex?, memo: HashMap<String, org.json.JSONArray?>): Release = withContext(Dispatchers.IO) {
        Variant.cur.repoError(repo, 0)?.let { return@withContext Release("", null, null, null, 0, it) }
        try {
            val list = if (memo.containsKey(repo)) memo[repo] ?: return@withContext Release("", null, null, null, 0, "HTTP") else {
                val req = Request.Builder().url("https://api.github.com/repos/$repo/releases?per_page=20").header("Accept", "application/vnd.github+json").header("User-Agent", "LauncherNow-Android").build()
                val got = http.newCall(req).execute().use { r ->
                    if (!r.isSuccessful) Variant.cur.repoError(repo, r.code)?.let { return@withContext Release("", null, null, null, 0, it) }
                    if (r.code == 403) return@withContext Release("", null, null, null, 0, t("GitHub 요청 한도를 넘었습니다. 잠시 뒤 다시", "GitHub rate limit reached. Try again later"))
                    if (!r.isSuccessful) { memo[repo] = null; return@withContext Release("", null, null, null, 0, "HTTP ${r.code}") }
                    org.json.JSONArray(r.body!!.string())
                }
                memo[repo] = got; got
            }
            var best: Release? = null; var firstTag = ""
            for (k in 0 until list.length()) {
                val j = list.getJSONObject(k)
                if (j.optBoolean("draft") || (j.optBoolean("prerelease") && !lab("beta"))) continue   // 🧪 베타 받기: 사전 릴리스도
                val tag = j.optString("tag_name"); if (firstTag.isEmpty()) firstTag = tag
                val assets = j.optJSONArray("assets") ?: continue
                for (i in 0 until assets.length()) {
                    val a = assets.getJSONObject(i); val n = a.optString("name")
                    if (pattern?.matches(n) == true || (pattern == null && n.endsWith(".apk", true))) {
                        val r = Release(tag, parseVersion(n) ?: parseVersion(tag), Variant.cur.assetUrl(repo, a), n, a.optLong("size"), notes = j.optString("body"), sha256 = sha256Of(a))
                        if (best == null || newer(r.version, best!!.version)) best = r
                    }
                }
            }
            best ?: Release(firstTag, null, null, null, 0)
        } catch (e: Exception) { Release("", null, null, null, 0, e.message ?: e.javaClass.simpleName) }
    }

    internal suspend fun loadIcon(ctx: Context, id: String): Bitmap? = withContext(Dispatchers.IO) {
        val f = File(ctx.filesDir, "icons/$id.png")
        val mine = runCatching { ctx.packageManager.getPackageInfo(ctx.packageName, 0).lastUpdateTime }.getOrDefault(0L)   // 런처를 업데이트한 뒤에는 새로 받음 (이름 · 아이콘이 바뀌었을 수 있음)
        if (f.exists() && f.lastModified() > mine && System.currentTimeMillis() - f.lastModified() < 7 * 86400_000L) return@withContext BitmapFactory.decodeFile(f.path)
        runCatching {
            http.newCall(Request.Builder().url(ICON_URL + id + ".png").build()).execute().use { r ->
                if (!r.isSuccessful) return@use null
                val bytes = r.body!!.bytes()
                f.parentFile?.mkdirs(); f.writeBytes(bytes)
                BitmapFactory.decodeByteArray(bytes, 0, bytes.size)
            }
        }.getOrNull() ?: if (f.exists()) BitmapFactory.decodeFile(f.path) else null
    }

    // ── 설치 · 열기 · 지우기 ──
    fun open(ctx: Context, pkg: String) {
        val i = ctx.packageManager.getLaunchIntentForPackage(pkg)
        if (i == null) { status = t("열 수 있는 화면이 없는 앱입니다", "This app has no screen to open"); return }
        ctx.startActivity(i.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))
        p.edit().putInt("opens.$pkg", opens(pkg) + 1).apply()
        if (lab("shortcuts")) updateShortcuts(ctx)
    }

    /** 🧪 LauncherNow 아이콘을 길게 누르면 자주 여는 Now 앱 4개를 바로 열기 (꺼지면 모두 지움) */
    fun updateShortcuts(ctx: Context) {
        val sm = ctx.getSystemService(android.content.pm.ShortcutManager::class.java) ?: return
        runCatching {
            if (!lab("shortcuts")) { sm.removeAllDynamicShortcuts(); return }
            val pm = ctx.packageManager
            val list = apps.flatMap { it.allPkgs }.distinct().filter { it != ctx.packageName && installed[it] != null }
                .sortedByDescending { opens(it) }.take(minOf(4, sm.maxShortcutCountPerActivity))
                .mapNotNull { pkg ->
                    val i = pm.getLaunchIntentForPackage(pkg) ?: return@mapNotNull null
                    if (i.action == null) i.action = Intent.ACTION_MAIN
                    val a = apps.firstOrNull { pkg in it.allPkgs }
                    val bmp = a?.let { icons[it.id] }
                    android.content.pm.ShortcutInfo.Builder(ctx, "open.$pkg")
                        .setShortLabel(appName(ctx, pkg))
                        .setIntent(i.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))
                        .apply { if (bmp != null) setIcon(android.graphics.drawable.Icon.createWithBitmap(bmp)) }
                        .build()
                }
            sm.dynamicShortcuts = list
        }
    }

    fun uninstall(ctx: Context, pkg: String) {
        runCatching { ctx.startActivity(Intent(Intent.ACTION_DELETE, Uri.parse("package:$pkg")).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)) }
    }

    // ── 모든 Now 앱 지우기: Android 가 앱마다 삭제 확인을 하나씩 띄운다 (지우면 그 앱의 데이터 · 캐시 · 설정도 함께 지워짐) ──
    private val EXTRA_PKGS = listOf("com.namulabs.playnow", "com.namulabs.playnow.debug")
    val purgeQueue = mutableStateListOf<String>()
    var purgeSelf by mutableStateOf(false)
    var purgeDone by mutableStateOf(0)
    val purgeKept = mutableStateListOf<String>()
    private var purgeAsked: String? = null
    val purging get() = purgeQueue.isNotEmpty() || purgeAsked != null

    private fun has(ctx: Context, pkg: String) = runCatching { ctx.packageManager.getPackageInfo(pkg, 0) }.isSuccess

    /** 이 기기에 설치된 Now 앱 (LauncherNow 자신 빼고) */
    fun nowPackages(ctx: Context): List<String> =
        (apps.flatMap { it.allPkgs } + EXTRA_PKGS).distinct().filter { it != ctx.packageName && has(ctx, it) }

    fun appName(ctx: Context, pkg: String): String =
        apps.firstNotNullOfOrNull { a -> a.editions.firstOrNull { it.pkg == pkg }?.name ?: a.name.takeIf { a.basePkg == pkg } } ?: runCatching { ctx.packageManager.getApplicationLabel(ctx.packageManager.getApplicationInfo(pkg, 0)).toString() }.getOrDefault(pkg)

    suspend fun startPurge(ctx: Context, self: Boolean) {
        purgeQueue.clear(); purgeKept.clear(); purgeDone = 0; purgeAsked = null
        purgeQueue.addAll(nowPackages(ctx)); purgeSelf = self
        continuePurge(ctx)
    }

    fun stopPurge() { purgeQueue.clear(); purgeAsked = null; purgeSelf = false }

    /** 다음 앱의 삭제 확인을 띄운다. 화면으로 돌아올 때(onResume)마다 부름: 방금 물어본 앱이 남아 있으면 사용자가 취소한 것 → 건너뜀 */
    suspend fun continuePurge(ctx: Context) {
        purgeAsked?.let { asked ->
            purgeQueue.remove(asked)
            // 확인을 누른 직후엔 아직 지우는 중일 수 있다 → 잠깐 기다려 본 뒤 판단
            var left = has(ctx, asked)
            for (i in 0 until 25) { if (!left) break; kotlinx.coroutines.delay(120); left = has(ctx, asked) }
            if (left) purgeKept.add(appName(ctx, asked)) else purgeDone++
            purgeAsked = null
        }
        purgeQueue.removeAll { !has(ctx, it) }   // 그사이 다른 곳에서 지운 앱
        val next = purgeQueue.firstOrNull()
        if (next != null) {
            purgeAsked = next
            status = t("지우는 중: ", "Removing: ") + appName(ctx, next) + t(" (남은 ${purgeQueue.size}개)", " (${purgeQueue.size} left)")
            uninstall(ctx, next)
            return
        }
        if (!purgeSelf && purgeDone == 0 && purgeKept.isEmpty()) return
        status = t("Now 앱 ${purgeDone}개를 지웠습니다", "Removed $purgeDone Now apps") +
            (if (purgeKept.isNotEmpty()) t(" · 남긴 앱: ", " · Kept: ") + purgeKept.joinToString(", ") else "")
        if (purgeSelf) {
            purgeSelf = false
            Tune.revertAll(ctx)   // 실험실이 바꾼 시스템 값부터 원래대로 (지운 뒤에는 되돌릴 수 없음)
            runCatching { ctx.cacheDir.deleteRecursively(); java.io.File(ctx.filesDir, "icons").deleteRecursively() }
            uninstall(ctx, ctx.packageName)
        }
    }

    fun openUrl(ctx: Context, url: String) { runCatching { ctx.startActivity(Intent(Intent.ACTION_VIEW, Uri.parse(url)).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK)) } }

    /** APK 를 받아 Android 설치 화면을 연다 (처음 한 번은 '이 출처의 앱 설치 허용') */
    suspend fun install(ctx: Context, key: String, r: Release) = withContext(Variant.cur.installContext) { if (!Variant.cur.installAll(ctx, listOf(key))) { batch = false; installHere(ctx, key, r) } }
    /** 받아서 설치 화면을 열었으면 true */
    private suspend fun installHere(ctx: Context, key: String, r: Release): Boolean = withContext(Variant.cur.installContext) { (ctx as? MainActivity)?.let { Updated.ask(it) }; download(ctx, key, r)?.let { openInstaller(ctx, it); true } ?: false }

    /** APK 를 받아 둔 파일 (받지 못했으면 null 이고 까닭은 status 에). ask = Android 설치 화면에 필요한 허용도 확인 */
    suspend fun download(ctx: Context, key: String, r: Release, ask: Boolean = true): File? {
        val url = r.apkUrl ?: run { status = t("이 릴리스에는 안드로이드 앱(APK)이 없습니다", "This release has no Android app (APK)"); return null }
        if (progress.containsKey(key)) return null
        if (ask && !allowed(ctx, true)) return null
        // 🧪 Wi‑Fi 에서만 받기: 데이터 요금이 드는 연결(모바일 데이터 · 핫스팟)이면 받지 않음
        if (lab("wifiOnly")) {
            val cm = ctx.getSystemService(Context.CONNECTIVITY_SERVICE) as android.net.ConnectivityManager
            if (cm.isActiveNetworkMetered) { status = t("실험실 'Wi‑Fi 에서만 받기'가 켜져 있어 지금 연결(데이터 요금이 드는 연결)로는 받지 않습니다", "Labs 'Download on Wi‑Fi only' is on, so nothing is downloaded on this metered connection"); updateQueue.clear(); return null }
        }
        status = null; progress[key] = 0
        val file = try {
            withContext(Dispatchers.IO) {
                val dir = File(ctx.cacheDir, "apk").apply { mkdirs() }
                val f = File(dir, r.apkName ?: "$key.apk")
                val part = File(dir, f.name + ".part")
                http.newCall(Request.Builder().url(url).header("User-Agent", "LauncherNow-Android").build()).execute().use { resp ->
                    if (!resp.isSuccessful) throw java.io.IOException("HTTP ${resp.code}")
                    val body = resp.body ?: throw java.io.IOException("empty")
                    val total = body.contentLength().takeIf { it > 0 } ?: r.apkSize
                    var done = 0L; var lastP = -1
                    body.byteStream().use { inp ->
                        part.outputStream().use { out ->
                            val buf = ByteArray(64 * 1024)
                            while (true) {
                                val n = inp.read(buf); if (n < 0) break
                                out.write(buf, 0, n); done += n
                                if (total > 0) { val pc = (done * 100 / total).toInt(); if (pc != lastP) { lastP = pc; withContext(Dispatchers.Main) { progress[key] = pc } } }
                            }
                        }
                    }
                    if (total > 0 && done != total) throw java.io.IOException(t("받은 크기가 맞지 않습니다", "Size mismatch") + " ($done / $total)")
                }
                // 릴리스에 적힌 확인 값과 다르면 설치 화면에 넘기지 않음
                if (r.sha256 != null && sha256(part) != r.sha256) { part.delete(); throw java.io.IOException(t("받은 파일이 릴리스의 것과 달라 지웠습니다", "The file doesn't match the release, so it was deleted")) }
                f.delete(); if (!part.renameTo(f)) throw java.io.IOException("rename")
                f
            }
        } catch (e: Exception) {
            progress.remove(key); status = t("받지 못했습니다: ", "Download failed: ") + (e.message ?: e.javaClass.simpleName); return null
        }
        progress.remove(key)
        return file
    }

    /** 결과를 돌려받으며 설치 화면을 여는 길 (MainActivity 가 넣음) */
    internal var installer: ((Intent) -> Unit)? = null
    /** 받은 APK 로 Android 설치 화면 열기 */
    fun openInstaller(ctx: Context, file: File) {
        try {
            val uri = FileProvider.getUriForFile(ctx, ctx.packageName + ".apk", file)
            Updated.expect(ctx, ctx.packageManager.getPackageArchiveInfo(file.path, 0)?.packageName, batch)
            val i = Intent(Intent.ACTION_VIEW).setDataAndType(uri, "application/vnd.android.package-archive").addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION)
            // 화면이 있으면 결과를 받음: 설치가 끝나면 Android 의 '완료' 화면 없이 바로 돌아옴
            installer?.let { it(i.putExtra(Intent.EXTRA_RETURN_RESULT, true)) } ?: ctx.startActivity(i.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK))
        } catch (e: Exception) { status = t("설치 화면을 열지 못했습니다: ", "Could not open the installer: ") + (e.message ?: e.javaClass.simpleName) }
    }
}
