# 쿠파 패턴 보강 — Plan

근거: `docs/BowserPattern/Research.md`, 기획서 `쿠파_보스_패턴_보강_기획서-v3.docx`
상태: **구현 완료** (2026-12-04)

## 구현 현황
- **완료**: Phase 0~9 전 항목. 미완료 없음.
- 컴파일 에러 0, 경고 0. 플레이 중 새로 생긴 에러 0.
- 플레이 검증 결과 (eval로 상황을 만든 뒤 데미지 로그로 확인):
  | 시나리오 | 결과 |
  |---|---|
  | 3D 펀치, 가만히 있음 | 피격 1회(10) |
  | 3D 펀치, Strike 직전 점프 | 회피(0) |
  | 3D 펀치, Hold 중 옆 레인 이동 | 회피(0) |
  | 2D 슬램, 가만히 있음 | 충격파 피격 1회(10) |
  | 2D 슬램, 착지 순간 점프 | 회피(0) |
  | 3D 펀치 중 HP를 30%로 내림 | 패턴 끝까지 3D 유지, Exit 진입 즉시 2D 전환 |
  | 스타(무적) 중 3D 펀치 | 무시(0) |
  | 첫 등장 | `firstAppearDelay` 5s에 Intro 컷씬, 이후 HP 거리로 추격 |
  | HP 공식 | 100/93/86/30/10% → 12/11.2/10.4/4/4s, 10/9.3/8.6/3/3 (기획서 예시와 일치) |
- 화면 캡처: 3D 거리 8.6/3, 2D 거리 8.6/3, 펀치 경고, 충격파를 캡처해 확인했다. 캡처 파일은 프로젝트에서 삭제했다.
- 계획과 달라진 점 (각 항목 아래에 메모):
  - **판정 방식**: trigger 콜백 대신 `FixedUpdate`에서 `OverlapBox`로 판정한다(Phase 4 메모).
  - **XZ 루트 모션**: Bake Into Pose를 하지 않는다(Phase 0 메모).
  - **데미지 값 위치**: `punchDamage`, `shockwaveDamage`를 `Boss`에 두지 않았다. 각 `BossHitbox.damage`(펀치는 BossBowser의 `PunchHitbox`, 충격파는 `BossShockwave.prefab`)에서 조절한다.
  - **카메라 필드**: `boss2DMinDistX`는 만들지 않았다. 최소 거리로 `vCam_2D`의 X를 그대로 쓴다.
- **확인이 필요한 점 (사용자 판단)**:
  - 3D 거리 3(HP 30% 이하)에서 쿠파 머리가 마리오 하반신을 가린다. 카메라 Y를 올리거나 `CameraManager.boss3DCamOffsetZ`를 조정해야 할 수 있다.
  - `Assets/Fonts/NotoSansKR-VF SDF.asset`의 diff는 플레이 중 글리프가 쌓인 것이다. 커밋하지 말 것. `Gm_Obstacle_SpikeRock.prefab`은 줄바꿈만 다르고 내용 diff는 없다.

## 확정된 결정 (질문 1차)
- **거리**: 기획서대로 거리 값은 하나만 둔다. 카메라가 쿠파를 따라간다.
  - 3D: `vCam_Boss3D`가 쿠파 뒤에서 Z를 따라간다.
  - 2D: **`vCam_Boss2D`를 새로 둔다.** 쿠파와 마리오의 중간 Z에 두고, 둘이 멀면 옆(+X)으로 물러나 한 화면에 담는다.
- **3D 손 내지르기**: 레인 직선 판정을 쓴다. 바닥 경고 범위가 곧 판정 범위다.
- **애니메이션**: 클립은 사용자가 제공한다.
- **경고 이펙트**: 반투명 빨간 Box로 레인 전체를 덮는다.
- **충격파**: `Assets/07. Prefabs/Obstacle3D/Gm_Obstacle_SpikeRock.prefab`의 모델(`ShockwaveSpikeRock`)을 Y축으로 납작하게 줄여 쓴다. Unity에서 스케일만 줄이고, Blender 사본은 만들지 않는다. 형태가 어색할 때만 Blender로 만든다.
- **퇴장**: 공격과 후딜레이가 끝나면 기존 `BossExitState`(-Z 가속 퇴장)를 재사용한다.

