# LauncherNow 변경 내역

## NowDock L 1.11.1 (리눅스 첫 시험판 · first Linux test version)
- **리눅스용 NowDock 이 나왔습니다.** 리눅스판이 있는 Now 앱을 관리자 암호 없이 내 계정에 설치 · 업데이트 · 제거합니다. AppImage · deb · rpm · pacman · tar.gz, x64 와 arm64
- 버전 골라 설치 · 되돌리기, 베타, 변경 내역, 기록, 앱 목록 내보내기 · 가져오기(Windows 의 NowDock 과 같은 파일), 터미널 명령 `nowdock`
- 받은 파일은 크기와 SHA-256 을 확인하고, 업데이트 도중에 꺼져도 온전한 한 판이 남습니다
- 아직 리눅스판이 없는 앱은 '둘러보기' 맨 아래에서 켤 때만 보입니다
- 여러 배포판에서 화면 없이 시험했고 실제 노트북에서의 확인은 이제부터입니다. 이상한 점은 설정의 '버그 리포트'로 알려 주세요

---
- **NowDock for Linux.** Installs, updates and removes the Now apps that have a Linux version, in your own account and without a password. AppImage, deb, rpm, pacman and tar.gz for x64 and arm64
- Choose or go back to a version, betas, release notes, history, app list export and import (same file as NowDock for Windows), and the `nowdock` command
- Downloads are checked by size and SHA-256, and an interrupted update leaves one complete version
- Apps without a Linux version show up only when you turn that on at the bottom of Browse
- Tested on several distributions without a real screen; tests on real laptops start now. Use 'Bug report' in Settings if something is off

## Android 1.8.2 (2026-12-26) — Android 개발자 확인 안내 · Android developer verification notice
- 앱을 켜면 Google 의 'Android 개발자 확인' 제도를 알려 주는 안내가 나옵니다. 이번만 닫기 · 다음 업데이트까지 닫기 · 평생 보지 않기 중에서 고르고, 설정에서 다시 볼 수 있습니다

---
- A notice about Google's Android developer verification appears when the app opens. Close it once, until the next update or for good; Settings can bring it back

## 1.11.1 · Android 1.8.1 (2026-12-25) — 업데이트를 더 믿을 수 있게 · Updates you can rely on
- 고침: **폴더를 직접 고른 모든 사용자용 설치에서 앱 안의 업데이트를 누르면 사용자 폴더에 하나 더 깔리고, 쓰던 것은 옛 버전으로 남던 문제.** 이제 지금 있는 폴더의 것을 업데이트합니다
- 고침: **받은 설치 파일을 릴리스의 확인 값(SHA-256)과 견줍니다.** 다르면 설치하지 않고 지웁니다. Android 도 같습니다
- **켜 둔 앱을 업데이트할 때 먼저 물어봅니다**: 저장할 틈을 주고, 켜진 앱만 빼고 업데이트할 수도 있습니다. 'NowDock 을 켤 때 자동으로 업데이트'는 쓰고 있는 앱을 건너뜁니다
- 고침: 여러 앱을 업데이트할 때 하나를 받지 못하면 나머지도 하지 않던 문제. 무엇이 왜 안 됐는지 앱 이름과 함께 알려 줍니다
- 고침: 받지 못했거나 취소한 것이 업데이트 기록에 '성공'으로 남던 문제
- 고침: 설치하는 중에 취소하면 알 수 없는 종료 코드가 나오고 뒤에서 설치가 계속되던 문제
- 고침: 인터넷이 중간에 멈추면 받기가 끝나지 않던 문제. 30초 동안 아무것도 오지 않으면 스스로 한 번 다시 받고, 그래도 안 되면 알려 줍니다
- 고침: 인터넷이 없으면 나온 앱도 '출시 준비 중', 확인하지 못했는데도 '모두 최신'이라고 하던 문제. '다시 확인' 단추가 생겼고, 이미 알고 있던 새 버전은 그대로 보입니다. 명령줄 `update` 도 확인하지 못했다고 말합니다
- 베타를 쓰는 앱은 '베타'라고 적습니다. '재설치'가 베타를 옛 정식 버전으로 되돌리지 않습니다
- 고침: 가장 새 릴리스에 Windows 파일이 없으면 그 앱이 '출시 준비 중'으로 보이던 문제
- 설치하기 전에 디스크에 자리가 있는지, 고른 폴더에 쓸 수 있는지 봅니다. 일주일 넘은 받은 설치 파일은 지웁니다
- 고침: 최대화하거나 최소화했다가 돌아올 때마다 창이 조금씩 길어져 아래쪽이 화면 밖으로 나가던 문제
- 고침: `nowdock folder D:\My Apps` 처럼 빈칸이 있는 폴더를 따옴표 없이 쓰면 앞부분만 쓰던 문제
- **Android 1.8.1**: 모두 업데이트가 받지 못한 앱에서 멈추지 않고 이어 갑니다. '이 출처의 앱 설치 허용'을 켜고 돌아오면 첫 앱부터 이어집니다

