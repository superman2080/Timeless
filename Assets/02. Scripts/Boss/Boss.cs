using UnityEngine;

// 플레이어 뒤에서 일정 시간마다 등장해 추격하는 방해형 보스.
// Hidden → (첫 등장: Intro 컷씬 / 이후: Enter) → Chase → Exit → Hidden
public class Boss : MonoBehaviour
{
    [Header("Model")]
    [Tooltip("보이기/숨기기 대상 (Animator 포함 모델)")]
    public GameObject model;

    [Header("Timing")]
    [Tooltip("첫 등장까지 시간(초). 게임 시작부터 센다. HP와 무관")]
    [Min(0f)] public float firstAppearDelay = 5f;
    [Tooltip("추격 유지 시간(초). 끝나면 퇴장 패턴(3D 펀치 / 2D 슬램)")]
    [Min(0f)] public float stayDuration = 10f;

    [Header("HP Pressure (HP가 낮을수록 자주, 가까이)")]
    [Tooltip("HP 100%일 때 등장 간격(초). 퇴장이 끝나면 다시 센다")]
    [Min(0f)] public float maxInterval = 12f;
    [Tooltip("최저 HP 구간 등장 간격(초)")]
    [Min(0f)] public float minInterval = 4f;
    [Tooltip("HP 100%일 때 마리오와의 거리(Z)")]
    [Min(0f)] public float maxDistance = 10f;
    [Tooltip("최저 HP 구간 마리오와의 거리(Z)")]
    [Min(0f)] public float minDistance = 3f;
    [Tooltip("한 단계 변동 HP 비율(%)")]
    [Range(0.1f, 100f)] public float stepPercent = 7f;
    [Tooltip("이 HP(%) 이하면 최소 주기/최소 거리")]
    [Range(0f, 99f)] public float minHpPercent = 30f;

    [Header("Intro Cutscene (게임당 1회, 게임 정지)")]
    [Tooltip("낙하 시작 높이 (지면 기준). 천장(ceilingY)보다 위에 둬야 천장을 뚫고 내려온다")]
    public float dropHeight = 9f;
    [Tooltip("천장 높이 (지면 기준). 보스 발이 이 높이를 지나는 순간 천장 이펙트를 생성")]
    public float ceilingY = 6.3f;
    public EffectType ceilingEffect = EffectType.CEILING_EXPLOSION;
    [Tooltip("천장을 깨고 나올 때 재생할 효과음")]
    public SfxType ceilingSfx = SfxType.BOSS_CEILING_BREAK;
    [Tooltip("낙하 가속도")]
    public float fallGravity = 40f;
    [Tooltip("낙하 전 카메라를 먼저 보여 주는 시간(초)")]
    public float introLeadTime = 0.4f;
    [Tooltip("착지 후 Idle 유지 시간(초). 이후 Screaming → Walk (블렌드는 Bowser.controller 전이에서 설정)")]
    public float landIdleTime = 0.3f;
    [Tooltip("착지 후 Walk 전환을 기다리는 최대 시간(초). 애니 설정이 꼬여도 컷씬이 끝나도록 하는 안전장치")]
    public float maxLandHold = 6f;
    public EffectType landEffect = EffectType.FIRE_BUFF;
    [Tooltip("착지할 때 재생할 효과음")]
    public SfxType landSfx = SfxType.BOSS_LANDING;
    [Tooltip("울부짖을 때(Scream 트리거 시점) 재생할 효과음")]
    public SfxType roarSfx = SfxType.BOSS_ROAR;
    public float landShakeAmplitude = 3f;
    public float landShakeFrequency = 2f;
    public float landShakeDuration = 0.6f;

    [Header("Movement")]
    public float groundY = 0f;
    [Tooltip("두 번째 등장부터 달려 들어오기 시작하는 Z (플레이어 뒤, 화면 밖)")]
    public float spawnZ = -40f;
    [Tooltip("퇴장 완료 Z")]
    public float exitZ = -45f;
    public float enterSpeed = 15f;
    public float exitAccel = 20f;
    [Tooltip("플레이어 X 추적 속도 (Lerp 계수)")]
    public float laneFollowSpeed = 4f;

    [Header("Camera Blend")]
    public float chaseBlend = 1f;
    public float exitBlend = 1f;

