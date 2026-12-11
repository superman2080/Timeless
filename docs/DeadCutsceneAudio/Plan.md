# DeadCutsceneAudio — Plan

근거: `Research.md`

## 구현 현황 (2026-12-11)
- **완료**: Phase 1~3 전부. 사운드 17개 생성/적용, `DeadCutsceneAudio` 컴포넌트, 프리팹, 씬 배치, 리빌드 도구 연동
- **사용자 확인 필요**: 소리 품질(청취). 특히 **숨소리**는 모델이 목소리를 못 만들어 바람이나 잡음처럼 들릴 수 있음
- 검증: 컴파일 에러 0, 플레이 콘솔 에러 0. 사망 → 컷씬에서 큐 21개가 모두 지정 프레임에 실행됨. 컷씬 첫 프레임에 클립 17개 모두 `Loaded`. 볼륨은 PlayerPrefs(Master 0.143 × SFX 1)가 그대로 반영됨

## 방향
- 효과음을 **레이어**로 생성: 뼈 부러짐 / 살 터짐 / 피 튀김을 각각 만들어 임팩트 프레임에 겹쳐 재생. 내려침 3회는 매번 다른 변형을 쓰고, 뒤로 갈수록 크게(VFX power와 같이 점점 세짐).
- 재생은 새 컴포넌트 `DeadCutsceneAudio`가 **`director.time` 기준 큐 리스트**(프레임, 클립, 볼륨)로 처리. 컨트롤러와 같은 시간 기준이라 싱크가 맞음.
- 설정은 프리팹 `DeadCutsceneAudio.prefab`에 저장하고, 리빌드 도구가 이 프리팹을 씬에 배치 → 리빌드해도 유지됨.
- AudioPool/SoundManager/믹서를 쓰지 않음. PlayerPrefs의 `Volume.Master × Volume.SFX`를 AudioSource 볼륨에 곱함(Research §2).

## 사운드 목록 (프롬프트는 영어, 생성 시 다듬음)

| ID | 파일 | 큐 프레임 | 내용 |
|---|---|---|---|
| Footsteps | `SFX_DC_Footsteps` | 0 | 마리오가 돌바닥 복도를 급하게 뛰어 도망가는 발소리(약 1.6초, 끝을 짧게 페이드) |
| Breath | `SFX_DC_Breath` | 0 | 겁에 질려 거칠게 헐떡이는 숨소리(약 1.6초, 발소리와 겹침, 잡히는 순간 40프레임에서 끊기도록 끝 페이드) |
| Grab | `SFX_DC_Grab` | 40 | 거대한 손톱이 몸통을 움켜쥠: 젖은 살이 눌리는 소리, 옷 찢김, 관절 삐걱임 |
| Swing ×2 | `SFX_DC_Swing_01~02` | 50, 68, 84 (휘두르는 소리의 피크가 내려침 프레임에 오도록 3~4프레임 앞) | 몸이 공기를 가르며 휘둘리는 묵직한 휙 소리 |
| BoneCrack ×3 | `SFX_DC_BoneCrack_01~03` | 54, 71, 88 | 갈비뼈와 팔다리 뼈가 부러지고 으스러지는 날카로운 소리 |
| FleshSmash ×3 | `SFX_DC_FleshSmash_01~03` | 54, 71, 88 | 돌바닥에 내리꽂힌 몸: 젖은 살이 터지고 짓이겨지는 소리 |
| BloodSplat ×3 | `SFX_DC_BloodSplat_01~03` | 54, 71, 88, 110, 156 | 피가 뿜어져 돌에 철퍽 튀는 소리 |
| ThrowSkid | `SFX_DC_ThrowSkid` | 110 | 자갈에 꽂힌 뒤 살이 돌에 쓸리며 미끄러지고 뼈가 갈리는 소리 |
| FinalCrush | `SFX_DC_FinalCrush` | 156 | 두 주먹이 두개골과 흉곽을 터뜨림: 폭발적인 뼈 파쇄 + 내장 터짐 |
| BloodOoze | `SFX_DC_BloodOoze` | 162 | 피 웅덩이가 퍼지며 끈적하게 흐르고 떨어지는 소리(약 4초, 페이드아웃과 겹침) |

