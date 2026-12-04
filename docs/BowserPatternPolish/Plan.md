# 쿠파 패턴 다듬기 (상체 마스크 + 2D 카메라) — Plan

근거: `docs/BowserPatternPolish/Research.md`
상태: **구현 완료**

## 구현 현황 요약
- 완료: Phase 1(마스크·상체 레이어), Phase 2(펀치 상태), Phase 3(2D 카메라), Phase 4 슬램 높이(**1.5로 변경**), Phase 5.
- 취소: Phase 4 검정 배경. 사용자가 "밤으로 바꾸지 말 것"으로 취소했다. 대신 복도 위아래에 박스를 두는 방식을 사용자가 직접 진행 중이다.
- 계획과 달라진 점
  - `slamHeight` 3 → **1.5**. 3에서는 정점의 메시 윗면이 7.67로 천장 6.3을 넘었다. 1.5에서는 6.16~6.18이다.
  - `bossHeight` 인스펙터 값 대신 쿠파 `SkinnedMeshRenderer` bounds의 최댓값(`Boss.TopY()`)을 쓴다. 클립 자체 도약 때문에 정점 실측 높이가 4.68로, 고정 키 2.8과 맞지 않았다.
  - `UpdateBossFraming(Vector3 bossPos, float bossTopY, Vector3 playerPos, float ceilingY)`.
- 테스트 결과
  - Hold 중 base = Walk, 상체 = Punch. 0.25초 동안 다리 회전 40°, 손 이동 0.095로 하체만 달린다. Body를 켠 상태로 어색함이 없어 유지했다.
  - 3D 펀치: 가만히 있으면 피격(10), 점프·레인 이동이면 회피.
  - 2D 슬램: 가만히 있으면 피격(10), 착지 순간 점프하면 회피.
  - 2D 카메라: 거리 3이면 시야 Z [−13.5, −1.67], 5.1이면 [−15.6, −1.67]. 두 경우 모두 플레이어가 중앙보다 왼쪽이다. 슬램 정점에서 화면 위쪽 끝은 6.27로 천장 6.3 이하다.
- 발견 사항 (미처리)
  - `Ceiling_Vault_0`(Default 레이어, 카메라 쪽 아치)가 2D에서 화면 위쪽을 가린다. 2D에서는 "Right" 레이어만 컬링된다.
  - 카메라가 멀어지면 바닥 아래로 복도 바깥 영역이 보인다.

## 확정된 결정 (피드백 1차)
- "기존에 보이는 시간 유지" = 마리오 앞쪽으로 보이는 거리(기존 `vCam_2D` 기준 7.33유닛)를 보장한다.
- 2D 슬램 높이: **천장을 넘지 않는 범위에서** 카메라가 쿠파 높이까지 따라간다.

## 확정된 결정 (피드백 2차)
- `slamHeight`를 5에서 **3**으로(구현 시 1.5로 조정) 낮춰 쿠파가 천장 아래에 머물게 한다.
- **배경**: 씬 라이팅은 유지하고 배경(스카이박스가 보이던 부분)만 검정으로 한다. 카메라가 복도 밖을 비춰도 어색하지 않게 하기 위해서다.
  - 방법: 스카이박스 머티리얼은 그대로 두고 **Main Camera의 Background Type을 Solid Color(검정)**로 바꾼다.
  - 이유: GameScene의 환경광은 `Ambient Mode = Skybox`이고 반사도 스카이박스에서 가져온다(Research 5). 스카이박스 자체를 검정으로 바꾸면 환경광과 반사가 같이 어두워진다. 카메라 배경만 바꾸면 라이팅은 그대로 두고 화면에 보이는 하늘만 검정이 된다.

## 설계

### A. 3D 펀치: 상체만 때리고 하체는 달리기
```
Base Layer (전신)   : ... Walk (펀치 중에도 계속 재생)
UpperBody (Override, 마스크 = 상체, weight 1)
                    : Empty(기본, 모션 없음) ──Play──▶ Punch ──Exit Time 0.9, 0.25s──▶ Empty
```
- **AvatarMask** `Assets/04. Animations/Animator/Bowser_UpperBody.mask`(신규)
  - 켬: Body, Head, LeftArm, RightArm, LeftFingers, RightFingers, LeftHandIK, RightHandIK.
  - 끔: Root, LeftLeg, RightLeg, LeftFootIK, RightFootIK.
  - Body(골반·척추)는 일단 켠다. 펀치의 허리 비틀기를 살리기 위해서다. 하체와 어긋나 보이면 끈다(Research 위험 요소).