    [Header("Exit Pattern 3D: 손 내지르기 (레인 직선 판정)")]
    [Tooltip("준비 동작 시간(초). 이 동안 클립이 팔을 젖힌 프레임까지 재생되고, 쿠파는 계속 레인을 추적")]
    [Min(0.01f)] public float punchWindupTime = 0.6f;
    [Tooltip("팔을 젖힌 프레임 (Mutant Punch 정규화 시간. 0.2s / 1.1s)")]
    [Range(0f, 1f)] public float punchCockNormalizedTime = 0.18f;
    [Tooltip("내지르기 직전 정지 시간(초, 기획서 n초). 추적 정지 + 경고 유지")]
    [Min(0f)] public float punchHoldTime = 0.8f;
    [Tooltip("공격 판정 유지 시간(초). 클립 0.2s→0.4s가 팔을 뻗는 구간")]
    [Min(0.01f)] public float punchActiveTime = 0.2f;
    [Tooltip("판정 후 퇴장까지 후딜레이(초)")]
    [Min(0f)] public float punchRecoverTime = 0.4f;
    [Tooltip("경고/판정이 플레이어 Z보다 더 앞으로 뻗는 길이")]
    public float punchReachExtra = 3f;
    [Tooltip("경고/판정 폭 (레인 간격 1 기준)")]
    public float punchWidth = 0.9f;
    [Tooltip("경고 점멸 주기(초)")]
    public float punchWarningBlink = 0.15f;
    public SfxType punchSfx = SfxType.BOSS_ROAR;
    [Tooltip("바닥 경고 Box (비활성으로 둠)")]
    public GameObject punchWarning;
    [Tooltip("판정 Box (BoxCollider trigger + BossHitbox, 비활성으로 둠)")]
    public BossHitbox punchHitbox;

    [Header("Exit Pattern 2D: 점프 슬램 + 충격파")]
    [Tooltip("웅크림 시간(초). Jump Attack 클립 0~0.5s")]
    [Min(0f)] public float slamCrouchTime = 0.5f;
    [Tooltip("도약 시간(초). 클립 0.5~1.0s")]
    [Min(0.01f)] public float slamRiseTime = 0.5f;
    [Tooltip("정점 프레임 (Jump Attack 정규화 시간. 1.0s / 3.8s)")]
    [Range(0f, 1f)] public float slamApexNormalizedTime = 0.263f;
    [Tooltip("착지 프레임 (정규화 시간. 1.65s / 3.8s). 낙하 동안 이 프레임에 맞춰 클립 속도 조절")]
    [Range(0f, 1f)] public float slamLandNormalizedTime = 0.434f;
    [Tooltip("도약 높이 (클립 자체 도약에 더해짐). 쿠파 머리가 천장(ceilingY) 아래에 머물도록")]
    public float slamHeight = 1.5f;
    [Tooltip("공중 정지 시간(초, 기획서 n초)")]
    [Min(0f)] public float slamHangTime = 0.6f;
    [Tooltip("낙하 가속도")]
    [Min(0.01f)] public float slamFallGravity = 60f;
    [Tooltip("착지 후 퇴장까지 후딜레이(초)")]
    [Min(0f)] public float slamRecoverTime = 0.6f;
    public SfxType slamSfx = SfxType.BOSS_LANDING;
    public float slamShakeAmplitude = 3f;
    public float slamShakeFrequency = 2f;
    public float slamShakeDuration = 0.5f;
    public BossShockwave shockwavePrefab;
    [Tooltip("충격파가 착지점에서 마리오까지 닿는 시간(초). 속도 = 거리 / 이 값")]
    [Min(0.01f)] public float shockwaveTravelTime = 0.3f;
    [Tooltip("충격파 수명(초)")]
    [Min(0.01f)] public float shockwaveLifetime = 2f;

    [HideInInspector] public bool introPlayed; // 씬 재로드 시 리셋 = 게임당 1회
    [HideInInspector] public float framingZ; // 보스 카메라가 맞출 쿠파 Z (Enter: 목표 Z, Chase: 현재 Z, 패턴: 고정)

    public BossStateMachine Machine { get; } = new();
    public BossHiddenState HiddenState { get; private set; }
    public BossIntroState IntroState { get; private set; }
    public BossEnterState EnterState { get; private set; }
    public BossChaseState ChaseState { get; private set; }
    public BossExitState ExitState { get; private set; }
    public BossPunch3DState Punch3DState { get; private set; }
    public BossSlam2DState Slam2DState { get; private set; }

    public Animator Animator { get; private set; }
    public Player Player => GameManager.Instance.player;

