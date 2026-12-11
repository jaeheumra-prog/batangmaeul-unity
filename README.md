# 바탕화면 마을 · Windows

Windows 데스크톱 엘프와 팀 마을을 실행하는 Unity 클라이언트다. 프로젝트 루트는 Assets, Packages, ProjectSettings가 있는 이 폴더다.

## 팀원으로 접속하기

공개 저장소의 Releases에서 BatangMaeul-Setup-x64 설치 파일을 실행한다. 설치 후 시작 메뉴에서 바탕화면 마을을 연다. v0.1.2부터 앱 시작 시 GitHub의 최신 정식 릴리스를 확인한다. 새 버전이 있으면 업데이트를 눌러 설치 파일을 다운로드한다. 크기와 SHA-256이 일치하면 Windows 설치 화면이 열린다. 나중에를 누르면 현재 버전을 계속 사용한다. v0.1.1과 이전 버전은 이 기능이 포함된 설치 파일을 한 번 직접 실행해야 한다. 제거는 Windows 설정 → 앱 → 설치된 앱에서 할 수 있다. 가입하거나 기존 계정으로 로그인한다. 첫 팀원은 정원 2~6명의 마을을 만들고 클립보드에 복사된 초대 코드를 팀원에게 전달한다. 다른 팀원은 자기 계정으로 로그인해 그 코드로 참가한다. 기존 마을은 로그인 뒤 목록에서 선택한다. 팀장이 초대 코드를 재발급하면 이전 코드는 만료된다.

창이 열린 뒤 한 사람이 엘프 메뉴에서 독서 30분을 선택하면 다른 사람의 마을에 독서 상태와 시간이 표시된다. 마을은 3초 주기로 서버를 조회한다. v0.1.4부터 실행 중에는 30분짜리 접속 토큰을 자동 갱신한다. 갱신 자격은 메모리에만 보관하며, 앱을 다시 시작하거나 로그인 후 7일이 지나면 다시 로그인한다.

## 수정과 빌드

v0.1.3부터 관리자 계정으로 로그인하면 마을 선택 화면과 엘프 우클릭 메뉴에 **관리자 · GitHub 업데이트**가 표시된다. **main 업데이트 배포**를 누르면 지정한 Windows 빌드 PC가 main에서 아직 배포하지 않은 커밋을 빌드하고 설치 파일과 ZIP을 최신 정식 릴리스로 게시한다. 같은 커밋이면 현재 버전을 유지한다. 빌드 PC는 Windows 사용자 세션이 열려 있어야 한다. 팀원은 앱을 다시 열어 업데이트를 받는다.

Unity Hub에서 저장소 폴더를 열고 6000.6.0f1, Windows Build Support를 사용한다. 팀에서 받은 1211d 에셋을 기준으로 본 앱 씬은 Assets/BatangMaeul/Scenes/Maeul.unity다. 테스트 전용 씬에서는 가상 팀원을 사용할 수 있다. 서버 주소는 VillageApi.PublicAddress에 있다.

Unity의 -batchmode -quit -projectPath 옵션과 -executeMethod BatangMaeul.EditorTools.NetworkBuild.WindowsPackage로 현재 씬을 빌드한다. Project Settings의 bundleVersion이 0.1.2이면 결과는 Builds/v0.1.2/BatangMaeul에 생성된다. Inno Setup 6가 설치된 개발 PC에서 프로젝트 루트 기준으로 다음 명령을 실행한다. 버전 인자는 해당 빌드의 bundleVersion과 일치해야 한다.

```powershell
& "$env:LOCALAPPDATA/Programs/Inno Setup 6/ISCC.exe" /DAppVersion=0.1.2 Packaging/Windows/BatangMaeul.iss
```

Builds/BatangMaeul-Setup-x64-v0.1.2.exe를 같은 버전의 정식 GitHub Release(예: v0.1.2)에 원래 이름으로 올리고 최신 릴리스로 게시한다. 앱은 해당 릴리스의 버전, 설치 파일 이름, GitHub 제공 SHA-256을 확인한다. 브랜치에 push한 커밋은 릴리스 게시 전까지 앱에 배포되지 않는다. 설치 프로그램은 현재 Windows 사용자 계정에 앱과 시작 메뉴 바로 가기를 등록한다.

저장소 소유자가 GitHub Settings → Collaborators에서 개발자를 초대하면 해당 계정으로 clone, pull, push할 수 있다. 앱 소스 수정 권한과 서버 SSH 배포 권한은 별도로 관리한다.
