# 쿠파 패턴 다듬기 (상체 마스크 + 2D 카메라) — Research

선행 작업: `docs/BowserPattern/` (구현 완료)

## 요청
1. 3D 펀치 중 쿠파 **상체는 Mutant Punch, 하체는 달리기(Walk)를 유지**한다. 아바타 마스크를 쓴다.
2. 2D 보스 카메라에서 **플레이어가 최소한 화면 중앙**에 있어야 앞(+Z)에서 오는 아이템과 장애물이 보인다. **기존에 앞이 보이던 시간은 유지하고**, 카메라만 멀리 떨어뜨린다.

## 1. 애니메이터 현재 상태 — `Assets/04. Animations/Animator/Bowser.controller`
- 레이어는 `Base Layer` 하나다. 마스크 없음, Override.
- 상태: `Idle`, `Screaming`, `Walk`(Zombie_Running), `Punch`(Bowser_MutantPunch, Exit Time 0.9 → Walk), `JumpAttack`(Bowser_JumpAttack, Exit Time 0.7 → Walk).
- 프로젝트에 `.mask`(AvatarMask) 에셋이 없다.
- 쿠파 모델과 두 클립은 모두 Humanoid다. 따라서 Humanoid 부위 단위(`AvatarMaskBodyPart`) 마스크를 쓸 수 있다.

### 펀치 코드 — `States/BossPunch3DState.cs`
- `Animator.Play("Punch", 0, 0f)`로 **0번 레이어**에서 재생한다.
- 재생 속도는 **`Animator.speed`**(전역)로 조절한다.
  - Windup: 팔을 젖힌 프레임까지 늦춰 재생한다(0.33).
  - Hold: 0으로 멈춘다.
  - Strike: 1로 되돌린다.
  - Exit: 1로 되돌린다.
- **위험**: `Animator.speed`는 모든 레이어에 적용된다. 펀치를 상체 레이어로 옮겨도 Hold에서 0으로 멈추면 하체 Walk도 멈춘다. 따라서 상체 상태에만 적용되는 **상태 속도 파라미터**(`AnimatorState.speedParameter`)로 바꿔야 한다.
- `BossSlam2DState`(2D)는 전신 동작이다. 계속 0번 레이어와 `Animator.speed`를 써도 된다. 이 동안 상체 레이어는 비어 있어야 한다.
- `BossIntroState`는 0번 레이어의 Idle → Screaming → Walk를 사용한다(`IsBlendingToWalk`가 0번 레이어를 검사). 상체 레이어를 추가해도 영향이 없다.

## 2. 2D 보스 카메라 현재 상태 — `CameraManager.UpdateBossFraming`
- `vCamBoss2D`: z = (쿠파 Z + 플레이어 Z) / 2, x = max(`vCam_2D`.x, 플레이어 X + 필요 거리).
  - 필요 거리 = (|Δz|/2 + `boss2DMarginZ` 1.5) / (tan(FOV/2) × aspect).
- 결과적으로 **플레이어가 항상 화면 오른쪽**(+Z 쪽 가장자리에서 여백 1.5)에 놓인다. 앞에서 오는 오브젝트가 거의 보이지 않는다. (`BowserPattern` 캡처 `cap_2d_far/near`에서 마리오가 오른쪽 끝에 있음)

### 기존 2D 카메라(`vCam_2D`) 시야 (씬 값으로 계산)
- 위치 (5.64, 0.6, −6.43), 회전 Y −90°(−X 방향을 봄), 수직 FOV 60°, 화면 16:9.
- 2D에서 플레이어는 마지막 레인(X = 1)에 있다. 카메라와의 거리는 4.64다.
- 화면 가로 반폭 = 4.64 × tan30° × 1.778 ≈ **4.76** → 보이는 Z 범위 **−11.19 ~ −1.67**.
- 플레이어 Z는 −9다. 따라서 **앞으로 7.33유닛**(오른쪽 끝 −1.67까지), **뒤로 2.19유닛**이 보인다. 플레이어는 이미 중앙(−6.43)보다 왼쪽에 있다.
- "기존에 보이는 시간" = 앞쪽 7.33유닛 ÷ `mapSpeed`. 월드는 `mapSpeed`로 흘러오므로, **화면 오른쪽 끝 Z(−1.67)를 유지**하면 앞쪽 오브젝트가 보이는 시간이 그대로 유지된다.

