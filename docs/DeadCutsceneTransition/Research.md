# DeadCutsceneTransition — Research

목표: 플레이어 사망 시 `Assets/01. Scenes/Deadcutscene.unity`로 전환. 사망 직후 끊김 없이 바로 보여야 함.

## 1. 현재 사망 흐름 (코드 확인)

`Player.Start()` (`Assets/02. Scripts/Player/Player.cs:153-159`, **CP949 인코딩 파일**)
```csharp
stat.onDied += (player) => {
    CameraManager.Instance.FadeGlitch(0.01f, 0.9f, 1f);   // 1초 동안 글리치 0.01 → 0.9
    Col.enabled = false;
    Invoke("ReturnToTitle", 1.5f);                        // scaled time 1.5초 후
};
stat.onDied += (player) => onPlayerDied.RaiseEvent();     // ScoreUI 정지 등
stat.onDied += (player) => enabled = false;
```
- `Player.ReturnToTitle()` (`Player.cs:390`)는 `GameManager.Instance.ReturnToTitle()`을 호출하기만 함.
- `GameManager.ReturnToTitle()` (`GameManager.cs:64-75`): `returningToTitle` 플래그로 중복 실행을 막고 → `timeScale = 1` → `SetPixelateIntensity(1)` → `SetGlitch(0.002f)` → `PlayerPrefs.Save()` → `Addressables.LoadSceneAsync("Title")`.
- 다른 호출자: `SettingsMenuUI.cs:60`(ESC 메뉴의 타이틀로 나가기).

## 2. 씬 / Addressables 현황

- `AddressableAssetsData/AssetGroups/Scenes.asset` 엔트리: `Title`(guid 5a1be47e…), `SampleScene`(= `GameScene.unity`, guid 99c9720a…).
- **`Deadcutscene.unity`(guid `83fca8f40e4a2b24197f356bbc27144e`)는 어느 그룹에도 등록되지 않음** → 지금 상태로는 `Addressables.LoadSceneAsync`로 로드할 수 없음. 빌드 목록에는 Boot만 있으므로 넣지 않는다(CLAUDE.md 규칙).
- 게임 플레이 중 런타임 비동기 로드 호출은 없음. 전체 코드에서 `Addressables.`는 `BootLoader.cs:11`, `GameManager.cs:74`, `StartButton.cs:16` 세 곳뿐이고 `Resources.Load`, `LoadAssetAsync`도 없음.
  → `activateOnLoad:false`로 씬을 대기시켜도(Unity 비동기 로드 큐가 막힘) 막힐 다른 로드가 없음.

## 3. Deadcutscene 씬 구성

- 루트: `CutsceneDirector`(PlayableDirector + `DeadCutsceneVFX` + `DeadCutsceneController`), `Main Camera`(AudioListener, `m_RendererIndex: -1` → 기본 렌더러 `PC_Renderer`), 횃불/호러 조명, 던전 복도 FBX, Bowser/Mario 모델.
- 씬 파일 52KB. 무거운 부분은 참조하는 FBX/애니메이션/머티리얼(`Assets/04. Animations/DeadCutscene/`)이고, 이것들은 Addressables 씬 번들의 의존성으로 같이 로드됨.
- `DeadCutsceneController` 씬 직렬화 값: `playOnStart: 1`, `loop: 0`, `allowReplayKey: 1`, `fadeOutOnComplete: 1`, `nextSceneName: ""`(빈 값 → 끝나면 검은 화면 유지), `postCutsceneDelay: 0.3`.
- `DeadCutsceneController`의 다음 씬 이동은 `SceneManager.LoadScene(target)`(`DeadCutsceneController.cs` Update 하단 2곳) → **Addressables 씬인 Title은 이 방식으로 로드 불가.**
- `GameManager`/`CameraManager` 참조 없음. 씬 안에서 완결됨.

### `DeadCutsceneVFX.Awake()` — 활성화 시점 비용
`BuildProceduralTextures()`, `BuildParticleSystems()`(파티클 4개 + 콜리전 평면 GameObject 생성), `BuildBloodPoolMaterial()`, `BuildScreenOverlay()`.
- 머티리얼을 `Shader.Find("Universal Render Pipeline/Particles/Unlit")`, `Shader.Find("Universal Render Pipeline/Lit")`로 런타임에 생성(`DeadCutsceneVFX.cs:345-371`).
- 텍스처 생성 + 셰이더 첫 사용이 **씬 활성화 프레임**에 몰림. 로딩과 별개인 프레임 끊김 원인 후보.
- **위험(확인 필요)**: 플레이어 빌드에서 `Shader.Find`는 그 셰이더가 빌드에 포함돼 있어야 동작함. `Particles/Unlit`을 다른 에셋이 참조하지 않으면 빌드에서 null/분홍색이 될 수 있음. 지금 문제와는 별개지만 빌드 검증 때 같이 확인.

### `DeadCutsceneSetupEditor` (에디터 전용)
- `[InitializeOnLoad]`로 EditorPrefs 키당 한 번 자동 실행, 메뉴 `Tools/Timeless/Rebuild Deadcutscene`로도 실행. 씬을 **새로 만들면서** `DeadCutsceneController`를 `AddComponent`로 다시 붙임 → 씬에서 바꾼 값(`nextSceneName`, `allowReplayKey`)은 리빌드 시 **스크립트 기본값으로 돌아감.** 바꿀 값은 스크립트 기본값으로도 넣어야 유지됨.

