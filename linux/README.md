# NowDock L — NowDock 의 리눅스 판

Now 시리즈의 리눅스 앱을 설치 · 업데이트 · 실행 · 제거합니다. 모두 내 계정 폴더에만 하므로 관리자 암호를 묻지 않습니다. 버전은 Windows 판(`../NowDock.csproj`)과 같습니다.

| 받는 파일 | 누구에게 |
|---|---|
| `NowDock-<버전>-linux-x64.AppImage` · `arm64` | 대부분 (Ubuntu 20.04+ · Debian 11+ · Fedora · Arch · openSUSE · RHEL 8+). 실행 권한을 주고 켜면 처음 설정에서 설치까지 |
| `.deb` · `.rpm` · `.pkg.tar.zst` | 시스템 꾸러미로 쓰고 싶을 때 |
| `.tar.gz` | 풀어서 바로 (`./nowdock`) 또는 `./install-user.sh` |

- **앱이 놓이는 자리**: `~/.local/share/NowApps/<앱>/<앱>.AppImage` + 앱 메뉴 + 아이콘 + `~/.local/bin/<명령>`
- **설정** `~/.config/NowDock` · **기록** `~/.local/state/NowDock` · **임시** `~/.cache/NowDock`
- 받은 파일은 크기와 SHA-256 을 확인합니다. 도중에 꺼져도 옛 판이나 새 판 하나가 온전히 남습니다. 켜져 있는 앱도 안전하게 업데이트되고, 다시 켜면 새 버전입니다.
- **리눅스판이 있는 앱만** 보입니다. 아직 없는 앱은 '둘러보기' 맨 아래에서 켜면 소개만 볼 수 있습니다.
- **베타**: 처음에는 정식 버전만 받습니다. 설정의 '앱의 베타 버전도 받기' 나 `nowdock beta on` 으로 켜고, `--beta` 를 붙이면 그때만 받습니다.
- **더블 클릭해도 아무 일이 없으면** FUSE 가 없는 시스템입니다. `fuse3` 꾸러미를 설치하거나, 터미널에서 `./NowDock-….AppImage --appimage-extract-and-run` 으로 한 번 켜서 설치하세요. 그 뒤에는 메뉴에서 저절로 풀어서 켭니다.
- X11 로 그립니다 (Wayland 는 XWayland). 한글 글꼴이 없으면 영어로 켜지고 설치할 꾸러미를 알려 줍니다. musl 배포판(Alpine 등)에서는 켤 수 없습니다.

```
nowdock list                  # 리눅스 앱: 설치한 버전 · 최신 (--all 다른 기기의 앱도, --json, --offline)
nowdock install PackRat        # update [--all] · remove [--data] · open <앱> [인자]
nowdock versions PackRat       # 고를 수 있는 버전 · switch <앱> <버전> · notes <앱> · history
nowdock list --beta           # install · update 에도: 이번만 베타까지 (늘 받으려면 beta on)
nowdock export apps.json      # import apps.json (Windows 에서 만든 목록도 됨)
nowdock self-update           # 런처 자신 · autostart on|off · menu add|remove · remove-self [--data]
```

## 카탈로그
`catalog.json` 의 앱에 `linux` 가 있으면 여기서 설치합니다. Windows · Android 의 NowDock 은 이 칸을 무시합니다.
```json
"linux": { "asset": "^PackRat-[\\d.]+-linux-{arch}\\.AppImage$", "cmd": "packrat", "cli": true }
```
`{arch}` = `x64` · `arm64`. 선택: `repo`(다른 저장소) · `name`(설정 · 설치 폴더 이름이 앱 이름과 다를 때) · `title`(보이는 이름) · `desc` · `descEn` · `autostart`(`false` 면 자동 실행 메뉴를 숨김: 앱이 스스로 챙길 때). `cli` 가 false 면 버전을 앱에게 묻지 않고 설치 기록만 봅니다.
리눅스 파일은 Windows 와 같은 릴리스에 더합니다. 가장 새 릴리스에 리눅스 파일이 없으면 있는 것 가운데 가장 높은 버전을 씁니다.

## 빌드
.NET 10 SDK. `dotnet build linux/NowDock.Linux.csproj` (Windows 에서도 됨). 배포본은 `bash ../NowKit/Linux/build.sh LauncherNow`.
`Kit/` 는 NowKit 리눅스 판(NAMU.LABS 공용 화면 · 업데이트 · 명령줄)의 복사본이라 여기서 고치지 않습니다.

## English
NowDock L is NowDock for Linux. It installs, updates, opens and removes the Linux Now apps in your own account (no root). Download the AppImage, make it executable and run it; the first-run setup installs it. Apps go to `~/.local/share/NowApps`, with a menu entry, an icon and a command in `~/.local/bin`. Downloads are checked by size and SHA-256, and an interrupted update always leaves one complete version. Only stable versions are used unless you turn on betas in Settings, run `nowdock beta on`, or add `--beta`. If a double click does nothing, your system has no FUSE: install `fuse3`, or start it once with `--appimage-extract-and-run`. Needs glibc 2.27+ (not musl) and X11 or XWayland. Commands: `nowdock list | install | update | remove | versions | switch | notes | history | open | export | import | self-update | remove-self`, all with `--json`.
