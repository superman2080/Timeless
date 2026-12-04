# 쿠파 패턴 보강 — Research

근거 기획서: `쿠파_보스_패턴_보강_기획서-v3.docx` (사용자 제공, 로컬)
이전 작업: `docs/BowserBoss/` (등장/추격/퇴장 FSM, 충돌·데미지 없음)

## 1. 기획서 요약

### 1-1. 체력 비례 시스템 (전투 상시)
- 플레이어 HP 비율에 따라 **등장 주기**와 **마리오와의 거리**를 계단식으로 조절. 회복하면 다시 완화(양방향).
- 인스펙터 노출: 최대 주기, 최소 주기, 최대 거리, 최소 거리, 변동 단위(n%), 최소주기체력.
- 계산: `100% ~ 최소주기체력` 구간을 변동 단위로 나눈 단계. 변동 단위만큼 HP가 줄 때마다 한 단계씩 최대→최소로 선형 감소. HP ≤ 최소주기체력이면 즉시 최소값(나누어떨어지지 않아도).
  - 예: 주기 12→4s, 거리 10→3, 단위 7%, 최소주기체력 30% → 10단계, 단계당 0.8s / 0.7유닛. 93% → 11.2s·9.3, 86% → 10.4s·8.6.
- 흐름: HP 변동 시 즉시 재계산 → 주기 만료 시 계산된 거리로 등장 → 활동 시간 종료 → 퇴장 패턴 → 퇴장 후 그 시점 HP 기준 다음 타이머.

### 1-2. 퇴장 패턴 (활동 유지 시간 종료 시, 현재 시점 판별)
- **3D**: 현재 라인에서 준비 동작(자세 낮춤, 팔 젖힘) + 공격 직선 라인 바닥에 경고 이펙트 → 인스펙터 n초 동안 추적 정지 → 전방으로 손 내지르기(공격 판정) → 화면 밖으로 퇴장.
  - 파훼: 점프(판정 높이 < 점프 정점) 또는 인접 라인 이동.
  - 판정은 손이 뻗는 활성 프레임에만. 준비/정지 구간엔 판정 없음.
- **2D**: 크게 도약 → n초 체공 → 수직 급강하 → 착지 순간 좌우 양방향 충격파 → 퇴장.
  - 착지 위치: 도약 시작 시점의 마리오와의 거리만큼 떨어진 곳.
  - 파훼: 지면을 따라 오는 충격파를 점프로 회피.
- **예외**: 퇴장 패턴 동안 시점 전환(3D↔2D) 금지.

## 2. 현재 코드 (확인한 사실)

### 2-1. 보스 FSM — `Assets/02. Scripts/Boss/`
| 파일 | 내용 |
|---|---|
| `Boss.cs` | MonoBehaviour. 인스펙터 값(`appearInterval`=30, `stayDuration`=10, `spawnZ`=-40, `chaseZ3D`=-14, `chaseZ2D`=-10.8, `exitZ`=-45, `enterSpeed`, `exitAccel`, `laneFollowSpeed`=4, 컷씬 값들). 상태 인스턴스 보유. `ChaseZ`(뷰별 Z), `SetPosition(y,z)`(X=플레이어X), `MoveTowardsZ(targetZ, speed, dt)`(X는 플레이어 X Lerp 추적, Z는 MoveTowards). `Update`에서 `Machine.Tick`. |
| `BossStateMachine.cs` | `Change`/`Tick`만 있는 순수 C# FSM. |
| `BossState.cs` | 상태 베이스. `Enter/Tick/Exit`, `UseUnscaledTime`. 주석: "공격 패턴 등 새 동작은 이 클래스를 상속해 상태로 추가". |
| `States/BossHiddenState.cs` | 모델 off, scaled 타이머가 `appearInterval` 넘으면 `Intro`(첫 회) / `Enter`. |
| `States/BossIntroState.cs` | 첫 등장 컷씬(timeScale 0, 낙하, 천장 이펙트, 착지 이펙트/쉐이크, Scream). 끝나면 `Chase`. |
| `States/BossEnterState.cs` | `spawnZ`에서 `ChaseZ`까지 달려옴 → `Chase`. |
| `States/BossChaseState.cs` | `ChaseZ` 유지 + 플레이어 X 추적. `stayDuration` 후 **`Exit`로 바로 전환** ← 퇴장 패턴 삽입 지점. |
| `States/BossExitState.cs` | -Z로 가속해 `exitZ`까지 → `SetBossCamera(None)` → `Hidden`. |

