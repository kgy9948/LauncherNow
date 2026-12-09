# LauncherNow 변경 내역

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
