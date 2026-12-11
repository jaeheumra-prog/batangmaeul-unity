# 바탕화면 마을 · Windows

Windows 데스크톱 엘프와 팀 마을을 실행하는 Unity 클라이언트다. 프로젝트 루트는 Assets, Packages, ProjectSettings가 있는 이 폴더다.

## 팀원으로 접속하기

비공개 저장소의 Releases에서 BatangMaeul-Setup-x64 설치 파일을 실행한다. 설치 후 시작 메뉴에서 바탕화면 마을을 연다. 업데이트할 때는 앱을 종료하고 새 버전의 설치 파일을 실행한다. 제거는 Windows 설정 → 앱 → 설치된 앱에서 할 수 있다. 가입하거나 기존 계정으로 로그인한다. 첫 팀원은 정원 2~6명의 마을을 만들고 클립보드에 복사된 초대 코드를 팀원에게 전달한다. 다른 팀원은 자기 계정으로 로그인해 그 코드로 참가한다. 기존 마을은 로그인 뒤 목록에서 선택한다. 팀장이 초대 코드를 재발급하면 이전 코드는 만료된다.

창이 열린 뒤 한 사람이 엘프 메뉴에서 독서 30분을 선택하면 다른 사람의 마을에 독서 상태와 시간이 표시된다. 마을은 3초 주기로 서버를 조회한다. 계정 비밀번호와 토큰은 앱 실행 중 메모리에만 두며, 세션 만료 시 같은 계정으로 다시 로그인한다.

## 수정과 빌드

Unity Hub에서 저장소 폴더를 열고 6000.6.0f1, Windows Build Support를 사용한다. 팀에서 받은 1211d 에셋을 기준으로 본 앱 씬은 Assets/BatangMaeul/Scenes/Maeul.unity다. 테스트 전용 씬에서는 가상 팀원을 사용할 수 있다. 서버 주소는 VillageApi.PublicAddress에 있다.

Unity의 -batchmode -quit -projectPath 옵션과 -executeMethod BatangMaeul.EditorTools.NetworkBuild.WindowsPackage로 현재 씬을 빌드한다. Project Settings의 bundleVersion이 0.1.1이면 결과는 Builds/v0.1.1/BatangMaeul에 생성된다. Inno Setup 6가 설치된 개발 PC에서 프로젝트 루트 기준으로 다음 명령을 실행한다. 버전 인자는 해당 빌드의 bundleVersion과 일치해야 한다.

```powershell
& "$env:LOCALAPPDATA/Programs/Inno Setup 6/ISCC.exe" /DAppVersion=0.1.1 Packaging/Windows/BatangMaeul.iss
```

Builds/BatangMaeul-Setup-x64-v0.1.1.exe를 해당 버전의 Releases에 올린다. 설치 프로그램은 현재 Windows 사용자 계정에 앱과 시작 메뉴 바로 가기를 등록한다.

저장소 소유자가 GitHub Settings → Collaborators에서 개발자를 초대하면 해당 계정으로 clone, pull, push할 수 있다. 앱 소스 수정 권한과 서버 SSH 배포 권한은 별도로 관리한다.