공통 negative_prompt(cfg 4): `music, melody, drum, dull thud, punch, boxing glove, cartoon, comedic, voice, scream, speech` (비명/목소리는 모델이 잘 못 만들고 요청 범위도 아님).
- 예외: **Footsteps**는 negative에서 `drum`만 유지하고 `dull thud`는 뺌(발소리는 원래 둔탁함). **Breath**는 `voice, speech, scream`을 negative로 두고 "말소리 없는 숨소리"로 생성.
- 위험: Stable Audio 3는 목소리를 못 만드는 모델이라 숨소리가 바람 소리나 잡음처럼 나올 수 있음. 후보를 4개 만들어 파형(들숨/날숨 주기적 엔벨로프)으로 고르고, 전부 숨소리로 들리지 않으면 사용자에게 알리고 발소리만 넣음.
- Footsteps와 Breath는 0프레임에 시작하는 긴 클립이라, `PlayOneShot`이 아니라 **멈출 수 있는 재생**이 필요할 수 있음 → 클립 자체를 1.6초에 맞춰 트림하고 끝을 페이드해서 40프레임 잡기 전에 끝나게 함(코드 변경 없음).

## Phase 1 — 사운드 생성 및 선별
- [x] `generate_audio`(sfx, cfg 4, 후보 3~4개)로 위 목록 생성
- [x] 후보 파형 분석(시작 트랜지언트가 앞쪽에 있는지, 길이, 엔벨로프)으로 1차 선별. 음악성이나 긴 무음이 있는 후보는 제외.
  - 기준: 타격음은 피크가 앞쪽 + 꼬리 감쇠 + 스펙트럼 중심이 높음(고음 성분이 많아 덜 둔탁함). 붙잡기는 끝에 큰 소리가 몰린 v2/v4 제외. 발소리와 숨소리는 엔벨로프 자기상관(주기적 리듬)
  - 계획과 다름: 무음 트림 외에 **가장 센 트랜지언트 직전부터 자르기**(뼈/살/던지기/짓누르기/붙잡기). 생성된 소리는 앞에 약한 소리가 0.1~0.35초 붙어 있어서, 자르지 않으면 VFX 임팩트보다 늦게 들림
- [x] `process_audio`: 무음 트림, 모노, 피크 -1dB 정규화, 끝 페이드아웃 30~200ms, 48kHz WAV
- [x] `Assets/08. Audio/Effect Audio/DeadCutscene/`에 복사. 임포트 설정 `preloadAudioData = true`, Decompress On Load
- [x] 탈락한 후보는 Assets 밖(audio-studio 출력 폴더)에 두고, 경로를 이 항목 아래에 기록 → 사용자가 들어보고 교체할 수 있게

## Phase 2 — 재생 컴포넌트
- [x] `Assets/02. Scripts/Cutscene/DeadCutsceneAudio.cs`(새 파일, UTF-8)
  ```csharp
  [Serializable] public struct Cue { public int frame; public AudioClip clip; [Range(0,1)] public float volume; }
  public PlayableDirector director;   // 비어 있으면 씬에서 찾음
  public float frameRate = 24f;
  public List<Cue> cues;
  AudioSource source;                 // 같은 오브젝트, 2D, PlayOneShot으로 레이어 동시 재생
  // Awake: source.volume = PlayerPrefs Volume.Master × Volume.SFX (기본 1)
  // Update: 이전 프레임 시간 < cue 시간 <= 현재 director.time 이면 PlayOneShot. 시간이 뒤로 가면(리플레이) 이전 시간 리셋
  ```
- [x] 검증: 컴파일, 콘솔 확인

## Phase 3 — 프리팹 + 씬 배치 + 리빌드 연동
- [x] `Assets/07. Prefabs/Sound/DeadCutsceneAudio.prefab`: AudioSource(playOnAwake 끔, spatialBlend 0) + `DeadCutsceneAudio` + 위 큐 리스트 연결
- [x] `Deadcutscene.unity`에 프리팹 인스턴스 배치, 저장
- [x] `DeadCutsceneSetupEditor.BuildDeadCutscene()`: 씬 구성 마지막에 프리팹을 `PrefabUtility.InstantiatePrefab`으로 배치하는 코드 추가(프리팹이 없으면 건너뜀)
- [x] 검증: 플레이에서 사망 → 컷씬 재생 중 각 큐가 정해진 프레임에 재생되는지 로그/AudioSource 상태로 확인, 콘솔 에러 없음.
  - 볼륨 0 테스트는 따로 하지 않음. 저장된 Master 0.143이 `source.volume`에 그대로 들어간 것으로 PlayerPrefs 적용을 확인함.
  - 레이어 3개가 겹치는 프레임은 피크가 겹치면 출력이 클리핑될 수 있음. 큐 볼륨을 0.55~1.0으로 낮춰 두었고, 청취 후 조정 필요.