## 확정된 결정 (피드백 2차)
- **충격파**: 납작한 SpikeRock**만** 쓴다. Laser는 쓰지 않는다.
- **애니메이션 클립**: `Assets/04. Animations/Vanguard By T. Choonyung_Jump Attack.fbx`를 쓴다.
  - **현재 클립이 임포트되지 않는다.** Rig이 "Copy From Other Avatar(쿠파)"로 설정돼 있는데 FBX 뼈 이름이 Mixamo(`mixamorig:Hips`)라서 콘솔에 `Rig Error: Copied Avatar Rig Configuration mis-match ... 'Hips' not found`가 나고, 그 결과 AnimationClip이 0개다.
  - 해결: Rig을 **Humanoid / Create From This Model**로 바꾼다. Humanoid는 리타겟되므로 쿠파 아바타로 재생할 수 있다.
- **등장 시점은 모두 인스펙터로 조절한다.**
  - 첫 등장: `firstAppearDelay`(기본 **5s**)를 따로 둔다. HP와 상관없다.
  - 이후 등장: HP 비례 `maxInterval` / `minInterval`.
- **충격파 도달 시간**: 착지점에서 마리오까지 **0.3초**에 도달한다(3차에서 변경). 마리오가 최고 높이를 유지하는 0.3초에 맞춘 값이다.
  - 인스펙터 `shockwaveTravelTime` = 0.3.
  - 속도는 생성할 때 `|착지 Z − 플레이어 Z| / shockwaveTravelTime`으로 계산한다. 거리가 달라도 회피 타이밍은 항상 같다.
- **3D 손 내지르기 클립** (3차): `Assets/04. Animations/Vanguard By T. Choonyung_Mutant Punch.fbx`를 쓴다.
  - 이미 Humanoid / Create From This Model로 정상 임포트돼 있다. 클립 이름 `mixamo.com`, 길이 1.1s, 30fps.
- **3D 카메라 거리**: 계획대로 둔다. 쿠파를 따라가고, 거리 10이면 카메라와 마리오 사이가 13.5가 된다.

## 설계 요약

```
Hidden ─(CurrentInterval)─▶ Intro|Enter ─▶ Chase ─(stayDuration)─┬─ 3D ─▶ Punch3D ─┐
   ▲                                                             └─ 2D ─▶ Slam2D ──┴─▶ Exit ─▶ Hidden
   └──────────────────────────────────────────────────────────────────────────────────────┘
                                              (Punch3D/Slam2D 동안 시점 전환 잠금)
```

### HP 비례 계산 (`Boss`)
```
hp% = HP / MaxHP × 100
hp% ≤ minHpPercent        → t = 1
그 외  step = floor((100 − hp%) / stepPercent)
       t = min(1, step × stepPercent / (100 − minHpPercent))
CurrentInterval = Lerp(maxInterval, minInterval, t)
CurrentDistance = Lerp(maxDistance, minDistance, t)
ChaseZ          = 플레이어 Z − CurrentDistance
```
- 기획서 예시를 검산했다. 12→4s, 10→3, 단위 7%, 최소 30%에서 93%는 step 1, t 0.1로 11.2s·9.3이 된다.
- 매 프레임 계산한다. HP가 바뀌면 바로 반영된다.
  - Hidden 타이머는 매 Tick마다 현재 주기와 비교한다.
  - Chase는 매 Tick마다 현재 거리를 목표로 이동한다(기존 `MoveTowardsZ`).
- MaxHP가 바뀌어도(슈퍼버섯 등) 비율로 계산하므로 문제없다.

### 공격 판정 (`BossHitbox`, 신규)
- trigger 콜라이더에 붙인다. `OnTriggerEnter`에서 `Player`를 찾으면 피격을 한 번만 처리하고, 활성화될 때마다 다시 처리할 수 있게 된다.
- 피격 처리는 `Obstacle`과 같다: `FadeGlitch` + `CameraShake` + `hitSfx` + `player.TakeHit(damage)`. 무적이면 `TakeHit`이 무시한다.
- 점프로 피하는 판정은 기획서대로 **콜라이더 높이**로 처리한다. `IsJump` 검사는 쓰지 않는다.
  - 점프 정점에서 발 높이는 1.5이므로 판정 윗면은 **1.2**로 둔다.