---
- Fixed: **for an all-users install in a folder you chose, updating from inside the app put a second copy into your user folder and left the one you use at the old version.** The copy you use is updated now
- Fixed: **downloaded installers are checked against the release's SHA-256.** A file that doesn't match is deleted, not installed. Android does the same
- **NowDock asks before it closes an open app to update it**, so you can save first, or leave open apps out. Automatic updates at start skip apps you are using
- Fixed: when several apps were updated and one could not be downloaded, none were. Each app that failed is now named with the reason
- Fixed: failed downloads and cancelled updates were listed as OK in the history
- Fixed: cancelling during an installation showed a strange exit code while the installer went on in the background
- Fixed: a download never ended when the connection stopped. After 30 seconds without data it is tried once more, then you are told
- Fixed: without internet, released apps were shown as 'Coming soon' and the list as 'up to date'. There is a 'Check again' button, and new versions already found stay visible. `update` on the command line says so too
- Apps on a beta version say so, and 'Reinstall' no longer takes a beta back to the older stable version
- Fixed: an app looked unreleased when its newest release had no Windows file yet
- Free disk space and write access to the chosen folder are checked before installing. Downloaded installers older than a week are removed
- Fixed: the window grew a little taller each time it came back from maximised or minimised, until its lower part was off the screen
- Fixed: `nowdock folder D:\My Apps` without quotes used only the first part of a path with spaces
- **Android 1.8.1**: Update all goes on after an app that can't be downloaded, and continues with the first app once you allow installing from NowDock

## 1.11.0 (2026-12-25) — 설치할 폴더를 한 번만 정하기 · Choose the install folder once
- **설치할 폴더를 한 번만 정하면 됩니다** (설정 › 앱 설치 · 업데이트): 정한 폴더 아래에 앱마다 폴더를 만들어, 설치 창을 띄우지 않고 바로 설치합니다. 이미 여러 앱을 넣어 둔 폴더가 있으면 단추 하나로 고를 수 있습니다
- 같은 이름의 폴더에 다른 파일이 있으면 섞지 않고 옆에 새 폴더를 만듭니다. 드라이브가 빠져 있으면 설치 창으로 물어봅니다
- 앱마다 직접 고르고 싶으면 "설치 창을 띄우지 않고 바로 설치" 를 끄세요. 설치한 앱의 업데이트는 지금 있는 자리에서 합니다
- 명령줄: `nowdock folder D:\앱`, 기본 위치로 되돌리기는 `nowdock folder off`

---
- **Choose the install folder once** (Settings › Install and update): every app gets its own folder in there and is installed at once, without the setup window. If you already keep several apps in one folder, one button picks it
- If a folder with the app's name already holds other files, a new folder is made next to it. If the drive is missing, the setup window asks
- To decide for each app, turn off "Install at once, without the setup window". Apps you already have are updated where they are
- Command line: `nowdock folder D:\Apps`, and `nowdock folder off` for the default place

## 1.10.0 · Android 1.8.0 (2026-12-25) — 새 이름 NowDock (옛 이름 LauncherNow) · New name: NowDock (formerly LauncherNow)
- **이름이 NowDock 으로 바뀌었습니다** (옛 이름 LauncherNow). 설정 · 기록 · 설치한 앱은 그대로 이어집니다. 업데이트하면 바로 가기 이름도 함께 바뀝니다. 명령줄 이름은 `nowdock` 이고, `launchernow` 도 계속 됩니다
- **앱 목록이 새 이름으로 나옵니다**: MemUp (MemNow), Rewynd (ReNow), PackRat (ZipNow) 등. 옛 이름으로 설치된 앱도 설치된 것으로 보이고, 업데이트하면 새 이름으로 이어집니다
- 새 아이콘과 새 시작 애니메이션, 새 포인트 색
- 다른 PC 의 LauncherNow 에서 내보낸 앱 목록도 그대로 가져옵니다

---
- **The app is now called NowDock** (formerly LauncherNow). Your settings, history and installed apps carry over, and the shortcuts are renamed when you update. The command is now `nowdock`; `launchernow` keeps working
- **The app list shows the new names**: MemUp (MemNow), Rewynd (ReNow), PackRat (ZipNow) and the others. Apps installed under the old name are still recognised and continue under the new name when you update
- New icon, new startup animation and a new accent colour
- App lists exported from LauncherNow on another PC can still be imported

## 1.9.1 (2026-12-24) — 이름이 바뀐 앱 알아보기 · Apps that change their name
- **이름이 바뀐 앱**: 앱의 이름이 나중에 바뀌어도, 옛 이름으로 설치된 것을 같은 앱으로 보여 주고 업데이트 · 실행 · 제거합니다. 앱 찾기 · 중복 검사, 앱 목록 가져오기, 검색, 명령줄도 두 이름을 모두 알아듣습니다
- 고침: PlayNow Stream 을 설치해도 '설치 안 됨'으로 보이던 문제. 바로 가기와 로그인할 때 자동 실행도 제대로 알아봅니다
- 고침: 영어 화면에서 '선택 (Manage자 모드)'처럼 반만 옮겨지던 말들

---
- **Apps that change their name**: if an app gets a new name later, a copy installed under its old name still shows up as the same app and can be updated, opened and removed. Find apps & duplicates, app list import, search and the command line understand both names
- Fixed: PlayNow Stream was shown as not installed even when it was. Its shortcuts and login start are recognised too
- Fixed: texts that were only half translated in English, such as the administrator tag