### 쿠파 거리별 계산 (오른쪽 끝 고정, 왼쪽 끝 = 쿠파 Z − 1.5)
| 쿠파 거리 | 왼쪽 끝 | 오른쪽 끝 | 화면 중앙 | 플레이어 위치 | 카메라 거리(X) |
|---|---|---|---|---|---|
| 3 (HP ≤30%) | −13.5 | −1.67 | −7.59 | 중앙보다 왼쪽 ✓ | 5.77 |
| 5.1 (HP 50%, 2D 진입 직후 최대) | −15.6 | −1.67 | −8.64 | 중앙보다 왼쪽 ✓ | 6.79 |
| 8.6 (P스위치로 2D 고정, HP 80%) | −19.1 | −1.67 | −10.4 | **중앙보다 오른쪽** ✗ | 8.5 |
- 거리가 대략 7.3을 넘으면 오른쪽 끝을 고정한 채로는 플레이어가 중앙보다 오른쪽에 놓인다. 이때는 오른쪽 끝을 더 밀어(중앙 = 플레이어 Z) 조건을 지킨다. 앞쪽이 더 많이 보이게 된다.
- 일반 진행에서는 2D가 HP 50% 이하에서만 시작되므로 거리 ≤ 5.1이다. 거리 > 7.3은 P스위치(시점 잠금) 같은 예외 상황에서만 생긴다.

## 3. 영향 범위
- `Bowser.controller`: 레이어 추가, 상태 속도 파라미터 추가.
- 신규 `AvatarMask` 에셋.
- `BossPunch3DState.cs`: 레이어 인덱스, 속도 제어 방식.
- `CameraManager.cs`(CP949, CRLF 유지): `UpdateBossFraming`의 2D 계산식.
- 영향 없음: `BossSlam2DState`, `BossIntroState`, 3D 카메라.

## 4. 위험 요소
- Humanoid 마스크의 `Body` 부위에 골반(Hips)이 포함된다. Body를 켜면 펀치의 허리 비틀기가 들어가지만, 달리기 하체와 골반 회전이 어긋날 수 있다. 눈으로 확인한 뒤 결정해야 한다.
- 상체 레이어를 Empty 상태(모션 없음)로 두면 하위 레이어가 그대로 보인다. 다만 Punch → Empty 전환을 블렌드하지 않으면 상체가 튄다.
- 2D 카메라가 멀어지면 같은 픽셀화 강도에서 캐릭터가 작아져 덜 또렷해진다(카메라 거리 4.64 → 최대 약 6.8, 일반 진행 기준).

## 5. 배경/라이팅 — `GameScene.unity` (피드백 2차)
- `RenderSettings`:
  - `m_SkyboxMaterial` = 내장 Default-Skybox(fileID 10304)
  - `m_AmbientMode: 0`(Skybox)
  - `m_DefaultReflectionMode: 0`(Skybox)
  - 라이팅 데이터 에셋 있음(`m_LightingDataAsset` guid 57a842…), 베이크 라이트맵 사용
- Main Camera: `m_ClearFlags: 1`(Skybox), 배경색 (0.19, 0.30, 0.47).
- 3D 캡처에서 복도 끝의 회색 영역이 스카이박스다(`BowserPattern` 캡처 `cap_3d_far`).
- 따라서 스카이박스 머티리얼을 바꾸면 환경광과 반사가 같이 바뀐다. 카메라 Clear Flags를 Solid Color로 바꾸면 라이팅에 영향이 없다.
- 쿠파 모델 실측 높이 2.76(SkinnedMeshRenderer bounds, 발 기준). 천장 `ceilingY` = 6.3.