### 3D: `BossPunch3DState` (신규)
| 단계 | 동작 |
|---|---|
| Windup (`punchWindupTime`) | `Punch` 상태(Mutant Punch)를 처음부터 재생한다. 경고 Box를 켜고 점멸시킨다. 쿠파는 계속 X를 추적하고 경고 Box도 같이 따라간다 |
| Hold (`punchHoldTime` = 기획서 n초, 기본 0.8s) | 클립이 팔을 젖힌 프레임(`punchCockNormalizedTime`)에 오면 `Animator.speed = 0`으로 멈춘다. 추적을 멈춘다. X를 가장 가까운 레인에 스냅하고 Z를 고정한다. 경고는 유지한다 |
| Strike (`punchActiveTime` 0.15s) | `Animator.speed = 1`로 되돌리고 `punchSfx`를 재생한다. 판정 Box를 켠다. 경고는 끈다 |
| Recover (`punchRecoverTime` 0.4s) | 판정을 끈다. 끝나면 `ExitState`로 넘어간다 |
- 경고 Box와 판정 Box는 `BossBowser` 프리팹의 자식으로 둔다. 둘 다 쿠파 Z에서 `플레이어 Z + punchReachExtra`(기본 3)까지 레인 하나 폭(0.9)으로 늘린다. 길이는 패턴에 들어갈 때 계산한다.
  - 경고 Box: 높이 0.05로 바닥에 깐다. 반투명 빨강 URP Unlit 머티리얼을 쓴다.
  - 판정 Box: 높이 0~1.2.
- 정지 구간(Windup, Hold)에는 판정이 없다. 기획서의 공정성 기준을 따른다.

### 2D: `BossSlam2DState` (신규)
| 단계 | 동작 |
|---|---|
| Crouch (`slamCrouchTime`) | `JumpAttack` 상태를 처음부터 재생한다. Z를 고정한다. 플레이어 Z가 고정이므로 시작할 때의 거리가 유지된다 |
| Rise (`slamRiseTime`) | `slamHeight`(기본 5)까지 EaseOut으로 오른다 |
| Hang (`slamHangTime` = 기획서 n초, 기본 0.6s) | 공중에서 정지한다. 클립이 정점 프레임(`slamApexNormalizedTime`)에 오면 `Animator.speed = 0`으로 멈춘다 |
| Fall | `Animator.speed = 1`로 되돌린다. `slamFallGravity`(기본 60)로 급강하한다 |
| Land | `slamSfx`(BOSS_LANDING)를 재생하고 카메라를 흔든다. 충격파 2개(+Z, −Z)를 생성한다 |
| Recover (`slamRecoverTime` 0.6s) | 끝나면 `ExitState`로 넘어간다 |
- **충격파 `BossShockwave`** (신규 스크립트 + `Assets/07. Prefabs/Boss/BossShockwave.prefab`)
  - 구성: 납작한 `ShockwaveSpikeRock` 모델 + BoxCollider trigger(높이 1.2) + `BossHitbox`.
  - 착지 지점에서 `dir × speed`로 바닥을 따라 이동한다. speed = 거리 / `shockwaveTravelTime`이고, 뒤쪽(−Z) 충격파도 같은 속도로 움직인다. 이동은 플레이어 기준 좌표로 하고 `mapSpeed`는 무시한다. `shockwaveLifetime`(기본 2s)이 지나면 Destroy한다.
  - 생성은 `Instantiate`로 한다. 패턴 한 번에 2개, 수 초 간격이라 풀은 쓰지 않는다.

### 시점 잠금 (`Player`)
- 기존 P스위치 잠금과 같은 방식이다.
  - `public void SetBossViewLock(bool locked)`를 추가한다.
  - 잠겨 있으면 `CheckChangeView`가 바로 return한다.
  - 잠금을 풀 때 `CheckChangeView()`로 다시 검사한다.
