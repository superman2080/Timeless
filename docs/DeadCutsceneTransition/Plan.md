# DeadCutsceneTransition — Plan

근거: `Research.md`

## 구현 현황 (2026-12-11)
- **완료**: Phase 1~4 전부, Phase 5 측정·대응 1건(활성화 프레임 가리기)
- **미완료 / 사용자 확인 필요**
  - 설정 메뉴 토글 **화면 확인**: 오버레이 캔버스가 MCP 캡처에 안 잡혀서 배치(위치값)만 검증함. 에디터에서 직접 봐야 함.
  - 개발 빌드 측정, 빌드에서 `Shader.Find` 확인 (빌드 필요, 진행 안 함)
- 검증: 컴파일 에러 0. 플레이 콘솔 에러 0, 경고는 원래 있던 배경 프리팹 Missing Script뿐.
- 참고: 테스트 중 에디터가 포커스를 잃으면 플레이 루프가 멈춰서, 플레이 중에만 `Application.runInBackground = true`로 테스트함(프로젝트 설정은 그대로).

## 방향
1. 사망 순간 `Addressables.LoadSceneAsync("Deadcutscene", Single, activateOnLoad:false)` 시작
2. 기존 글리치 연출 1.5초 동안 백그라운드 로드(연출이 로딩을 가림)
3. 1.5초가 지나고 로드도 끝나면 → `ActivateAsync()` → 완료 콜백(컷씬 첫 렌더 전)에서 렌더 상태 리셋
4. 컷씬이 끝나면(페이드아웃 후) Addressables로 Title 로드
5. 설정 메뉴의 "사망 컷씬 건너뛰기" 토글이 켜져 있으면 컷씬을 로드하지 않고 지금처럼 1.5초 후 Title로 이동
6. 사망 후에는 ESC 메뉴를 막음

결정 사항: 사망 후 ESC 메뉴 차단 / 컷씬 전용 사운드 없음(GameScene 언로드 시 BGM이 끊기는 것 그대로) / 스킵은 설정 메뉴 토글(라벨 "사망 컷씬 건너뛰기", 기본값 꺼짐)

## Phase 1 — Addressables 등록
- [x] `Deadcutscene.unity`를 `Scenes` 그룹에 주소 `Deadcutscene`로 등록 (MCP eval: `AddressableAssetSettings.CreateOrMoveEntry`). 빌드 목록에는 넣지 않음.
- [x] 검증: `Scenes.asset`에 guid `83fca8f40e4a2b24197f356bbc27144e` 엔트리 생성 확인, 빌드 목록은 `Boot.unity` 하나.

## Phase 2 — 사망 → 컷씬 전환 (GameManager)
- [x] `GameManager.cs`: `SkipDeadCutsceneKey` 상수, `deadCutsceneName`, `deathSceneDelay` 필드 추가
- [x] `GameManager.cs`: 리셋 부분을 `ResetGlobalState(CameraManager cam)`로 추출. `ReturnToTitle`도 이걸 사용.
  - 계획과 다름: 인스턴스 메서드가 아니라 **`static` + CameraManager 참조를 인자로** 받음. 활성화 완료 콜백 시점엔 GameManager/CameraManager가 이미 파괴돼 있어서, `CameraManager.Instance`를 부르면 빈 CameraManager가 자동 생성됨. 미리 잡아 둔 참조를 넘김(`Set*` 메서드는 렌더러 에셋만 건드려 파괴된 컴포넌트에서도 동작).
- [x] `GameManager.cs`: `OnPlayerDied()` + `DeathRoutine()` 추가 (UIStack 비활성화, 스킵 분기, 백그라운드 로드 → 활성화)
  - 계획과 다름: 리셋을 활성화 **직전**이 아니라 `ActivateAsync().completed` 콜백으로 옮김 (Phase 5 측정 결과 참고).
- [x] `Player.cs`: `Invoke("ReturnToTitle", 1.5f);` → `GameManager.Instance.OnPlayerDied();`, `private void ReturnToTitle()` 삭제. perl 바이트 치환으로 수정해서 CP949/CRLF 유지(diff 1줄 추가 6줄 삭제).
- [x] 검증: 사망 → 1.5초 → Deadcutscene 재생 → Title. 콘솔 에러 0. 사망 후 `UIStack.enabled == false`.
  - 2D 상태에서 사망: 컷씬 첫 렌더 프레임에서 `pixelScale = 1`, 글리치 `_Alpha = 0.002`. 컷씬 씬에 GameManager/CameraManager가 0개(자동 생성 없음).