- 흐름: `Hidden →(Intro|Enter)→ Chase →(stayDuration)→ Exit → Hidden`.
- 인코딩: `Boss.cs`, `BossIntroState.cs`는 UTF-8. `BossState.cs`·`Chase/Enter/Exit/Hidden` 첫 줄 주석은 CP949 깨진 문자열이 섞여 있음(UTF-8로 읽을 때 일부 깨짐). 편집 시 인코딩 유지 주의.
- **보스에는 콜라이더/데미지가 전혀 없다** (`BowserBoss/Plan.md`: "충돌·데미지는 없다").
- 프리팹: `Assets/07. Prefabs/Boss/BossBowser.prefab`. `GameScene.unity`에 인스턴스, **씬 오버라이드 `appearInterval = 5`** (테스트용으로 보임).

### 2-2. 애니메이션 — `Assets/04. Animations/Animator/Bowser.controller`
- 상태: `Idle`(humanoid_idle.fbx), `Screaming`(Screaming.anim), `Walk`(Zombie_Running.anim). 파라미터: `Scream`(Trigger).
- 모델은 Humanoid 리그(`bowser_3d_model_Humanoid_Fixed.fbx` 계열) → Mixamo 등 Humanoid 클립 리타겟 가능.
- **준비 동작/손 내지르기/도약/착지 클립은 없다.**
- 사용자 제공 클립 `Assets/04. Animations/Vanguard By T. Choonyung_Jump Attack.fbx`를 확인했다(git 미추적, 새 파일).
  - FBX 안에 AnimationStack이 있다. 뼈 이름은 Mixamo(`mixamorig:Hips`)다.
  - meta 설정은 `animationType: 3`(Humanoid), `avatarSetup: 2`(Copy From Other Avatar)다.
  - 이 때문에 콘솔에 `Rig Error: Copied Avatar Rig Configuration mis-match. Transform 'Hips' for human bone 'Hips' not found`가 나고, **AnimationClip이 하나도 생성되지 않는다**(eval로 하위 에셋을 확인한 결과 `mixamorig:Hips` GameObject 1개뿐).
  - 해결: Create From This Model로 바꾼다. 프로젝트에 `Assets/04. Animations/Jump.fbx`(용도 미확인, 확인 필요)가 있다.

### 2-3. 카메라 — `CameraManager.cs`
- `SetBossCamera(BossCamMode, blend)`: `None / Intro / Chase`. Chase+3D면 `vCam_Boss3D`(위치 (0, 5.2, -17.5), pitch 28°), Chase+2D면 `vCam_2D`.
- 3D 보스 카메라 Z = -17.5. 플레이어 Z = -9. → **플레이어와 쿠파 거리가 8.5를 넘으면 쿠파가 카메라 뒤로 간다.** 현재 3D 추격 거리 = 5(-14), 2D = 1.8(-10.8, 2D 카메라 화면 안에 들도록 정한 값).
- 기획서 예시 최대 거리 10 은 현재 카메라 구도에서 화면 밖. → 질문 대상.