## 1.9.0 (2026-12-24) — 업데이트한 뒤 앱 실행 · Open apps after updating
- **업데이트한 뒤 앱 실행** (기본 켜짐, 설정 › 앱 설치 · 업데이트): 앱 하나를 업데이트하면 끝나고 바로 엽니다. 여러 앱을 함께 업데이트하면 켜져 있던 앱만 다시 켜고, '모두 실행'으로 바꿀 수 있습니다
- 켜져 있던 앱은 하던 모습 그대로 돌아옵니다: 창은 창으로, 최소화는 최소화로, 알림 영역에 있던 앱은 알림 영역으로
- 전체 화면 게임 중이거나 관리자 확인이 잇달아 필요하면 켜지 않고, 결과 줄에 '열기' 버튼을 보여 줍니다. 실패했거나 취소한 업데이트는 아무것도 켜지 않습니다
- 명령줄: `launchernow update [앱…] [--run | --no-run]`
- LauncherNow 자신도 업데이트한 뒤 보던 페이지로 돌아옵니다. '업데이트한 뒤 다시 켜기'에서 끌 수 있습니다
- 연결: SNCNow 로 합쳐진 두 앱의 옛 연결 항목을 뺐습니다
- **Android 1.7.0**: 앱 하나를 업데이트하면 설치가 끝나자마자 엽니다. 여러 앱이면 '열기' 목록을, 다른 화면을 보고 있으면 알림을 보여 줍니다. LauncherNow 자신을 업데이트한 뒤에도 알림으로 돌아올 수 있습니다

---
- **Open apps after updating** (on by default, Settings › App install and update): a single updated app opens when it is done. When several are updated together, only the ones that were open come back; choose 'All of them' to open every one
- Apps come back the way they were: as a window, minimized, or in the tray
- During a full-screen game, or when several administrator prompts would be needed, nothing starts and the result line gives you an Open button. Failed and cancelled updates start nothing
- CLI: `launchernow update [app…] [--run | --no-run]`
- After its own update LauncherNow returns to the page you were on. Turn this off with 'Reopen after updating'
- Connect: removed the old link between two apps that are now SNCNow
- **Android 1.7.0**: a single updated app opens as soon as it is installed. Several apps give you a list to open, and you get a notification if you are elsewhere. After its own update LauncherNow can bring you back with a notification

## 1.8.0 (2026-12-24) — 새 테마 네 가지 · Four new themes
- **라이트 플러스 · 다크 플러스**: 미리 만든 색 묶음을 고르거나 색 · 모서리 · 간격을 바꿔 나만의 팔레트로 저장하고, 코드로 주고받을 수 있습니다 (설정 › 화면)
- **클로드 에디션 라이트 · 다크**: 앱 카드가 종이 위 목록처럼 놓이고, 메뉴는 왼쪽 여백의 책갈피가 됩니다
- **겹치는 앱 정리** (앱 찾기 · 중복 검사): 같은 앱이 여러 곳에 있으면 남길 것과 그 까닭을 보여 주고, 고른 것만 지웁니다. 설치본은 그 앱의 제거 프로그램으로, 사본은 휴지통으로 보내고, 바로 가기 · 시작 프로그램 · PATH 는 남긴 앱을 가리키게 고칩니다. 앱의 설정과 데이터는 지우지 않습니다. 명령줄은 `launchernow scan --duplicates`, `launchernow dedupe`
- **Android 겹치는 앱**: 한 앱의 여러 판이나 새 앱으로 바뀐 옛 앱이 함께 있으면 골라서 지울 수 있습니다
- 키보드로 버튼 · 목록 상자 · 슬라이더를 모두 다룰 수 있습니다
- 기본 테마는 그대로 자동(심플 라이트 · 심플 다크)입니다

---
- **Light Plus and Dark Plus**: pick a ready-made palette, or change colours, corners and spacing, save your own and share it as a code (Settings › Display)
- **Claude Edition light and dark**: app cards sit like a list on paper, and the menu turns into bookmarks in the margin
- **Clean up duplicates** (Find apps & duplicates): shows which copy to keep and why, and removes only what you check. Installed copies are uninstalled, loose copies go to the Recycle Bin, and shortcuts, startup entries and PATH are pointed at the copy you kept. App settings and data are never deleted. CLI: `launchernow scan --duplicates`, `launchernow dedupe`
- **Android, overlapping apps**: choose to remove extra editions of an app, or older apps that a newer one replaced
- Buttons, drop-down lists and sliders all work from the keyboard
- The default stays Auto (Simple light / Simple dark)

## 1.7.1 (2026-12-23) — 마인크래프트 리소스팩 고침 · Minecraft resource pack fix
- 고침: TINP 의 리소스팩이 게임에서 켜지지 않던 문제. 마인크래프트 26.3 이 읽지 않는 자리에 넣고 있었습니다. 이미 설치한 세계는 런처를 켜면 저절로 고쳐지고, 플레이 기록은 그대로입니다 (세계가 열려 있으면 닫은 뒤 다음에)
- 리소스팩이 세계 파일 안에 들어 있는 팩도 설치할 수 있습니다
- **Android 1.6.2** 고침: 앱을 받는 중에 목록을 스크롤하면 받기가 끊기던 문제, 처음 설정에서 고른 앱이 설치되지 않던 문제. 꺼진 스위치도 또렷하게 보입니다
- **Android 1.6.1** 고침: 실험실 'Wi‑Fi 에서만 받기'를 켜고 앱을 설치하거나 업데이트하면 LauncherNow 가 꺼지던 문제. 이 기능을 켜 두었다면 끄고 나서 업데이트하세요

---
- Fixed: the TINP resource pack did not turn on in the game, because it was placed where Minecraft 26.3 does not look. Worlds you have already installed are fixed when you open the launcher, and your progress is kept (if the world is open, it is fixed next time)
- Packs that ship the resource pack inside the world file can be installed too
- **Android 1.6.2** fixed: scrolling the list no longer stops a download, and apps picked in the first-run setup are now installed. Switches that are off are easy to see
- **Android 1.6.1** fixed: LauncherNow closed when you installed or updated an app with Labs 'Download on Wi‑Fi only' turned on. If it is on, turn it off before you update