## Phase 3 — 컷씬 종료 → Title
- [x] `DeadCutsceneController.cs`: `SceneManager.LoadScene(target)` 2곳 → `Addressables.LoadSceneAsync(target)`, `using` 교체
- [x] `DeadCutsceneController.cs` 기본값: `nextSceneName = "Title"`, `allowReplayKey = false`
- [x] `Deadcutscene.unity`: `nextSceneName: Title`, `allowReplayKey: 0`
- [x] 검증: 컷씬 → 페이드아웃 → Title 로드 확인. Title → SampleScene → 사망을 반복해도 정상(3회 반복, 플래그/핸들 잔존 문제 없음).

## Phase 4 — 설정 메뉴 "사망 컷씬 건너뛰기" 토글
- [x] `SettingsMenuUI.cs`: `skipCutsceneToggle` 필드, Awake에서 PlayerPrefs 저장, OnPush에서 `SetIsOnWithoutNotify`
- [x] `SettingsMenu.prefab` → `SettingsPage`:
  - `SkipCutsceneLabel`(SFXLabel 복제, 300×40, (-130, -85), "사망 컷씬 건너뛰기") — 문구가 길어서 폭을 160 → 300으로 넓히고 왼쪽 끝(-280)을 다른 라벨과 맞춤
  - `SkipCutsceneToggle`(40×40, (240, -85), 슬라이더 오른쪽 끝에 맞춤). 계획과 다름: `DefaultControls` 대신 직접 구성하고, 기존 슬라이더 스프라이트(배경 `UI_MarioHorror_PipeTrack`, 체크 `UI_MarioHorror_Knob`)를 재사용
  - 줄 간격(65)에 맞춰 `ExitTitleButton` y를 -110 → -165로 내림(Box 높이 540 안에 들어감)
  - `SettingsMenuUI.skipCutsceneToggle` 연결
- [x] 검증: 토글 켜기 → PlayerPrefs 1, 끄기 → 0. 켜고 사망 → Deadcutscene 없이 Title만 로드. 테스트 후 키 삭제로 원래 상태 복원.
- [ ] 화면 확인(위치·스프라이트 모양) — MCP 캡처에 오버레이 UI가 안 잡혀서 미확인. **에디터에서 직접 확인 필요.**

## Phase 5 — 측정 후 필요할 때만
- [x] 프로파일러 측정(에디터, Asset Database 모드):
  - 로딩: 사망 후 1.49초에 활성화 → **1.5초 안에 로드 완료**. 미리 로드는 필요 없음.
  - 활성화 프레임 **약 295ms**: `Application.LoadLevelAsync Integrate` 223ms (GC.Collect 39ms, GameScene UnloadScene 12ms, 나머지는 씬 오브젝트 통합 자체)
  - 다음 프레임 **약 133ms**: `GarbageCollectAssetsProfile` 92ms (Single 모드 로드가 자동으로 실행하는 미사용 에셋 정리)
  - 셰이더 컴파일 마커는 없음 → ShaderVariantCollection 워밍업은 효과 없음, 진행 안 함
- [x] 대응: 멈추는 프레임이 글리치 0.9 화면이 되도록 리셋을 활성화 완료 콜백으로 옮김. 측정 결과 마지막 GameScene 프레임 글리치 0.900 → 컷씬 첫 프레임 0.002. 멈춤이 글리치 연출의 일부처럼 보임.
- [ ] (빌드에서도 끊김이 거슬리면) 추가 단축 방법: Deadcutscene을 Additive로 로드 → 활성화 후 `SetActiveScene` → GameScene `UnloadSceneAsync`. Single 모드의 자동 미사용 에셋 정리(약 92ms)와 GC를 피할 수 있음. 코드가 늘어나서 빌드 측정 후 결정.
- [ ] 개발 빌드 측정 + `DeadCutsceneVFX`의 `Shader.Find` null 여부 확인(Research §3) — 빌드가 필요해서 진행 안 함

## 기타 발견
- 작업 시작 전(16:38)부터 `GameScene.unity`, `GameScene/LightingData.asset`, `DungeonTorch.prefab`, `ModularCorridor_Dungeon.prefab`에 변경이 있었음(`GameSceneTorchLightingEditor` 자동 베이크로 추정). 이 작업과 무관해서 건드리지 않음.