### 2-4. 플레이어 — `Assets/02. Scripts/Player/Player.cs` (CP949)
- 위치: `GameScene`의 Player Z = **-9** (고정), X = 레인.
- HP: `stat.HP`, `stat.MaxHP`(형태에 따라 변함). 비율은 `Mathf.InverseLerp(0, MaxHP, HP)` 형태로 이미 사용 중.
- 점프: `airTime` = 0.5s, `jumpCurve` 키 (0,0)(0.2,1.5)(0.5,1.5)(0.8,1.5)(1,0) → 0.1s~0.4s 동안 높이 1.5 유지. `IsJump` 공개. 점프 높이 배율 `StateMachine.Stats.jumpHeightMultiplier`.
- 콜라이더: CapsuleCollider **trigger**, 반지름 0.25, 높이 1.8, 중심 y 0.9. Rigidbody 있음(`InteractionObject` 요구).
- 피격 API: `Player.TakeHit(damage)` — 무적이면 무시, 형태/효과 `OnHit` 처리 후 `stat.TakeDamage`.
- 시점 전환: `CheckChangeView()`(HP 변경마다 호출) → `threshold2DView`(0.5)/`threshold3DView`(0.7) 기준 `SwitchView`. **이미 `StateMachine.Stats.lockView`(P스위치) 잠금이 있고, 잠금이 풀리는 순간 `CheckChangeView()`로 재검사**하는 로직이 `ApplyStats`에 있다. 퇴장 패턴 잠금도 같은 방식으로 끼울 수 있음.
- 2D에서는 플레이어가 마지막 레인 고정.

### 2-5. 데미지 처리 참고 — `Obstacles/Obstacle.cs`
- 피격 시: `CameraManager.FadeGlitch(0.5, 0.01, 0.2)` + `CameraShake(0.3, 5, 0.2, DECREMENT)` + `PlaySFX(hitSfx)` + `player.TakeHit(damageAmount)`(기본 10).
- 무적이면 넉백(장애물 튕김). 보스 공격에는 해당 없음.
- `Obstacle`은 `InteractionObject`(풀링·스크롤 이동 전제)라 보스 판정에 그대로 쓰기 부적합. 보스 판정은 별도 트리거 컴포넌트가 단순.

### 2-6. 이펙트/사운드
- `EffectType`: `NONE, DUST_EXPLOSION, TINY_EXPLOSION, FIRE_BUFF, CEILING_EXPLOSION` (`Datas/EffectDataSO.cs`) — `EffectPool.Get(type, pos, rot)`로 재생.
- `SfxType`에 보스용 `BOSS_ROAR`, `BOSS_CEILING_BREAK`, `BOSS_LANDING` 존재. 펀치/충격파 전용 음은 없음(`BOSS_LANDING` 재사용 가능).
- **바닥 경고 가이드, 충격파 이펙트 에셋은 없다.**

### 2-7. 레인
- `LaneManager.laneInterval` = 1 (레인 간 X 간격 1유닛). 3레인.

## 3. 영향 범위
- 수정: `Boss.cs`, `BossHiddenState.cs`(가변 주기), `BossChaseState.cs`(가변 거리 + 퇴장 패턴으로 분기), `BossEnterState.cs`(목표 Z), `Player.cs`(외부 시점 잠금), `Bowser.controller`(클립 추가 시), `BossBowser.prefab`(판정 콜라이더/경고 오브젝트), `EffectDataSO`/`EffectData.asset`(이펙트 추가 시), `AudioData.asset`(효과음 추가 시).
- 신규: 퇴장 패턴 상태 2개(3D/2D), 판정 트리거 컴포넌트.

## 4. 위험 요소
- 최대 거리 값이 카메라 구도(3D -17.5, 2D 화면 폭)를 벗어나면 쿠파가 안 보임.
- `ChaseZ`를 쓰는 곳(Intro 낙하 위치, Enter, Chase)이 거리 기반으로 바뀌면 같이 맞춰야 함.
- 시점 잠금 해제 후 재검사를 빼먹으면 HP가 임계값을 넘었는데 시점이 안 바뀐 채 남음 (P스위치와 같은 문제, 같은 해법).
- 보스 판정 트리거 vs 플레이어 트리거: 둘 다 trigger면 한쪽에 Rigidbody가 있어야 이벤트 발생 — 플레이어에 Rigidbody 있음 → OK.
- `Player.cs`는 CP949 — 편집 시 인코딩 유지.
- Intro 컷씬(timeScale 0) 중엔 HP가 안 변하므로 잠금 충돌 없음.