## 1.7.0 (2026-12-22) — 마인크래프트 팩 설치 · Minecraft packs
- **마인크래프트 팩 설치**: 쓰는 런처(공식 · Prism · MultiMC · CurseForge · Modrinth · ATLauncher · GDLauncher · 직접 고르기)와 인스턴스를 고르면 세계가 바로 들어갑니다. 리소스팩은 그 세계에서만 켜지고, 업데이트해도 플레이 기록은 그대로입니다. Prism 은 실행하면 그 세계로 바로 들어갑니다

---
- **Install Minecraft packs**: choose your launcher (official, Prism, MultiMC, CurseForge, Modrinth, ATLauncher, GDLauncher or your own) and an instance, and the world is added. Its resource pack turns on only in that world, updates keep your progress, and Prism opens straight into the world

## 1.6.0 (2026-12-22) — 부팅 애니메이션 · Startup animation
- **앱을 켤 때 짧은 부팅 애니메이션**: 로켓이 아래에서 솟아오릅니다. 이어서 로고 자리에서 원이 열리며 바로 앱 화면이 나옵니다 (약 1.5초)
- **끄기**: 설정 › 화면 의 부팅 애니메이션 항목. 클릭하거나 키를 누르면 그때만 건너뜁니다. Windows 의 애니메이션 효과를 꺼 두었으면 나오지 않습니다
- **Android 앱**에도 같은 애니메이션과 끄기 스위치 (설정). 화면을 누르면 건너뜁니다

---
- **A short startup animation**: the rocket rises from below, then a circle opens from the logo onto the app (about 1.5 s)
- **Turn it off** with the startup animation switch in Settings › Display. Click or press a key to skip it once. It does not play when animation effects are off in Windows
- **The Android app** has the same animation and switch (in Settings). Tap the screen to skip it

## 1.5.1 (2026-12-22) — 디스크에서 앱 찾기 · 중복 검사 · Find apps on every disk
- **앱 찾기 · 중복 검사**: 이 PC 의 모든 물리 디스크(USB 외장 포함)에서 Now 앱을 찾습니다. 같은 앱이 두 군데 이상 깔렸는지, 로그인할 때 어느 쪽이 켜지는지, 폴더가 없는 옛 설치 기록이 있는지 알려 줍니다. 읽기만 하고 지우지 않습니다 (설정 › 디스크 검사, 명령줄 `launchernow scan`)
- 고침: 예전 등록이 남아 있는 PC 에서 업데이트하면 앱이 원래 폴더가 아니라 Program Files 에 새로 깔리던 문제. 이제 업데이트 · 재설치는 항상 지금 폴더에 합니다
- 고침: 예전 등록이 남아 있으면 설치해서 쓰고 있는 앱도 '설치 안 됨'으로 보이던 문제. 실행 중이거나 자동 실행으로 켜지는 폴더에서도 찾습니다

---
- **Find apps and check for duplicates**: looks for Now apps on every physical disk (USB drives included), and shows apps installed in more than one place, which copy starts at sign-in, and old install records whose folder is gone. Read-only (Settings › Scan disks, or `launchernow scan`)
- Fixed: on PCs with a stale install record, updating could put the app in Program Files instead of its current folder. Updates and reinstalls now always use the current folder
- Fixed: an app you have installed could show as not installed when its install record was stale. LauncherNow now also checks the folder it runs or auto-starts from

## 1.5.0 (2026-12-22) — 새 화면 · New look
- **내 앱**: 설치한 앱을 아이콘 실행판으로. 누르면 실행하고 ⋯ (오른쪽 버튼 · 메뉴 키)로 관리합니다. 업데이트할 앱은 맨 위에 모입니다
- **둘러보기**: 앱을 네 구역(Recording LABS · ARCADE ZONE · PC FIX BUILDING · Connect mix)으로 묶고 검색 · 보기 · 정렬을 한 줄로
- 어두운 테마에서 스크롤바도 어둡게
- 뺀 기능: 이전 버전 설치 · 베타(사전 릴리스) 받기 · 앱 설정 백업/복원 · 완전 삭제 (명령줄 `purge` 포함). 항상 최신 정식 버전만 설치 · 업데이트합니다
- 앱 설정까지 지우려면 앱을 제거한 뒤 `%APPDATA%\NAMU.LABS\<앱 이름>` 폴더를 지우세요. 예전에 만든 설정 백업 ZIP 은 `%APPDATA%\NAMU.LABS\LauncherNow\backups` 에 그대로 남아 있습니다

---
- **My apps**: installed apps are now a launchpad. Click to run, use ⋯ (right-click or the menu key) to manage. Apps with updates are listed first
- **Browse**: apps are grouped into four zones (Recording LABS, ARCADE ZONE, PC FIX BUILDING, Connect mix), with search, view and sort in one row
- Scroll bars follow the dark theme
- Removed: installing previous versions, beta (pre-release) updates, app settings backup/restore, and full erase (including the `purge` command). LauncherNow now always installs the latest stable version
- To erase an app's settings, uninstall it and delete `%APPDATA%\NAMU.LABS\<app name>`. Settings backups you made earlier stay in `%APPDATA%\NAMU.LABS\LauncherNow\backups`