## 4. 싱글톤 / 전역 상태

- 씬의 `GameManager`, `CameraManager` 등은 모두 `dontDestroyOnLoad: 0`(GameScene.unity, Title.unity 확인). → GameScene이 언로드되면 같이 사라짐.
- `Singleton<T>.Instance`는 없으면 **자동 생성**함. 컷씬 씬에서 `GameManager.Instance`를 부르면 빈 GameManager가 생기고, `ReturnToTitle()`이 `CameraManager.Instance`를 부르면 렌더러 피처 참조가 없는 빈 CameraManager가 생겨 NRE가 남. → **컷씬에서 Title로 갈 때는 GameManager를 거치지 말고 Addressables를 직접 호출해야 함.**
- 렌더러 피처 값(글리치 `_Alpha`, `pixelScale`)은 **에셋에 저장된 값**이고 PC_Renderer를 쓰는 모든 카메라에 적용됨. 컷씬 카메라도 PC_Renderer를 씀 → 사망 시 글리치 0.9 / 2D면 픽셀화 7이 **컷씬에 그대로 남음.** 전환 전에 리셋 필요(지금 `ReturnToTitle`이 하는 것과 같음).
- `CameraManager.OnApplicationQuit`의 리셋은 CameraManager가 살아 있을 때만 동작함. 컷씬 도중 종료하면 이미 언로드된 상태라 → 전환 전 리셋이 필수.
- 오디오: `AudioPool`/`SoundManager`는 GameScene 오브젝트 → 단일 모드 로드 시 BGM이 바로 끊김. 컷씬 씬에는 오디오 없음(현재 사양 그대로).

## 5. timeScale / ESC 메뉴 상호작용

- `UIStack`(SettingsMenu 프리팹, GameScene/Title 둘 다 있음): ESC로 열면 `timeScale = 0`. 단 이미 `timeScale == 0`이면 열지 않음.
- 사망 후 1.5초 동안 ESC 메뉴가 열릴 수 있음. 지금은 메뉴의 "타이틀로"가 먼저 실행되고 `returningToTitle` 플래그 때문에 Invoke 쪽 호출이 무시됨.
- **새 흐름의 위험**: 컷씬 씬이 `activateOnLoad:false`로 대기 중일 때 `ReturnToTitle()`의 Title 로드는 큐에서 막혀 멈춤. 메뉴가 열려 timeScale 0이면 scaled 대기도 끝나지 않음. → 사망 후에는 ESC 메뉴를 막아야 함.
- 시간을 멈추는 다른 코드: `Player.ResizeCoroutine`(`Player.cs:349-357`), `BossIntroState`(timeScale 0 후 복원). 사망 시점에 겹칠 가능성은 낮지만, 전환 전에 `timeScale = 1`로 강제 리셋하면 컷씬이 멈춰서 시작되는 일을 막을 수 있음.

## 6. 설정 메뉴 (컷씬 스킵 옵션 추가 위치)

- `SettingsMenuUI.cs`(`UIPanel`, `UIStack.rootPanel`): 탭 2개(설정 / 키 설정). 설정 페이지에는 볼륨 슬라이더(`VolumeSettingsUI`)와 `ExitTitleButton`이 있음. `OnPush`에서 `volumeSettings.Refresh()`로 값을 다시 읽음.
- `SettingsMenu.prefab`(`Assets/07. Prefabs/UI/`): **Toggle 없음.** `SettingsPage`에는 레이아웃 그룹이 없고 위치를 직접 지정함. 현재 배치: `SFXLabel` (-200, -20) 160×40, `SFXSlider` (70, -20) 380×34, `ExitTitleButton` (0, -110) 260×52 → y = -65 근처에 한 줄 넣을 자리가 있음.
- 라벨은 TMP(`NotoSansKR-VF SDF`, 한글).
- 설정 저장 방식은 모두 PlayerPrefs(`SoundManager` 볼륨, `KeyBindingStore` 바인딩).
- 같은 프리팹이 Title에도 있음 → 토글이 Title 메뉴에도 보임. Title에서 `GameManager.Instance`를 건드리면 자동 생성되므로, 키 상수(`const`)만 참조하고 Instance는 호출하지 않아야 함.

## 7. 병목 분석 요약

| 구간 | 원인 | 대응 |
|---|---|---|
| 씬 로드(디스크 I/O, 역직렬화, FBX/애니메이션 의존성) | Addressables 번들 로드 | 사망 순간 `activateOnLoad:false`로 로드 시작 → 기존 1.5초 글리치 연출이 로딩을 가림. 그래도 부족하면 게임 시작 시 미리 로드 |
| 활성화 프레임(Awake/Start, GameScene 언로드) | `DeadCutsceneVFX.Awake`의 텍스처/파티클/머티리얼 생성 | 측정 후 필요하면 개선 |
| 첫 렌더 프레임 | 셰이더 variant/PSO 첫 컴파일 | 측정 후 필요하면 ShaderVariantCollection 워밍업 |

활성화 단계는 측정 전에는 원인을 단정할 수 없음 → **확인 필요**(프로파일러).
