using System;
using System.Collections;
using UnityEngine;

public class Stat<T> where T : MonoBehaviour
{
    public T owner { get; private set; }
    private float hp;
    public float HP
    {
        get => hp;
        private set
        {
            hp = Mathf.Clamp(value, 0, MaxHP);
            onHPChanged?.Invoke(owner, hp);
        }
    }

    public float MaxHP { get; private set; }

    public Action<T, float> onHPChanged;
    public Action<T, float> onTakeDamaged;
    public Action<T, float> onHealed;
    public Action<T> onDied;

    public Stat(T owner, float maxHP)
    {
        this.owner = owner;
        MaxHP = maxHP;
        hp = MaxHP;
    }

    public void TakeDamage(float damage)
    {
        if (damage < 0)
            throw new ArgumentOutOfRangeException("Damage cannot be negative.");

        onTakeDamaged?.Invoke(owner, damage);
        HP -= Mathf.Abs(damage);

        if (HP <= 0)
        {
            Debug.Log("OnDied invoked");
            onDied?.Invoke(owner);
        }
    }

    public void Heal(float healAmount)
    {
        if (healAmount < 0)
            throw new ArgumentOutOfRangeException("Heal amount cannot be negative.");

        onHealed?.Invoke(owner, healAmount);
        HP += Mathf.Abs(healAmount);
    }

    public void SetHP(float newHP) => HP = newHP;

    // 늘어나면 늘어난 만큼 HP도 회복, 줄어들면 최대치로 자름
    public void SetMaxHP(float newMaxHP)
    {
        if (newMaxHP <= 0)
            throw new ArgumentOutOfRangeException(nameof(newMaxHP), "Max HP must be greater than 0.");

        float increase = Mathf.Max(0f, newMaxHP - MaxHP);
        MaxHP = newMaxHP;
        HP = hp + increase;
    }
}

public class Player : InteractionObject
{
    private InputHandler handler;
    private PlayerAnimator playerAnimator;

    #region Relate to Lane
    private Coroutine changeLaneCor;
    #endregion

    #region Player Variable

    public Stat<Player> stat { get; private set; }
    [SerializeField] private float hpDecrement;
    public bool IsJump { get; private set; }
    #endregion

    #region State
    [Header("State")]
    [Tooltip("시작 형태. 크기/최대 HP 등 기본 스탯")]
    [SerializeField] PlayerFormSO defaultForm;
    public PlayerStateMachine StateMachine { get; private set; }
    public bool IsInvincible => StateMachine.Stats.invincible;
    public PlayerFormSO DefaultForm => defaultForm;
    private float baseMapSpeed;
    private bool viewLocked;
    private bool bossViewLocked; // 쿠파 퇴장 패턴 중 시점 전환 잠금
    #endregion

    #region Jump
    [Header("Jump")]
    [Tooltip("체공 시간(초)")]
    [SerializeField] float airTime = 0.5f;
    [Tooltip("체공 그래프. x: 0~1 정규화 시간, y: 높이(월드 유닛)")]
    [SerializeField] AnimationCurve jumpCurve = new AnimationCurve(new Keyframe(0, 0), new Keyframe(0.5f, 1.5f), new Keyframe(1, 0));
    [Tooltip("점프 중 레인 변경 허용")]
    [SerializeField] bool allowLaneChangeWhileJumping = true;
    [Tooltip("점프 / 입력으로 레인을 옮길 때 효과음")]
    public SfxType jumpSfx = SfxType.PLAYER_JUMP;
    public SfxType moveSfx = SfxType.PLAYER_MOVE;
    private float groundY;
    private float jumpOffsetY;
    private float laneX;
    #endregion

    #region Resize
    [Header("Resize")]
    [Tooltip("크기 변경 연출에서 한 단계 표시 시간(초, 실제 시간)")]
    [SerializeField] float resizeStepTime = 0.07f;
    // 이전 크기(0)와 새 크기(1)를 번갈아 표시. 마지막은 새 크기
    static readonly float[] resizeSteps = { 1f, 0f, 1f, 0f, 1f, 0f, 1f, 0f, 1f, 0f, 1f };
    private Coroutine resizeCor;
    #endregion

    #region Glow
    private static readonly int EmissionColorID = Shader.PropertyToID("_EmissionColor");
    private Material[] glowMaterials;
    #endregion

    #region EventChannels

    public EventChannelSO onPlayerStatChanged;
    public EventChannelSO onPlayerDied;

    #endregion

    protected override void OnEnable()
    {
        return;
    }
    protected override void OnDisable()
    {
        return;
    }