## 1.4.0 (2026-12-22) — 앱 안에서 업데이트 · 깜빡임 고침 · In-app updates and flicker fixes
- **LauncherNow 업데이트 창**: 새 버전 확인 → 달라진 점 → 받기 → 설치 → 다시 열기까지 브라우저를 열지 않고 앱 안에서 끝납니다. LauncherNow 에 맞는 안내가 나오고, '끝낼 때 설치' 와 '이 버전 건너뛰기' 를 고를 수 있습니다
- 설치 권한 요청을 취소하면 앱을 끄지 않고 지금 버전을 그대로 씁니다
- **페이지를 바꿀 때 깜빡이던 것 고침**: 예전에는 덜 그려진 화면이 최대 0.1초 동안 조각조각 보였습니다. 이제 다 그린 뒤 한 번에 바뀝니다
- **창이 사라졌다 나타나지 않음**: 테마 · 언어 · 모니터 배율이 바뀔 때 새 창을 다 그린 뒤 바꿔 끼웁니다. 알림 영역에 있거나 최소화한 창은 저절로 튀어나오지 않고, 다른 프로그램(게임)을 쓰는 중이면 포커스를 가져오지 않으며, 최대화한 창은 그대로 최대화됩니다
- 게임 전체 화면 전환처럼 배율이 잠깐 바뀔 때 여러 번 다시 그리지 않음 · 같은 페이지를 다시 그려도 보던 자리 유지
- 처음 켤 때 앱 목록 · 아이콘 · 새 버전 정보가 들어올 때마다 화면을 여러 번 다시 만들던 것을 한 번으로 줄임

---
- **LauncherNow update window**: check, read what changed, download, install and reopen without leaving the app or opening a browser. It shows guidance written for LauncherNow, plus "Install on exit" and "Skip this version"
- Cancelling the administrator prompt now leaves the app running on the current version
- **No more flicker when switching pages**: half-drawn pages used to show for up to 0.1 s; the new page now appears all at once
- **The window no longer vanishes and comes back** when the theme, language or monitor scale changes. Hidden or minimized windows stay put, focus is not taken from the app or game you are using, and maximized windows stay maximized
- Brief scale changes (a game going full screen) no longer redraw the window several times; refreshing a page keeps your scroll position
- On startup the app list, icons and version info now cause one redraw instead of several

## 1.3.2 — 2026-12-18 · Android 1.4.1
- 앱 목록(카탈로그 14): PlayNow for Android 가 세 가지 판으로 나뉨 — **Duo** (기본 · 모든 기능, `com.namulabs.playnow`) · **AllTimes** (게임 런처, 듀얼 화면 없음, `com.namulabs.playnow.alltimes`) · **Compact** (일반 앱, 런처 · 듀얼 화면 없음, `com.namulabs.playnow.compact`). Duo 는 새 이름(`PlayNow-Duo-…apk`)과 옛 이름(`PlayNow-…apk`) 모두 찾습니다.
- LauncherNow for Android 1.4.1: PlayNow 카드에서 **판 고르기** (Duo · AllTimes · Compact, ✓ = 설치된 판). 설치된 판을 알아서 찾아 설치됨 · 업데이트를 보여 주고, 고른 판의 APK 를 받습니다. 모든 Now 앱 지우기 · 아이콘 바로 가기도 모든 판을 다룹니다.
- 옛 LauncherNow 는 그대로 Duo 를 설치 · 업데이트합니다.

---
- App list (catalog 14): PlayNow for Android now comes in three editions — **Duo** (default, everything, `com.namulabs.playnow`) · **AllTimes** (game launcher, no dual screens, `com.namulabs.playnow.alltimes`) · **Compact** (plain app, no launcher or dual screens, `com.namulabs.playnow.compact`). Duo is found under both the new name (`PlayNow-Duo-…apk`) and the old one (`PlayNow-…apk`).
- LauncherNow for Android 1.4.1: **pick an edition** on the PlayNow card (Duo · AllTimes · Compact, ✓ = installed). The installed edition is detected for the installed / update state, and the chosen edition's APK is downloaded. Remove all Now apps and icon shortcuts cover every edition.
- Older LauncherNow builds keep installing and updating Duo.

## 1.3.1 — 2026-12-18
- 고침: 타일 · 그리드 보기에서 업데이트가 있는 앱은 버튼(변경 내역 · 업데이트 · 실행 · 관리)이 두 줄로 넘어가며 설명 글을 덮던 문제. 이제 카드가 버튼에 맞춰 커지고, 같은 줄의 카드는 높이를 맞춥니다.

## 1.3.0 (2026-12-18) — 처음 설정 마법사 · First-run setup
- 새 기능: **처음 설정 마법사** — 처음 켤 때 한 번, 6단계: ① 모양 (테마 · 언어) → ② 시작 (Windows 로그인 때 실행 · 작업 표시줄로 내려 둔 채 시작, LauncherNow 자동 업데이트) → ③ 앱 설치 · 업데이트 (설치 위치 · 켤 때 자동 업데이트 · 목록 보기 · 정렬) → ④ Now 앱 고르기 (마치면 새 버전을 확인해 한 번에 설치, 다른 PC 에서 내보낸 목록 파일로 설치) → ⑤ 실험실 (설정과 같은 경고 창을 거침) → ⑥ 요약. 단계마다 '건너뛰기' · '모두 건너뛰기', 아무것도 고르지 않으면 동작이 바뀌지 않습니다. 키보드: Tab · Space · 화살표, Enter 다음, Esc 닫기.
- 설정 › 시작 카드: 'Windows 에 로그인하면 LauncherNow 실행' · '작업 표시줄로 내려 둔 채 시작' (설치 프로그램의 자동 실행과 같은 값, 관리자 권한 필요 없음), **'처음 설정 다시…'** 버튼.
- 이미 쓰던 사용자는 업데이트 뒤에 마법사가 뜨지 않습니다 (설정에서 열 수 있음).
- LauncherNow for Android 1.4.0: 처음 설정 마법사 (모양 · 언어 → 앱 설치 허용 → Now 앱 고르기 → 실험실 → 요약), 설정에 **언어** (폰 언어 · 한국어 · English) · '처음 설정 다시…'.