- **컨트롤러**
  - `UpperBody` 레이어를 추가한다. 마스크는 위 에셋, Override, weight 1.
  - 레이어 안 상태:
    - `Empty`(기본, 모션 없음)
    - `Punch`(Mutant Punch). Exit Time 0.9로 `Empty`에 0.25s 블렌드한다.
  - Base Layer의 `Punch` 상태와 전이는 **삭제**한다. 더 쓰지 않는다.
  - float 파라미터 `PunchSpeed`(기본 1)를 추가한다. UpperBody `Punch` 상태의 Speed Multiplier에 연결한다.
- **`BossPunch3DState`**
  - `Animator.Play("Punch", 1, 0f)`로 1번 레이어에서 재생한다. 레이어 인덱스는 `GetLayerIndex("UpperBody")`로 찾는다.
  - 속도 제어를 `Animator.speed`에서 `SetFloat("PunchSpeed", x)`로 바꾼다.
    - Windup 0.33, Hold 0, Strike 1, Exit 1.
  - 이렇게 하면 Hold에서 상체만 멈추고 하체 Walk는 계속 달린다.
- 2D 슬램(`JumpAttack`, 0번 레이어 전신)은 그대로 둔다. 이 동안 UpperBody는 `Empty` 상태라 영향이 없다.

### B. 2D 보스 카메라: 플레이어 중앙 이상 + 앞쪽 시야 유지
- `UpdateBossFraming`의 2D 계산을 아래처럼 바꾼다(Z축 기준, +Z가 앞).
```
기본 시야(vCam_2D)  : rightZ0 = vCam_2D.z + vCam_2D 화면 반폭(플레이어 레인 거리 기준)   // −1.67
왼쪽 끝            : leftZ  = 쿠파 Z − boss2DMarginZ                                 // 쿠파가 화면에 들어옴
오른쪽 끝          : rightZ = max(rightZ0, 2 × 플레이어 Z − leftZ)                   // 앞쪽 시야 유지 + 플레이어 ≤ 중앙
카메라 Z           : (leftZ + rightZ) / 2
카메라 거리(X)     : 플레이어 X + max(vCam_2D 거리, (rightZ − leftZ)/2 / (tan(FOV/2) × aspect))
```
- 오른쪽 끝을 기존 `vCam_2D`의 오른쪽 끝(−1.67)보다 안쪽으로 당기지 않는다. 따라서 앞에서 오는 오브젝트가 보이는 시간은 기존 이상이다.
- 플레이어는 항상 중앙이거나 중앙보다 왼쪽이다.
- 쿠파 거리별 결과(Research 표): 거리 3이면 카메라 거리 5.77, 5.1이면 6.79. 기존 `vCam_2D`는 4.64다.
- **높이 추적 (피드백 1차)**
```
화면 세로 반폭   : halfV = 카메라 거리 × tan(FOV/2)
쿠파 머리 높이   : bossTop = 쿠파 Y + bossHeight(인스펙터, 기본 2.8 = 모델 높이 실측 2.76)
목표 카메라 Y    : max(vCam_2D.y, bossTop + boss2DMarginY − halfV)       // 머리가 화면 안에
천장 제한        : min(위 값, groundY + ceilingY − halfV)                 // 화면 위쪽 끝이 천장(6.3)을 넘지 않음
                   단, 위 결과가 vCam_2D.y보다 낮으면 vCam_2D.y
적용             : 현재 Y → 목표 Y로 지수 보간 (boss2DFollowYSpeed, 기본 6). 급강하할 때 화면이 튀지 않도록
```
  - 쿠파 Y와 천장 높이는 `UpdateBossFraming`에 인자로 넘긴다(`Boss`에서 `transform.position.y`, `groundY + ceilingY`).
  - 거리 3일 때 halfV = 5.77 × tan30° ≈ 3.33이므로 카메라 Y 상한은 6.3 − 3.33 = 2.97이다. 이때 화면 아래쪽 끝은 −0.36이라 바닥(0)과 충격파가 계속 보인다.