    public float CurrentInterval => Mathf.Lerp(maxInterval, minInterval, PressureT());
    public float CurrentDistance => Mathf.Lerp(maxDistance, minDistance, PressureT());
    public float ChaseZ => GameManager.Instance.player.transform.position.z - CurrentDistance;

    // 0(HP 100%) ~ 1(minHpPercent 이하). stepPercent 단위 계단식
    public float PressureT()
    {
        var stat = GameManager.Instance.player.stat;
        if (stat == null)
            return 0f;
        return PressureT(stat.HP / stat.MaxHP * 100f, stepPercent, minHpPercent);
    }

    public static float PressureT(float hpPercent, float stepPercent, float minHpPercent)
    {
        if (hpPercent <= minHpPercent)
            return 1f;
        float step = Mathf.Floor((100f - hpPercent) / stepPercent + 1e-4f); // 93% → 정확히 1단계 (부동소수 오차 보정)
        return Mathf.Min(1f, step * stepPercent / (100f - minHpPercent));
    }

    private Renderer[] modelRenderers;

    private void Start()
    {
        Animator = model.GetComponent<Animator>();
        modelRenderers = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        HiddenState = new BossHiddenState(this);
        IntroState = new BossIntroState(this);
        EnterState = new BossEnterState(this);
        ChaseState = new BossChaseState(this);
        ExitState = new BossExitState(this);
        Punch3DState = new BossPunch3DState(this);
        Slam2DState = new BossSlam2DState(this);
        Machine.Change(HiddenState);
    }

    private void Update()
    {
        if (Machine.Current == null)
            return;
        Machine.Tick(Machine.Current.UseUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime);
        if (model.activeSelf)
            CameraManager.Instance.UpdateBossFraming(new Vector3(transform.position.x, transform.position.y, framingZ), TopY(), Player.transform.position, groundY + ceilingY);
    }

    // 쿠파 메시 꼭대기 높이 (Jump Attack 정점처럼 클립 자세로 키가 달라지므로 렌더러 bounds 사용)
    private float TopY()
    {
        float top = transform.position.y;
        foreach (var r in modelRenderers)
            top = Mathf.Max(top, r.bounds.max.y);
        return top;
    }

    // 펀치 경고/판정 Box를 쿠파 위치에서 플레이어 Z + punchReachExtra까지, 쿠파와 가장 가까운 레인 위로 늘림 (루트 스케일 1, 회전 없음 전제)
    public void StretchToPlayer(Transform t, float height)
    {
        Vector3 pos = transform.position;
        float length = Player.transform.position.z + punchReachExtra - pos.z;
        t.localPosition = new Vector3(NearestLaneX(pos.x) - pos.x, groundY - pos.y + height * 0.5f, length * 0.5f);
        t.localScale = new Vector3(punchWidth, height, length);
    }

    public float ClipLength(string clipName)
    {
        foreach (var clip in Animator.runtimeAnimatorController.animationClips)
            if (clip.name == clipName)
                return clip.length;
        Debug.LogWarning($"[Boss] clip '{clipName}' not found in animator");
        return 1f;
    }

    // 가장 가까운 레인 X (펀치 정지 시 스냅)
    public float NearestLaneX(float x)
    {
        float best = x, bestDist = float.MaxValue;
        foreach (var lane in GameManager.Instance.laneManager.lanes)
        {
            float d = Mathf.Abs(lane.transform.position.x - x);
            if (d < bestDist) { bestDist = d; best = lane.transform.position.x; }
        }
        return best;
    }

    public void SetModelVisible(bool visible) => model.SetActive(visible);

    public void SetPosition(float y, float z)
        => transform.position = new Vector3(GameManager.Instance.player.transform.position.x, y, z);

    // 플레이어 X를 지연 추적하며 Z를 목표로 이동. 목표에 도달하면 true
    public bool MoveTowardsZ(float targetZ, float speed, float dt)
    {
        Vector3 pos = transform.position;
        pos.x = Mathf.Lerp(pos.x, GameManager.Instance.player.transform.position.x, 1f - Mathf.Exp(-laneFollowSpeed * dt));
        pos.z = Mathf.MoveTowards(pos.z, targetZ, speed * dt);
        transform.position = pos;
        return Mathf.Approximately(pos.z, targetZ);
    }

    private void OnDisable()
    {
        // 컷씬 도중 파괴/씬 전환 대비
        if (Machine.Current == IntroState && IntroState != null)
            Time.timeScale = 1f;
    }
}