---
- New: **first-run setup wizard** — shown once on first start, 6 steps: ① Look (theme · language) → ② Startup (start at Windows sign-in · start minimized, LauncherNow self-update) → ③ App install and update (location · auto-update at start · list view · sort) → ④ Pick Now apps (checks for the latest versions and installs them in one go when you finish, or install from a list exported on another PC) → ⑤ Labs (same warnings as Settings) → ⑥ Summary. Every step can be skipped ('Skip' · 'Skip all'); choosing nothing changes nothing. Keyboard: Tab · Space · arrows, Enter = Next, Esc = close.
- Settings › Startup card: 'Start LauncherNow when I sign in to Windows' · 'Start minimized to the taskbar' (the same value as the installer's auto-start, no admin rights needed) and a **'Run first-run setup again…'** button.
- Existing users don't get the wizard after updating (open it from Settings).
- LauncherNow for Android 1.4.0: first-run wizard (look · language → allow installs → pick Now apps → Labs → summary); Settings gets **Language** (phone · 한국어 · English) and 'Run first-run setup again…'.

## 1.2.1 (2026-12-18) — 업데이트 확인 · Update check
- 업데이트 확인이 사이트의 releases.json 을 먼저 읽어 GitHub 요청 한도(403)에 덜 걸립니다 (3시간 이내 정보는 그대로 쓰고, 아니면 GitHub 에 물어봄).
---
- Update checks read the site's releases.json first, so they hit GitHub's rate limit (403) less often (data under 3 hours old is used as is, otherwise GitHub is asked).

## 1.2.0 — 2026-12-18
- 실험실 2차 (설정 › 실험실, 모두 기본 꺼짐) — 앱을 더 빨리 · 매끄럽게 띄우는 기능:
  - 🧪 앱 미리 읽어 두기: LauncherNow 를 켤 때 설치된 Now 앱의 exe · dll 을 낮은 I/O 우선순위로 한 번 읽어 Windows 캐시에 올려 둠 → 첫 실행이 빨라짐 (최대 400 MB)
  - 🧪 실행 직후 우선순위 올리기: '실행'으로 연 앱을 처음 15초만 '보통보다 높음'으로 돌린 뒤 '보통'으로
  - 🧪 실행하면 LauncherNow 최소화
  - 🧪 ⚠ 시작 프로그램 지연 없애기 (시스템): `HKCU\…\Explorer\Serialize` 의 `StartupDelayInMSec` · `WaitForIdleState` = 0 → 자동 실행 Now 앱이 로그인하자마자 뜸
  - 🧪 ⚠ 창 열기 · 최소화 애니메이션 끄기 (시스템): `HKCU\Control Panel\Desktop\WindowMetrics\MinAnimate` = 0 (SPI_SETANIMATION, 바로 적용)
- ⚠ 시스템 기능은 켤 때 경고 창 (바꾸는 값 · 지금 값 · 생길 수 있는 문제 · 되돌리는 법)에서 '이해했고 켭니다'를 눌러야 켜지고, 바꾸기 전 값을 그대로 저장해 두었다가 끄면 정확히 되돌립니다 (없던 값은 지움). 관리자 권한은 필요 없습니다 (이 사용자 값만).
- 새 버튼 **실험실 › 모두 되돌리기** (실험 기능 모두 끄기 + 시스템 값 복원), 명령줄 `launchernow labs` · `launchernow labs revert`. LauncherNow 를 제거하거나 '완전 삭제'로 자신을 지울 때도 자동으로 되돌립니다.
- LauncherNow for Android 1.3.0: 실험실 🧪 자주 여는 앱을 위로 · 🧪 아이콘 바로 가기 (LauncherNow 아이콘을 길게 눌러 자주 여는 Now 앱 4개), ⚠ 시스템: 🧪 애니메이션 빠르게 (창 · 전환 · Animator 배율 0.5배) · 🧪 적응형 배터리 끄기. 시스템 기능은 WRITE_SECURE_SETTINGS 권한(adb 로 한 번 허용, 명령 복사 버튼)이 있을 때만 켜지고, 경고 · 원래 값 백업 · 끄기 / 모두 되돌리기 / 'LauncherNow 도 지우기' 때 정확히 복원, PC 에서 되돌리는 adb 명령도 보여 줍니다.

---
- Labs, round 2 (Settings › Labs, all off by default) — launch apps faster and smoother:
  - 🧪 Pre-read apps: when LauncherNow starts, reads the installed Now apps' exe · dll once at low I/O priority so Windows caches them → faster first launches (up to 400 MB)
  - 🧪 Boost priority right after launch: apps opened with Run get 'Above normal' for their first 15 seconds, then 'Normal'
  - 🧪 Minimize LauncherNow after Run
  - 🧪 ⚠ No startup-app delay (system): `StartupDelayInMSec` · `WaitForIdleState` = 0 under `HKCU\…\Explorer\Serialize`, so Now apps set to run at sign-in start right away
  - 🧪 ⚠ Turn off window open / minimize animations (system): `HKCU\Control Panel\Desktop\WindowMetrics\MinAnimate` = 0 (SPI_SETANIMATION, applies at once)
- ⚠ System features show a warning (what changes, the current value, possible problems, how to undo) and only turn on after 'I understand, turn on'. The previous values are saved as-is and put back exactly when turned off (values that didn't exist are deleted). No admin rights needed (this user's values only).
- New **Labs › Revert all** button (turn every lab off and restore system values), CLI `launchernow labs` · `launchernow labs revert`. Uninstalling LauncherNow or removing itself with Full removal reverts them automatically.
- LauncherNow for Android 1.3.0: Labs 🧪 most-opened apps first · 🧪 icon shortcuts (long-press LauncherNow for your 4 most-used Now apps); ⚠ system: 🧪 faster animations (window / transition / animator scale 0.5x) · 🧪 turn off Adaptive Battery. System features need WRITE_SECURE_SETTINGS (granted once over adb, with a copy-command button), warn first, save the original values and restore them exactly on turn-off / Revert all / 'Remove LauncherNow too', and show the adb commands to undo from a PC.

## 1.1.0 — 2026-12-18
- 새 기능: **앱 검색** — 앱 목록 위 검색 칸 (이름 · 설명, Ctrl+F, Esc 로 지움). 입력하는 동안 화면을 다시 만들지 않아 끊기지 않습니다
- 새 기능: **변경 내역** — 업데이트가 있는 앱에 '변경 내역' 버튼, '관리 → 변경 내역 보기…'. 설치한 버전 이후의 릴리스 노트를 모두 (지금 언어 부분만) 보여 주고 바로 업데이트할 수 있습니다
- 새 기능: **이 업데이트 건너뛰기** — '관리' 메뉴에서 고른 버전은 모두 업데이트 · 자동 업데이트 · 알림 개수 · `update --all` 에서 빠집니다 ('건너뛴 업데이트 다시 알리기'로 되돌림)
- 새 기능: **앱 목록 옮기기** — 설정 › '목록 내보내기…' 로 설치한 앱 목록(JSON)을 저장하고, 새 PC 에서 '목록 가져와서 설치…' 로 한 번에 설치 (모든 사용자 · 나만 위치 그대로). 명령줄 `launchernow export [파일]` · `launchernow import <파일>`
- 실험실 (설정 › 실험실, 모두 기본 꺼짐): 🧪 베타(사전 릴리스) 받기 · 🧪 이전 버전으로 되돌리기 ('관리 → 이전 버전 설치…') · 🧪 여러 앱 동시에 받기 (3개까지) · 🧪 업데이트 · 삭제 전에 앱 설정 백업 (앱마다 최근 5개, '관리 → 설정 백업에서 복원…')
- 고침: 설치된 앱을 찾을 때 표시 이름까지 확인해 다른 회사 프로그램(예: WinSCP)을 Now 앱으로 잘못 보지 않게 함
- LauncherNow for Android 1.2.0: 모두 업데이트 (앱마다 설치 화면이 차례로) · 변경 내역 · 이 업데이트 건너뛰기, 실험실 (🧪 베타 받기 · 🧪 Wi‑Fi 에서만 받기 · 🧪 촘촘한 목록)

---
- New: **app search** above the list (name · description, Ctrl+F, Esc clears) — rows are filtered in place, so typing never rebuilds the page
- New: **What's new** — a button on apps with updates and Manage → See what's new…, showing every release note since the installed version (in your language) with a one-click update
- New: **Skip this update** (Manage menu) — the skipped version is left out of Update all, automatic updates, the badge count and `update --all`
- New: **Move your app list** — Settings › Export list… saves the installed apps to JSON; Import list and install… reinstalls them on a new PC (same all-users / just-me location). CLI: `launchernow export [file]`, `launchernow import <file>`
- Labs (Settings › Labs, all off by default): 🧪 get betas (pre-releases) · 🧪 roll back to an earlier version · 🧪 download several apps at once · 🧪 back up app settings before updating or removing (last 5 per app, restore from the Manage menu)
- Fixed: installed-app detection now also checks the display name, so other vendors' programs (e.g. WinSCP) can't be mistaken for a Now app
- LauncherNow for Android 1.2.0: Update all (Android's installer opens for each app in turn), What's new, Skip this update; Labs: betas, Wi‑Fi-only downloads, compact list

## 1.0.14 — 2026-12-18
- 고침: 앱 20개의 새 버전을 저장소마다 GitHub 에 물어 시간당 60회 한도에 걸리면, 새 버전이 보이지 않거나 늦게 보이던 문제. 이제 사이트의 releases.json (모든 앱의 최근 릴리스, 30분마다 갱신)을 먼저 읽고, 없거나 3시간보다 오래됐을 때만 저장소마다 확인합니다

## 1.0.13 — 2026-12-18
- 고침: 다른 프로세스(명령 줄 · 관리자로 다시 실행 등)가 바꾼 설정을 켜져 있는 앱이 몰랐고, 나중에 저장하면서 그 값을 덮어쓰던 문제 (설정 파일이 바뀌면 다시 읽고, 저장 직전에도 다시 읽음)

## 1.0.12 — 2026-12-18
- 새 기능: **완전 삭제** — 앱 목록 위 '완전 삭제…' 에서 Now 앱을 찌꺼기 없이 지웁니다 (프로그램 · 바로 가기 · 설정 · 기록 · Windows 시작 시 실행 · 방화벽 규칙 · DeckNow 가상 모니터 드라이버 · 남은 폴더 · 레지스트리). 설치는 지웠는데 설정만 남은 앱도 찾아서 지웁니다. 'LauncherNow 도 지우기'를 고르면 맨 마지막에 자신도 지웁니다.
- 앱마다 '관리 → 완전 삭제 (설정 · 기록까지)' 도 있습니다. 기존 '제거'는 그대로 설정을 남깁니다.
- 명령줄: `launchernow purge <앱>... | --all [--self]`
- LauncherNow for Android 1.1.3: 설정의 '모든 Now 앱 지우기' — 이 기기의 Now 앱을 차례로 지웁니다 (앱마다 Android 삭제 확인, 앱 데이터도 함께 지워짐). LauncherNow 도 맨 마지막에 지울 수 있습니다.

## 1.0.11 — 2026-12-16
- 고침: 창을 열거나 페이지를 바꿀 때 잠깐 검은 화면 · 반쯤 그린 회색 칸으로 깨져 보이던 문제 (다 그린 뒤 한 번에 보이도록)

## 1.0.10 — 2026-12-12
- IRONSIGHT(마인크래프트 팩) 설치 · 자동 업데이트 기능을 뺐습니다. IRONSIGHT 프로젝트가 삭제되어 더 이상 받을 수 없습니다.
- 'IRONSIGHT' 탭과 앱 목록의 '마인크래프트' 묶음이 없어집니다. 예전 카탈로그에 남아 있어도 보이지 않습니다.
- 이미 게임 폴더에 넣어 둔 팩 파일은 자동으로 지우지 않습니다 (게임 폴더의 IRONSIGHT 폴더 · resourcepacks · 세계의 datapacks 에서 직접 지울 수 있습니다).

## 1.0.9 — 2026-12-11
- 새 앱 추가: AlarmNow · NetNow · ControlNow (목록 · 아이콘 내장)
- 런처를 켜 둔 채로도 창을 다시 볼 때 새 앱 · 새 버전을 확인합니다 (10분마다, 예전에는 처음 열 때만)

## 1.0.8 — 2026-12-11
- RemoteNow 아이콘 · 설명 갱신
- 런처보다 늦게 나온 앱도 아이콘이 보이도록 웹사이트에서 아이콘을 받아 둡니다 (예전에는 첫 글자 타일)

## 1.0.7 — 2026-12-11
- 'Windows 에 로그인하면 자동 실행'이 ReNow · DeckNow · RemoteNow 를 트레이(--tray)로 시작하게 등록합니다 (예전에는 창이 떠서 '최소화로 실행'이 듣지 않았음)

## 1.0.6 — 2026-12-11
- 설정 › 정보에 버그 리포트 버튼: 개인정보(사용자 이름 · 경로 · 이메일 · 토큰)를 가린 로그 ZIP 을 만들고, 기기 · 조건 · 오류 · 시각 · 원인 요약이 채워진 메일 창을 엽니다 (요약 복사도 가능)
- 이메일 · X · 후원 버튼 추가 (후원은 웹사이트의 후원 안내로 연결)
- 버그 리포트에 Windows '이 장치로 듣기'가 켜진 마이크 감지 포함 (방송 · 녹화에서 목소리가 울리는 원인)

## 1.0.5 (2026-12-09)
- RemoteNow 버전과 표시 수정 내용을 앱 카탈로그에 추가.

## 1.0.4 — 2026-12-09
- 모든 사용자용으로 다른 폴더(예: G:\projects)에 설치한 앱(ServerNow 등)이 런처에서 제거 · 관리자 작업이 안 되던 문제 고침

## 1.0.3 — 2026-12-09
- 앱 목록 보기: 목록 · 타일 · 그리드
- 정렬: 설치됨 먼저 · 설치 안 됨 먼저 · 이름(가나다) · 최신 릴리스 순 · 업데이트 있는 것 먼저 (IRONSIGHT 는 늘 맨 끝)

## 1.0.2 — 2026-12-09
- 새로 설치할 때 설치 프로그램 창을 띄움: 나만 / 모든 사용자, 설치 위치, 바탕 화면 바로 가기를 직접 고름 (업데이트 · 다시 설치는 그대로 조용히 같은 곳에)
- 설치 창에서 취소하면 오류 대신 조용히 끝냄
- 관리: 'Windows 에 로그인하면 자동 실행' (자체 자동 실행이 없는 앱), QSetNow 에도 관리 버튼

## 1.0.1 — 2026-12-09
- StoraNow · MemNow · QSetNow · ServerNow 에도 '실행' 버튼
- 받아 둔 옛 카탈로그가 새 내장 카탈로그를 덮던 문제 고침 (설명 · 태그 · 버튼이 옛것으로 보이던 것)
- 웹사이트 카탈로그를 빌드할 때마다 내장본과 맞춤

## 1.0.0 — 2026-12-09
- 첫 릴리스: Now 시리즈 런처 · 컴패니언
- 앱 설치 · 업데이트 · 재설치 · 제거 · 수정(바로 가기 · PATH · 앱별 연동) · 실행 — 앱 성격(9가지 항목)에 따라 버튼이 달라짐
- 모든 사용자용 설치/업데이트는 관리자 권한(UAC) 한 번으로 묶어서 처리, 받은 파일 SHA-256 확인 후 잠근 채 실행
- 앱 연결 자동 설정: Claude Code ↔ ClaNotiNow, ServerNow ↔ ClientNow, ReNow ↔ DeckNow, ClaNotiNow → DeckNow
- IRONSIGHT: 공식 / 제3자 런처(Prism · MultiMC · CurseForge · Modrinth · ATLauncher · GDLauncher · 직접 폴더) 선택, 게임 폴더 · 세계 찾기, 리소스팩 켜기, 자동 업데이트
- 카탈로그는 웹사이트에서 받아 새 앱이 나오면 런처 업데이트 없이 보임
- CLI: list · install · update(--all) · uninstall (`--json`)
- 앱별 수정 항목: ZipNow 탐색기 메뉴 · 연결, ServerNow 자동 실행, MemNow 메모리 경고
- 자체 자동 업데이트(받아 두었다가 창을 닫을 때 설치), 심플 다크/라이트 + 추가 테마, 한국어/English