    protected override void Start()
    {
        base.Start();
        #region Stat Initialization 
        stat = new Stat<Player>(this, defaultForm != null ? defaultForm.stats.maxHP : PlayerStats.Default.maxHP);
        stat.onHPChanged += (player, hp) => onPlayerStatChanged.RaiseEvent();
        stat.onHPChanged += (player, hp) => CheckChangeView();

        stat.onDied += (player) => {
            CameraManager.Instance.FadeGlitch(0.01f, 0.9f, 1f);
            Col.enabled = false;
            Invoke("ReturnToTitle", 1.5f);
        };
        stat.onDied += (player) => onPlayerDied.RaiseEvent();
        stat.onDied += (player) => enabled = false;

        #endregion

        #region State Initialization
        baseMapSpeed = GameManager.Instance.mapSpeed;
        StateMachine = new PlayerStateMachine(this);
        StateMachine.onStatsChanged += ApplyStats;
        StateMachine.ChangeForm(defaultForm);
        #endregion

        #region Component Initialization
        handler = gameObject.GetComponent<InputHandler>();
        playerAnimator = gameObject.GetComponent<PlayerAnimator>();
        #endregion

        #region Position Initialization 
        groundY = Rb.position.y;
        laneX = Rb.position.x;
        currentLane = Mathf.RoundToInt(GameManager.Instance.laneManager.laneLength / 2);
        ChangeLane(currentLane);
        #endregion

        CameraManager.Instance.FadeGlitch(0.9f, 0.002f, 1.5f);
    }

    private void Update()
    {
        // 연출 중엔 입력 무시 (멈춘 동안 레인 이동/점프 코루틴이 쌓이지 않게)
        if (resizeCor == null)
            Move();
        StateMachine.Tick(Time.deltaTime);

        // 무적 상태가 아닐 때만 HP 감소
        if (!IsInvincible)
        {
            HPDecrement();
        }

        if (currentLane != GameManager.Instance.laneManager.laneLength - 1 && GameManager.Instance.currentViewMode == ViewMode.View2D && changeLaneCor == null)
            ChangeLane(GameManager.Instance.laneManager.laneLength - 1, true);
    }

    private void FixedUpdate()
    {
        // 레인 이동(X)과 점프(Y)를 한 번의 MovePosition으로 합성
        Rb.MovePosition(new Vector3(laneX, groundY + jumpOffsetY, Rb.position.z));
    }

    void Move()
    {
        if (handler.MoveInput != 0 && GameManager.Instance.currentViewMode == ViewMode.View3D)
        {
            if (ChangeLane(currentLane + Convert.ToInt32(handler.MoveInput)))
                (Pool<PooledAudio>.Instance as AudioPool)?.PlaySFX(moveSfx);
        }
        if (handler.Jump)
        {
            Jump();
        }
    }

    void Jump()
    {
        if (IsJump == true)
            return;

        (Pool<PooledAudio>.Instance as AudioPool)?.PlaySFX(jumpSfx);
        float duration = airTime * StateMachine.Stats.airTimeMultiplier;
        StartCoroutine(JumpCoroutine(duration));
        playerAnimator.Jump(duration);
    }

    // force: for 2D switch. cancels in-flight move, ignores view/jump guards
    // returns true when a lane move actually started
    public bool ChangeLane(int laneIndex, bool force = false)
    {
        if (laneIndex < 0 || laneIndex > GameManager.Instance.laneLength - 1)
            return false;

        if (force)
        {
            if (changeLaneCor != null)
                StopCoroutine(changeLaneCor);
        }
        else if (GameManager.Instance.currentViewMode == ViewMode.View2D ||
            changeLaneCor != null ||
            (!allowLaneChangeWhileJumping && IsJump))
            return false;

        changeLaneCor = StartCoroutine(ChangeLaneCoroutine(laneIndex, 0.1f));
        return true;
    }

    private IEnumerator ChangeLaneCoroutine(int laneIndex, float changeTime = 0.2f)
    {
        float originX = laneX;
        float targetX = GameManager.Instance.laneManager.lanes[laneIndex].LaneX;

        for (float elapsedTime = 0f; elapsedTime < changeTime; elapsedTime += Time.fixedDeltaTime)
        {
            laneX = Mathf.Lerp(originX, targetX, elapsedTime / changeTime);
            yield return new WaitForFixedUpdate();
        }

        laneX = targetX;
        currentLane = laneIndex;
        changeLaneCor = null;
    }