- 패턴 상태의 `Enter`에서 잠그고 `Exit`에서 푼다. 따라서 Exit(퇴장 이동)부터는 시점 전환이 허용된다.

### 카메라 (`CameraManager`)
- `UpdateBossFraming(float bossZ)`를 추가한다. `Boss.Update`에서 쿠파가 보이는 동안 매 프레임 호출한다.
  - 3D: `vCamBoss3D.z = bossZ + boss3DCamOffsetZ`(기본 −3.5 = 현재 −17.5 − (−14)).
  - 2D: `vCamBoss2D`를 아래처럼 놓는다.
    - z = (bossZ + playerZ) / 2
    - x = 플레이어 X + max(`boss2DMinDistX`, 필요 거리)
    - 필요 거리 = (|bossZ − playerZ| / 2 + `boss2DMarginZ`) / (tan(FOV/2) × aspect)
    - y와 회전은 `vCam_2D`와 같다.
- `ApplyPriorities`: Chase + 2D이면 `vCamBoss2D`를 20으로 둔다. 기존에는 `vCam_2D`를 그대로 썼다.
  - **이전 결정과 다르다.** 이전에는 "두 번째 등장 이후 2D: 카메라는 바꾸지 않는다"였는데, 이번 결정 때문에 2D에서도 등장할 때 보스 카메라로 블렌드된다.
- 2D 컬링(`Right` 레이어)은 메인 카메라 `cullingMask`에서 처리하므로 vCam을 추가해도 영향이 없다.

## 인스펙터 노출 (`Boss`)
- **제거**: `appearInterval`, `chaseZ3D`, `chaseZ2D`.
- **등장**: `firstAppearDelay` 5. 씬 오버라이드 `appearInterval = 5`는 이 값으로 옮긴다.
- **체력 비례**: `maxInterval` 12, `minInterval` 4, `maxDistance` 10, `minDistance` 3, `stepPercent` 7, `minHpPercent` 30.
- **3D 펀치**: `punchWindupTime`, `punchCockNormalizedTime`, `punchHoldTime`, `punchActiveTime`, `punchRecoverTime`, `punchReachExtra`, `punchDamage` 10, `punchSfx`, `punchWarning`(GameObject), `punchHitbox`(BoxCollider).
- **2D 슬램**: `slamCrouchTime`, `slamRiseTime`, `slamApexNormalizedTime`, `slamHeight`, `slamHangTime`, `slamFallGravity`, `slamRecoverTime`, `slamSfx`, `shockwavePrefab`, `shockwaveTravelTime` 0.3, `shockwaveLifetime`, `shockwaveDamage` 10.
- **카메라** (`CameraManager`): `vCamBoss2D`, `boss3DCamOffsetZ`, `boss2DMinDistX`, `boss2DMarginZ`.

---

## 구현 단계

### Phase 1. 체력 비례 주기·거리
- [x] `Boss.cs`: `firstAppearDelay`와 체력 비례 필드 6개를 추가하고 `appearInterval`/`chaseZ3D`/`chaseZ2D`를 제거한다. `PressureT()`, `CurrentInterval`, `CurrentDistance`를 추가하고 `ChaseZ`를 거리 기반으로 바꾼다.
- [x] `BossHiddenState.cs`: 첫 등장 전(`!introPlayed`)에는 `timer >= firstAppearDelay`, 이후에는 `timer >= boss.CurrentInterval`로 비교한다.
- [x] `GameScene`: 씬 오버라이드를 `firstAppearDelay = 5`로 옮긴다.
- [x] 검증: 컴파일. eval로 `PressureT`를 계산해 기획서 예시(100/93/86/30/10%)와 맞는지 확인한다.

### Phase 2. 카메라 추적
- [x] `GameScene`: `vCam_2D`를 복제해 `vCam_Boss2D`를 만든다(Priority 0). `CameraManager`에 연결한다.
  - 메모: 열려 있던 Title(저장 안 된 변경 있음)은 건드리지 않았다. GameScene만 Additive로 열어 작업하고 저장한 뒤 닫았다.