- 새 인스펙터 값 (`CameraManager`): `bossHeight` 2.8, `boss2DMarginY` 0.5, `boss2DFollowYSpeed` 6. Z 여백은 기존 `boss2DMarginZ`(1.5)를 쓴다.

## 구현 단계

### Phase 1. 아바타 마스크 + 상체 레이어
- [x] `Bowser_UpperBody.mask` 생성(위 부위 설정).
- [x] `Bowser.controller`:
  - [x] `PunchSpeed` 파라미터 추가.
  - [x] `UpperBody` 레이어(마스크, Override, weight 1) 추가. 상태 `Empty`(기본)와 `Punch`(speedParameter = PunchSpeed, Exit Time 0.9 → Empty 0.25s)를 만든다.
  - [x] Base Layer의 `Punch` 상태 삭제.
- [x] 검증: 컨트롤러 구조를 eval로 확인한다(레이어 2개, 마스크 연결, Base Layer에 `Punch` 없음).

### Phase 2. 펀치 상태 수정
- [x] `BossPunch3DState.cs`: 레이어 1에서 재생하고 `PunchSpeed`로 속도를 제어한다.
- [x] 검증
  - [x] 컴파일 확인.
  - [x] 플레이: Hold 중 상체는 멈추고 하체는 달리는지 캡처로 확인한다.
  - [x] 기존 판정 테스트(가만히 있으면 피격 / 점프·레인 이동이면 회피)를 다시 통과하는지 확인한다.
  - [x] Body를 켰을 때 하체가 어색하면 끄고 다시 확인한 뒤 결과를 기록한다.

### Phase 3. 2D 카메라
- [x] `CameraManager.cs`(CP949/CRLF 유지): `UpdateBossFraming`의 2D 계산식을 교체한다.
- [x] 검증
  - [x] 2D 추격에서 거리 3과 5.1일 때 캡처한다. 플레이어가 중앙이거나 왼쪽인지, 화면 오른쪽 끝이 기존 `vCam_2D` 이상인지, 쿠파가 화면 안인지 확인한다.
  - [x] 2D 슬램 중 카메라가 쿠파 높이를 따라가고, 화면 위쪽 끝이 천장(6.3)을 넘지 않는지 캡처로 확인한다.
  - [x] 착지할 때 카메라가 바닥으로 돌아와 충격파가 보이는지 확인한다.

### Phase 4. 슬램 높이 (검정 배경 취소)
- [x] `BossBowser.prefab`: `slamHeight`를 3으로 바꾼다. → 최종 1.5. 씬 오버라이드가 없는지 확인하고, `Boss.cs` 기본값도 3으로 바꾼다.
  - [x] 검증: 2D 슬램 정점에서 쿠파 머리(발 3 + 키 2.76 + 클립 자체 도약)가 천장 6.3 아래인지 캡처로 확인한다. 넘으면 값을 더 낮추고 기록한다.
    - 3에서 7.67로 넘어서 1.5로 낮췄다(6.16~6.18).
- [ ] ~~`GameScene`의 Main Camera: Background Type을 Solid Color, 색 (0,0,0)으로 바꾼다. Additive로 열어 저장한다. Title은 건드리지 않는다.~~
  - 사용자 요청으로 취소.
  - [ ] ~~검증: 3D 복도 끝(기존 회색 하늘)이 검정인지 캡처로 확인한다. `RenderSettings.skybox`, ambient mode와 색, 라이팅 데이터에 diff가 없는지 git diff로 확인한다.~~

### Phase 5. 마무리
- [x] 콘솔 에러/경고 0.
  - 컴파일 에러 0. 남은 로그는 에디터 쪽뿐이다: 플레이 종료 시 씬 언로드·직렬화 경고와, 테스트 eval의 메인 스레드 타임아웃 1건.
- [x] Plan.md 상단에 구현 현황 요약.

## 의문점
- 없음.
