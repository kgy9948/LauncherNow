# NowDock

(옛 이름: LauncherNow · Formerly LauncherNow)

**Now 시리즈의 런처 · 컴패니언** — 설치 · 업데이트 · 제거 · 앱 연결을 한곳에서.
**Launcher and companion for the Now series** — install, update, remove and connect every Now app.

**[🌐 웹사이트 · Website](https://kgy9948.github.io/NowDock/)** · [다운로드 · Download](../../releases/latest)

## 기능
- Now 시리즈 앱 설치 · 업데이트(모두 업데이트) · 재설치 · 제거 · 수정 · 실행
- 모든 사용자용 설치는 관리자 권한 요청 한 번 (여러 앱도 한 번), 받은 파일 SHA-256 확인
- 마인크래프트 팩(TINP) 설치: 공식 · Prism · MultiMC · CurseForge · Modrinth · ATLauncher · GDLauncher 또는 직접 고른 런처의 인스턴스에 세계를 넣고, 리소스팩은 그 세계에서만 켬
- 앱 연결 자동 설정: Claude Code ↔ PingMen · Rewynd ↔ TapDeck ↔ PingMen
- 앱 검색 · 변경 내역 보기 · 이 업데이트 건너뛰기 · 앱 목록 내보내기/가져오기 (새 PC 로 옮기기)
- 실험실 (기본 꺼짐): 여러 앱 동시에 받기
- 실험실 2차: 앱 미리 읽어 두기 · 실행 직후 우선순위 올리기 · 실행하면 최소화, ⚠ 시스템 튜닝 (시작 프로그램 지연 없애기 · 창 애니메이션 끄기 — 경고 창 · 원래 값 백업 · 끄기/모두 되돌리기/제거 때 정확히 복원)
- 보기: 목록 · 타일 · 그리드, 정렬: 설치됨 먼저 · 설치 안 됨 먼저 · 이름(가나다) · 최신 릴리스 · 업데이트 있는 것 먼저
- CLI: `nowdock list` · `install` · `update --all` · `uninstall` — 스크립트로 Now 시리즈 관리
- 심플 다크 / 심플 라이트(시스템 따름) + 추가 테마, 한국어 / English, 자체 자동 업데이트
- 설정 › 정보: 버그 리포트(개인정보를 가린 로그 ZIP + 요약이 채워진 메일) · 이메일 · X · 후원

## CLI
```
nowdock list                 # 설치한 버전 · 최신 · 업데이트 (--json, --offline)
nowdock install PackRat MemUp
nowdock update --all
nowdock uninstall QuickSup -y
nowdock export apps.json     # 설치한 앱 목록 저장
nowdock import apps.json     # 새 PC 에서 한 번에 설치
nowdock labs revert          # 실험 기능 모두 끄고 바꾼 시스템 값 되돌리기
```

## 리눅스 — NowDock L
AppImage · deb · rpm · pacman · tar.gz (x64 · arm64). 리눅스 앱이 있는 Now 앱을 관리자 암호 없이 설치 · 업데이트 · 실행합니다 → [linux/README.md](linux/README.md)

## 앱 성격
| 항목 | NowDock |
|---|---|
| 관리자 권한 | X (업데이트 · 설치 때만) |
| 자동 실행 | X |
| NowDock 실행 · 관리 · 업데이트 | X (NowDock 자신) |
| 앱 자체 자동 업데이트 | O |
| 추가 테마 · 클로드 에디션 | O · O |
| CLI | O |

## 빌드
.NET SDK 6 이상: `dotnet build -c Release` → `bin\Release\NowDock.exe` (.NET Framework 4.8, 런타임 설치 불필요).
공용 코드 `src\Kit` 는 NowKit(NAMU.LABS 공용 UI · 업데이트 · CLI)에서 옵니다.

## English
NowDock installs, updates, reinstalls and removes Now series apps from their GitHub releases, asks for admin rights only once per batch, wires up apps that work together, and has a CLI (list, install, update --all, uninstall). Windows 10/11, ~0.4 MB, no runtime to install.

**Linux (NowDock L)**: AppImage, deb, rpm, pacman and tar.gz for x64 and arm64. Installs, updates and opens the Now apps that have a Linux version, without root ([linux/README.md](linux/README.md)).

Themes: Auto, Simple light/dark, Light Plus / Dark Plus with palettes you can make and share, and Claude Edition light/dark with its own layout.

MIT License · NAMU.LABS