- [x] `CameraManager.cs`: `vCamBoss2D` 필드, `ApplyPriorities`의 2D 분기, `UpdateBossFraming(bossZ)`를 추가한다.
- [x] `Boss.cs`: 모델이 보이는 동안 `Update`에서 `UpdateBossFraming`을 호출한다.
  - 메모: 카메라가 맞추는 Z는 `framingZ`다. 상태마다 다르게 정한다.
    - Enter: 목표 ChaseZ. 카메라가 먼저 자리를 잡고 쿠파가 달려 들어온다.
    - Chase: 현재 Z.
    - 패턴: 고정.
    - Exit: 갱신하지 않는다. 카메라는 멈추고 쿠파가 화면 밖으로 나간다.
- [x] 검증: 플레이 중 HP를 eval로 바꿔 거리 10과 3에서 3D/2D 화면에 마리오와 쿠파가 모두 들어오는지 캡처로 확인한다.

### Phase 3. 시점 잠금
- [x] `Player.cs`(CP949 유지): `bossViewLocked` 필드와 `SetBossViewLock(bool)`을 추가하고 `CheckChangeView`에 가드를 넣는다.
- [x] 검증: 잠근 상태에서 HP를 임계값 아래로 내려도 전환되지 않고, 풀면 바로 전환되는지 확인한다.

### Phase 4. 공격 판정 컴포넌트
- [x] `Assets/02. Scripts/Boss/BossHitbox.cs` 신규(UTF-8): `damage`, `hitSfx`, `OnEnable`에서 1회 판정 리셋, `OnTriggerEnter`.
  - 메모: **`OnTriggerEnter`를 쓰지 않았다.** 처음에는 trigger로 구현했는데 플레이 중 같은 레인에서도 피격되지 않았다.
    - 원인: 플레이어 Rigidbody는 dynamic이고 제자리에서 `MovePosition`만 한다. 이 상태에서 잠들면, 새로 켜진 정적 trigger(판정 Box)와 겹쳐도 이벤트가 오지 않는다.
    - 해결: 켜져 있는 동안 `FixedUpdate`에서 `Physics.OverlapBoxNonAlloc`으로 검사한다. `RequireComponent`는 `BoxCollider`로 바꿨다.

### Phase 5. 3D 손 내지르기
- [x] `Assets/02. Scripts/Boss/States/BossPunch3DState.cs` 신규.
- [x] `Boss.cs`: 펀치 필드, `Punch3DState` 생성, 경고/판정 Box의 길이·위치를 맞추는 헬퍼 1개.
  - 메모: 헬퍼는 `StretchToPlayer`다. Box는 쿠파와 가장 가까운 레인(`NearestLaneX`) 위에 놓인다. `ClipLength`도 추가했다.
- [x] `Assets/06. Materials/`에 `M_BossWarning` 머티리얼을 만든다. URP Unlit, Transparent, 빨강 α 0.35.
- [x] `BossBowser.prefab`: 자식 `PunchWarning`(Cube, 콜라이더 제거, M_BossWarning, 비활성)과 `PunchHitbox`(BoxCollider trigger + BossHitbox, 비활성)를 추가하고 `Boss`에 연결한다.
- [x] 검증: 3D에서 Windup 경고, Hold 정지, Strike 판정이 순서대로 나오는지 본다. 그대로 있으면 피격, 점프하거나 옆 레인이면 회피인지 확인한다.

### Phase 6. 2D 점프 슬램 + 충격파
- [x] `Assets/02. Scripts/Boss/BossShockwave.cs` 신규: `Init(dir, speed, lifetime)`, 이동, 수명이 다하면 Destroy.
- [x] `Assets/07. Prefabs/Boss/BossShockwave.prefab` 신규: `ShockwaveSpikeRock` 메시를 Y 스케일로 납작하게 해 높이 약 1.0으로 맞춘다. BoxCollider trigger(높이 1.2), `BossHitbox`, `BossShockwave`를 붙인다.
- [x] `Assets/02. Scripts/Boss/States/BossSlam2DState.cs` 신규.
- [x] `Boss.cs`: 슬램 필드와 `Slam2DState` 생성을 추가한다.
- [x] 검증: 2D에서 도약, 체공, 낙하, 충격파 2개 생성이 순서대로 나오는지 본다. 가만히 있으면 피격, 점프하면 회피인지 확인한다.

