# DeadCutsceneAudio — Research

목표: Deadcutscene(쿠파가 마리오를 잡아 바닥에 내려치고, 던지고, 두 주먹으로 짓누르는 컷씬)에 효과음 추가.
요구 톤: 둔탁한 타격음이 아니라 **살아 있는 생물의 뼈와 살이 터지는 듯한** 소리(뼈 부러짐, 살 찢김, 피 튀김).

## 1. 컷씬 타임라인 (코드/씬에서 확인)

- `DeadCutscene.playable`: 고정 길이 7.875초(= 189프레임 @ 24fps). Bowser/Mario 애니메이션 트랙 2개, 오디오 트랙 없음.
- 임팩트 타이밍(`Deadcutscene.unity`의 `DeadCutsceneController` 직렬화 값 = 스크립트 기본값)과 VFX 강도(`FireImpact` power):

| 프레임 | 초 | 이벤트 | 내용 (컨트롤러 주석) | power |
|---|---|---|---|---|
| 0~38 | 0~1.58 | — | 마리오 도주, 쿠파 추격 | — |
| 40 | 1.667 | `onGrabbed` | 쿠파가 마리오를 붙잡음 | (VFX 없음) |
| 54 | 2.25 | `onRagdollSlam` | 바닥에 내려침 #1 (왼쪽) | 0.95 |
| 71 | 2.958 | `onRagdollSlam` | 내려침 #2 (오른쪽) | 1.15 |
| 88 | 3.667 | `onRagdollSlam` | 내려침 #3 (왼쪽) | 1.30 |
| 110 | 4.583 | `onThrowImpact` | 자갈 바닥에 던져 꽂힘 + 미끄러짐 | 1.05 |
| 156 | 6.5 | `onFinalCrush` | 두 주먹으로 내려찍어 짓누름 (피 웅덩이가 천천히 퍼짐) | 1.95 |
| 189 | 7.875 | `onCutsceneComplete` | 이후 0.25초 대기, 1.4초 페이드아웃, 0.3초 후 Title | — |

- 매 임팩트마다 `DeadCutsceneVFX.TriggerImpact`가 먼지, 파편, 피 분사, 피 안개 파티클과 바닥 핏자국을 만듦. 마지막 짓누름은 피 웅덩이가 천천히 퍼짐(`slowExpand`).
- 컨트롤러가 이벤트 시점을 판단하는 기준은 `director.time`(플레이어블 디렉터 시간). `R` 리플레이(현재 기본 꺼짐)도 같은 시간으로 다시 진행됨.

## 2. 오디오 시스템 현황

- 모든 게임 오디오는 `AudioPool`(`Pool<PooledAudio>`)을 거침. 풀과 `SoundManager`는 **GameScene/Title의 씬 오브젝트**(`dontDestroyOnLoad = false`) → Deadcutscene에는 없음. 컷씬에서 `Pool<PooledAudio>.Instance`나 `SoundManager.Instance`를 부르면 데이터 없는 빈 싱글톤이 자동 생성됨 → 컷씬에서는 쓰면 안 됨.
- 볼륨: `SoundManager`가 PlayerPrefs `Volume.Master`/`Volume.BGM`/`Volume.SFX`(0~1, 기본 1)를 읽어 `MainMixer`(`Assets/08. Audio/MainMixer.mixer`)의 노출 파라미터에 dB로 적용. `PooledAudio`는 재생 시 `AudioPool`의 `sfxGroup`/`bgmGroup`으로 출력.
- **`MainMixer`는 Addressables에 등록되지 않음.** 빌드에서는 그 믹서를 참조하는 씬 번들마다 사본이 들어감(Title/GameScene은 각자 `SoundManager.Start`에서 PlayerPrefs 볼륨을 다시 적용하므로 문제가 없었음). 컷씬 씬이 믹서를 참조해도 볼륨을 적용할 주체가 없음 → 컷씬 오디오는 **PlayerPrefs의 Master×SFX 값을 AudioSource.volume에 직접 적용**하는 편이 단순하고 안전함.
- Deadcutscene의 `Main Camera`에 AudioListener 있음. 씬 안에 AudioSource는 없음.
- 사망 시 GameScene이 언로드되면서 BGM이 끊기므로, 컷씬은 무음 상태에서 시작함(지난 작업에서 결정).

## 3. 기존 효과음 에셋 규칙

- 위치: `Assets/08. Audio/Effect Audio/` (예: `SFX_Hit_01_Thwomp_Crush.wav`, `SFX_Hit_06_SpikeBall_Explode.wav`). `GeneratedAudio/` 폴더도 있음.
- 임포트 설정 예: `loadType: 0`(Decompress On Load), `preloadAudioData: 0`, `loadInBackground: 0`.
  - `preloadAudioData = false`면 첫 재생 때 로드됨. `PooledAudio`는 로드를 기다렸다가 재생하지만, 직접 쓰는 AudioSource는 그렇지 않음 → 첫 임팩트(2.25초)가 늦게 들릴 수 있음. **컷씬 클립은 `preloadAudioData = true`**로 두어 씬 로드(사망 글리치 1.5초 동안 백그라운드)에 같이 올리는 게 맞음.

## 4. 리빌드 도구와의 충돌 (중요)

`DeadCutsceneSetupEditor.BuildDeadCutscene()`(메뉴 `Tools/Timeless/Rebuild Deadcutscene`, EditorPrefs 키당 1회 자동 실행):
- `DeadCutscene.playable`을 **삭제 후 재생성**(`CreateOrUpdateTimeline`) → 타임라인에 오디오 트랙을 직접 넣으면 리빌드 때 사라짐.
- 씬을 새로 구성하고 `DeadCutsceneController`/`DeadCutsceneVFX`를 `AddComponent`로 다시 붙임 → 씬에만 넣은 오브젝트와 컴포넌트도 사라짐.
- → 오디오 설정은 **씬 바깥 에셋(프리팹)에 두고, 리빌드 코드가 그 프리팹을 씬에 배치**하게 하면 리빌드 후에도 유지됨.

## 5. 사운드 생성 도구 (audio-studio MCP)

- 로컬 Stable Audio 3. `generate_audio(audio_type: "sfx", sound_source/action/material/space, duration, variations ≤ 4, cfg, negative_prompt)` → 44.1kHz 24bit 스테레오 WAV + JSON 사이드카.
- `cfg = 1`이면 negative_prompt가 무시됨. "둔탁한 타격/음악/만화풍"을 피하려면 cfg 3~7로 negative_prompt를 써야 함(약 2배 느림).
- `process_audio`: 무음 트림, 모노, 피크 정규화, 페이드, wav/ogg 출력.
- SFX 권장 길이: 임팩트 1~3초, 동작 3~6초.
- 시드마다 결과 차이가 큼 → 후보를 여러 개 생성해서 골라야 함. **Claude는 소리를 들을 수 없음** → 파형 분석(시작 트랜지언트 위치, 길이, 피크/RMS 엔벨로프)으로 1차 선별만 가능하고, 최종 품질 판단은 사용자 청취가 필요함.
- 사실적 효과음은 한 클립으로 다 만들기보다 **레이어**(뼈 부러짐 + 살 터짐 + 피 튀김)를 따로 만들어 겹치는 편이 원하는 톤을 맞추기 쉬움.