    private IEnumerator JumpCoroutine(float duration)
    {
        IsJump = true;
        for (float elapsedTime = 0f; elapsedTime < duration; elapsedTime += Time.fixedDeltaTime)
        {
            jumpOffsetY = jumpCurve.Evaluate(elapsedTime / duration) * StateMachine.Stats.jumpHeightMultiplier;
            yield return new WaitForFixedUpdate();
        }
        jumpOffsetY = 0f;
        IsJump = false;
    }

    private void CheckChangeView()
    {
        // 전환 잠금 효과(P스위치) / 쿠파 퇴장 패턴 중엔 HP 임계값 무시
        if (StateMachine.Stats.lockView || bossViewLocked)
            return;

        float hpRatio = Mathf.InverseLerp(0, stat.MaxHP, stat.HP);

        if (hpRatio <= GameManager.Instance.threshold2DView && GameManager.Instance.currentViewMode == ViewMode.View3D)
            SwitchView(ViewMode.View2D);
        else if (hpRatio >= GameManager.Instance.threshold3DView && GameManager.Instance.currentViewMode == ViewMode.View2D)
            SwitchView(ViewMode.View3D);
    }

    // 쿠파 퇴장 패턴 동안 시점 전환 잠금. 풀리는 순간 HP 기준으로 재검사
    public void SetBossViewLock(bool locked)
    {
        bool unlocked = bossViewLocked && !locked;
        bossViewLocked = locked;
        if (unlocked)
            CheckChangeView();
    }

    // 뷰 전환 + BGM 트리거 + 레인 오브젝트 회수
    public void SwitchView(ViewMode mode)
    {
        if (mode == GameManager.Instance.currentViewMode)
            return;

        GameManager.Instance.ChangeViewMode(mode, 1.5f);
        SoundManager.Instance.NextBgm();
        GameManager.Instance.laneManager.RemoveAllLaneObjects();
    }

    private void HPDecrement()
    {
        stat.TakeDamage(hpDecrement * StateMachine.Stats.hpDecrementMultiplier * Time.deltaTime);
    }

    // 장애물 피격. 무적이면 무시, 형태/효과의 OnHit을 거친 남은 데미지만 적용
    public void TakeHit(float damage)
    {
        if (IsInvincible)
            return;

        damage = StateMachine.ProcessHit(damage);
        if (damage > 0f)
            stat.TakeDamage(damage);
    }

    private void ApplyStats(PlayerStats stats)
    {
        // 연출 중이면 끝날 때 최신 스탯 크기로 맞춰지므로 다시 시작하지 않음
        if (resizeCor == null && !Mathf.Approximately(stats.scale, transform.localScale.x))
            resizeCor = StartCoroutine(ResizeCoroutine(transform.localScale.x, stats.scale));
        stat.SetMaxHP(stats.maxHP);
        GameManager.Instance.mapSpeed = baseMapSpeed * stats.mapSpeedMultiplier;

        // 잠금이 풀리는 순간 HP 기준으로 재검사 (효과 OnExit 시점엔 아직 잠긴 스탯이라 여기서 처리)
        bool unlocked = viewLocked && !stats.lockView;
        viewLocked = stats.lockView;
        if (unlocked)
            CheckChangeView();
    }

    // 시간을 멈추고 이전/새 크기를 번갈아 보여준 뒤 새 크기로 끝냄
    private IEnumerator ResizeCoroutine(float from, float to)
    {
        float prevTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        foreach (float t in resizeSteps)
        {
            transform.localScale = Vector3.one * Mathf.Lerp(from, to, t);
            yield return new WaitForSecondsRealtime(resizeStepTime);
        }
        transform.localScale = Vector3.one * StateMachine.Stats.scale; // 연출 중 바뀐 스탯 반영
        Time.timeScale = prevTimeScale;
        resizeCor = null;
    }

    // 자식 렌더러 발광색 변경 (검정 = 끔). 첫 호출 때 머티리얼을 인스턴스화하고 _EMISSION 키워드를 켬 (에셋은 건드리지 않음)
    public void SetGlow(Color color)
    {
        if (glowMaterials == null)
        {
            var list = new System.Collections.Generic.List<Material>();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.materials)
                    if (m.HasProperty(EmissionColorID))
                    {
                        m.EnableKeyword("_EMISSION");
                        list.Add(m);
                    }
            glowMaterials = list.ToArray();
        }

        foreach (var m in glowMaterials)
            m.SetColor(EmissionColorID, color);
    }

    private void OnDestroy()
    {
        // 인스턴스화한 머티리얼 정리
        if (glowMaterials == null)
            return;
        foreach (var m in glowMaterials)
            Destroy(m);
    }

    private void ReturnToTitle()
    {
        GameManager.Instance.ReturnToTitle();
    }
}