### Phase 7. 패턴 연결 + 잠금
- [x] `BossChaseState.cs`: `stayDuration`이 끝나면 뷰에 따라 `Punch3DState`/`Slam2DState`로 넘어간다.
- [x] 두 패턴 상태의 `Enter`/`Exit`에서 `player.SetBossViewLock(true/false)`를 호출한다.
- [x] 검증: 패턴 중 HP를 eval로 임계값 아래로 내렸을 때 패턴이 끝날 때까지 전환되지 않고, Exit에 들어가면 전환되는지 확인한다.

### Phase 0. Jump Attack 클립 임포트 (가장 먼저)
- [x] `Vanguard By T. Choonyung_Jump Attack.fbx` Rig 설정을 Humanoid / Create From This Model로 바꾸고 다시 임포트한다. Rig Error가 사라지고 클립이 생겼는지 확인한다.
- [x] 클립 설정(Jump Attack, Mutant Punch 둘 다): Root Transform Rotation, Position Y, Position XZ를 Bake Into Pose로 둔다. 높이와 이동은 코드가 담당한다.
  - 메모: **XZ는 굽지 않았다.** Jump Attack은 루트가 앞으로 2.2만큼 이동하는데, 굽으면 모델이 앞으로 밀려 나간다. 굽지 않으면 이 이동이 루트 모션으로 빠지고, BossBowser의 `Apply Root Motion`이 꺼져 있어 버려진다. 그래서 쿠파는 제자리에 있다.
  - 메모: 클립 이름을 `Bowser_JumpAttack`(3.8s), `Bowser_MutantPunch`(1.1s)로 정했다.
- [x] Mutant Punch를 재생해 팔을 젖히는 시점과 내지르는 시점을 측정한다. 그 값으로 `punchWindupTime`, `punchCockNormalizedTime` 기본값을 정한다.
  - 측정: RightHandT.z 기준으로 0.2s에 가장 뒤(−0.26), 0.4s에 가장 앞(0.47)이다.
  - 적용: `punchCockNormalizedTime` = 0.18, `punchActiveTime` = 0.2(팔을 뻗는 구간), `punchWindupTime` = 0.6. Windup 동안 0.2s 분량을 재생하도록 클립 속도를 0.33으로 늦춘다.
- [x] 클립을 쿠파에 재생해 웅크림·도약·정점·착지 구간의 시간을 측정한다. 그 값으로 `slamCrouchTime`, `slamRiseTime`, `slamApexNormalizedTime` 기본값을 정하고 이 문서에 기록한다.
  - 측정(RootT.y): 웅크림 0~0.5s(최저 0.62), 도약 0.5~1.0s, 정점 1.0s(2.58), 착지 1.6~1.7s(최저 0.48), 이후 3.8s까지 일어선다.
  - 적용: `slamCrouchTime` = 0.5, `slamRiseTime` = 0.5, `slamApexNormalizedTime` = 0.263, `slamLandNormalizedTime` = 0.434(신규). 낙하 중에는 착지 프레임에 맞춰 클립 속도를 계산한다.

### Phase 8. 애니메이터
- [x] `Bowser.controller`: `JumpAttack` 상태(Jump Attack 클립)를 추가한다. 코드에서 `Animator.Play`로 진입하고, 끝나면 Exit Time으로 `Walk`에 복귀한다.
- [x] `Punch` 상태(Mutant Punch 클립)를 추가한다. 코드에서 `Animator.Play`로 진입하고, 끝나면 Exit Time으로 `Walk`에 복귀한다.

### Phase 9. 최종 검증
- [x] 콘솔 에러 0. 새 경고 0.
- [x] 첫 등장(Intro 컷씬)과 이후 등장(Enter)이 모두 거리 기반 위치로 정상 동작하는지 확인한다.
- [x] 스타(무적) 상태에서 판정이 무시되는지 확인한다.
- [x] Plan.md 상단에 구현 현황을 요약한다.

---

## 남은 의문점
- 3D 최소 거리에서 쿠파가 마리오를 가리는 문제를 조정할지 (구현 현황의 "확인이 필요한 점" 참고).
