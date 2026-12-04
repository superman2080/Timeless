using UnityEngine;

// 3D 퇴장 패턴: 준비 동작(경고 점멸, 레인 추적) → n초 정지(추적 멈춤) → 레인 직선 손 내지르기 판정 → 후딜레이 → Exit
// 판정은 Strike 구간에만. 패턴 동안 시점 전환 잠금
public class BossPunch3DState : BossState
{
    private enum Step { Windup, Hold, Strike, Recover }

    private const string StateName = "Punch";
    private const string ClipName = "Bowser_MutantPunch";
    // 상체 레이어(아바타 마스크)에서만 재생 → 하체는 Base Layer의 Walk 유지.
    // 속도는 Animator.speed(전 레이어 공통) 대신 Punch 상태 전용 파라미터로 조절해야 Hold 중에도 하체가 달림
    private static readonly int PunchSpeedHash = Animator.StringToHash("PunchSpeed");

    private Step step;
    private float timer;
    private Renderer warningRenderer;

    public BossPunch3DState(Boss boss) : base(boss) { }

    public override void Enter()
    {
        boss.Player.SetBossViewLock(true);
        step = Step.Windup;
        timer = 0f;

        // Windup이 끝날 때 팔을 젖힌 프레임에 닿도록 재생 속도 조절
        boss.Animator.Play(StateName, boss.Animator.GetLayerIndex("UpperBody"), 0f);
        SetPunchSpeed(boss.punchCockNormalizedTime * boss.ClipLength(ClipName) / boss.punchWindupTime);

        if (warningRenderer == null)
            warningRenderer = boss.punchWarning.GetComponent<Renderer>();
        boss.StretchToPlayer(boss.punchWarning.transform, 0.05f);
        boss.punchWarning.SetActive(true);
    }

    public override void Tick(float dt)
    {
        timer += dt;
        switch (step)
        {
            case Step.Windup:
                boss.MoveTowardsZ(boss.transform.position.z, 0f, dt); // X만 추적
                boss.StretchToPlayer(boss.punchWarning.transform, 0.05f);
                Blink();
                if (timer >= boss.punchWindupTime)
                {
                    // 추적 정지: 레인에 스냅하고 그 자리에 멈춤
                    Vector3 pos = boss.transform.position;
                    pos.x = boss.NearestLaneX(pos.x);
                    boss.transform.position = pos;
                    boss.StretchToPlayer(boss.punchWarning.transform, 0.05f);
                    SetPunchSpeed(0f);
                    Next(Step.Hold);
                }
                break;

            case Step.Hold:
                Blink();
                if (timer >= boss.punchHoldTime)
                {
                    SetPunchSpeed(1f);
                    boss.punchWarning.SetActive(false);
                    boss.StretchToPlayer(boss.punchHitbox.transform, 1.2f);
                    boss.punchHitbox.gameObject.SetActive(true);
                    (Pool<PooledAudio>.Instance as AudioPool)?.PlaySFX(boss.punchSfx);
                    Next(Step.Strike);
                }
                break;

            case Step.Strike:
                if (timer >= boss.punchActiveTime)
                {
                    boss.punchHitbox.gameObject.SetActive(false);
                    Next(Step.Recover);
                }
                break;

            case Step.Recover:
                if (timer >= boss.punchRecoverTime)
                    boss.Machine.Change(boss.ExitState);
                break;
        }
    }

    private void Next(Step next)
    {
        step = next;
        timer = 0f;
    }

    private void SetPunchSpeed(float speed) => boss.Animator.SetFloat(PunchSpeedHash, speed);

    private void Blink() => warningRenderer.enabled = Mathf.FloorToInt(Time.time / boss.punchWarningBlink) % 2 == 0;

    public override void Exit()
    {
        SetPunchSpeed(1f);
        boss.punchWarning.SetActive(false);
        boss.punchHitbox.gameObject.SetActive(false);
        boss.Player.SetBossViewLock(false);
    }
}