## 결정 사항
- 0~1.6초: 마리오 발소리 + 거친 숨소리 추가. 숨소리는 0프레임부터 시작. 던전 앰비언스는 넣지 않음.
- 품질 판단은 사용자가 직접 청취해서 결정. Claude는 파형으로 1차 선별해 적용하고, 사운드별 후보 경로를 아래 표로 남김 → 사용자가 고르면 교체.

## 후보 목록
원본 후보 폴더: `C:\Users\tw.kim\Desktop\studios\audio-studio-mcp\outputs\` (파일명 `SFX_DC_<이름>_v1~v4.wav`, 옆에 프롬프트/시드 `.json`). 후처리본은 같은 폴더에 `SFX_DC_<이름>[_0N].wav`로 있음.
교체 방법: 원하는 후보 번호를 알려주면 같은 방식(트림/모노/정규화)으로 처리해 `Assets/08. Audio/Effect Audio/DeadCutscene/`의 같은 파일명으로 덮어씀(GUID 유지 → 프리팹 수정 불필요).

| ID | 적용한 후보 (자른 시작점) | 다른 후보 |
|---|---|---|
| Footsteps | (큐 제거 — Breath3B에 발소리 포함. 파일은 남겨 둠) | v1~v4 |
| Breath | **Breath3B_v2_slow** (0~1.6초, 0.85배속) — 사용자 청취로 선택. 발소리+숨소리 한 클립 | 1차 Breath_v1~4(기침), 2차 Breath2*(이상한 소리), 3차 Breath3*(개 헐떡임), 4차 Breath4D/E* |
| Grab | v3 (0.325초~) | v1 (v2, v4는 끝에 큰 소리가 있음) |
| Swing_01 / 02 | v4 / v1 | v2, v3 |
| BoneCrack_01 / 02 / 03 | v3 / v1 / v2 | v4 |
| FleshSmash_01 / 02 / 03 | v1 / v3 / v4 | v2 |
| BloodSplat_01 / 02 / 03 | v2 / v3 / v4 | v1 |
| ThrowSkid | v2 (0.355초~) | v1, v3, v4 |
| FinalCrush | v2 (0.085초~) | v4, v1, v3 (v3은 리듬처럼 반복되는 경향) |
| BloodOoze | v1 | v4, v2, v3 |

## 큐 (프리팹에 저장, 인스펙터에서 조정 가능)
※ 실제 프리팹 값 = 아래 값 × 0.35. 54·71·88·110·156프레임에 Punch_01(1.0)·Punch_02(1.0) 추가.

| 프레임 | 클립 (볼륨) |
|---|---|
| 0 | Breath (1.0) — 발소리 포함 |
| 40 | Grab (0.8) |
| 50 / 54 | Swing_01 (0.5) / BoneCrack_01 (0.75), FleshSmash_01 (0.8), BloodSplat_01 (0.55) |
| 68 / 71 | Swing_02 (0.55) / BoneCrack_02 (0.85), FleshSmash_02 (0.9), BloodSplat_02 (0.6) |
| 84 / 88 | Swing_01 (0.6) / BoneCrack_03 (0.95), FleshSmash_03 (1.0), BloodSplat_03 (0.7) |
| 110 | ThrowSkid (0.9), BloodSplat_01 (0.55) |
| 156 | FinalCrush (1.0), BoneCrack_02 (0.8), BloodSplat_02 (0.8) |
| 162 | BloodOoze (0.6) |

## 기타
- 펀치 레이어 적용(사용자 지정: `SFX_DC_Punch_v1` + `SFX_DC_Punch2_v1` 동시 재생): 트랜지언트 정렬본(`_prep`, 0.5초)을 `SFX_DC_Punch_01.wav`/`SFX_DC_Punch_02.wav`로 추가하고 54·71·88·110·156프레임에 둘 다 큐로 넣음(+10, 총 30개). 합산 피크가 최대 2.72라 **전체 큐 볼륨 ×0.35**(약 -9dB, 상대 균형 유지) → 볼륨 최대 기준 임팩트 피크 0.78~0.95로 클리핑 없음. 아래 큐 표의 볼륨은 ×0.35 이전 값.
- 타격감 보강(사용자 피드백: 때리는 느낌이 약함): 원인 ① 고음 위주로 골라서 저음 펀치(무게)가 없음(뼈/살/피 레이어의 200Hz 이하 비중 0.06~0.19) ② **레이어 합산 클리핑**: 내려침 #3 믹스 피크 1.62(볼륨 최대 기준, 1.0 넘으면 Unity 출력 클리핑 → 트랜지언트가 뭉개짐). 펀치 레이어 후보: 생성 P1~4/Q1~4(`SFX_DC_Punch*_v*_prep.wav`, 트랜지언트 정렬 0.5초) + 합성 서브(`SFX_DC_SubPunch.wav`, 클릭 + 150→45Hz 스윕, 상승 5ms). 청취용: `outputs\SFX_DC_Slam_AUDITION.wav`(내려침 #3 재현, 순서 NOW P1~P4 Q1~Q4 SUB P3+SUB Q4+SUB, 공통 게인 -8dB로 상대 크기 유지). 선택 대기. 적용 시 전체 큐 볼륨을 낮춰 최대 볼륨에서도 피크 1.0 이하로 맞출 예정.
- 숨소리 최종: 사용자가 `Breath3B_v2_slow` 선택 → `SFX_DC_Breath.wav`에 덮어씀(GUID 유지), 발소리가 포함된 클립이라 Footsteps 큐 제거(총 20개), 큐 볼륨 1.0(RMS 0.079).
- 숨소리 4차(사용자 피드백: 3차가 나아졌지만 개 헐떡임 같음): 사람 달리기 호흡 특징(초당 약 2회, 깊은 가슴 호흡, 낮은 "하아" 날숨)을 프롬프트에 명시하고 negative에 `dog, dog panting, tongue, fast shallow panting` 추가. D(자연어)/E(라이브러리 태그) × 4. 후처리로 0.85배속(속도와 음높이 -2.8반음 동시 하강) 버전도 만듦(`*_slow.wav`). 청취용: `outputs\SFX_DC_Breath4_AUDITION.wav`(D1~E4, D1s~E4s), `outputs\SFX_DC_Breath3_SLOW_AUDITION.wav`(3차 A1s~C4s). 선택 대기, 현재 적용본은 여전히 Breath2B_v3.
- 숨소리 3차(사용자 피드백: 2차 Breath2B_v3도 이상한 소리): 원인 추정 ① negative의 `voice`가 숨소리(성도 소리)까지 억제 ② cfg 5 과도. → negative에서 `voice` 제거, cfg 3, 프롬프트 3종(A 라이브러리 태그 스타일, B 발소리+숨소리 한 클립, C 자연어) × 4. 지표 선별은 두 번 실패해서 **적용하지 않고 사용자 청취로 선택 대기**. 청취용: `outputs\SFX_DC_Breath3_AUDITION.wav`(A1~C4 순서, 각 2초 + 0.8초 무음). 현재 적용본은 여전히 Breath2B_v3.
- 숨소리 재생성(사용자 피드백: 기침처럼 들림): 프롬프트를 "부드럽고 연속적인 헐떡임"으로 바꾸고 negative에 `cough, throat clearing, grunt, choking` 추가, cfg 5. 후보 8개를 지표로 선별함 — 1차(기침 계열)는 크레스트 6~8 / 무음 비율 0.23~0.29 / 상승 40~50ms였고, 재생성분은 크레스트 3~5 / 무음 0.03~0.18 / 상승 110~335ms. 새 클립은 RMS가 약 2배라 큐 볼륨을 0.75 → 0.4로 낮춤.
- 플레이 테스트 후 `Assets/Fonts/NotoSansKR-VF SDF.asset`에 글리프 누적 diff가 생김 → 커밋하지 말 것(CLAUDE.md).
