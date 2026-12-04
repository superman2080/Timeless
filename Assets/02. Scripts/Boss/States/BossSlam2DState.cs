using UnityEngine;

// 2D 퇴장 패턴: 웅크림 → 도약 → n초 공중 정지 → 급강하 → 착지 시 양방향 충격파 → 후딜레이 → Exit
// 도약 시작 시점의 Z(= 마리오와의 거리)에 그대로 착지. 패턴 동안 시점 전환 잠금
public class BossSlam2DState : BossState
{
    private enum Step { Crouch, Rise, Hang, Fall, Recover }

    private const string StateName = "JumpAttack";
    private const string ClipName = "Bowser_JumpAttack";

    private Step step;
    private float timer;
    private float fallSpeed;

    public BossSlam2DState(Boss boss) : base(boss) { }

    public override void Enter()
    {
        boss.Player.SetBossViewLock(true);
        step = Step.Crouch;
        timer = 0f;

        // 웅크림+도약이 끝날 때 클립 정점 프레임에 닿도록 재생 속도 조절
        boss.Animator.Play(StateName, 0, 0f);
        boss.Animator.speed = boss.slamApexNormalizedTime * boss.ClipLength(ClipName) / (boss.slamCrouchTime + boss.slamRiseTime);
    }

    public override void Tick(float dt)
    {
        timer += dt;
        Vector3 pos = boss.transform.position;
        switch (step)
        {
            case Step.Crouch:
                if (timer >= boss.slamCrouchTime)
                    Next(Step.Rise);
                break;

            case Step.Rise:
                float t = Mathf.Clamp01(timer / boss.slamRiseTime);
                pos.y = boss.groundY + boss.slamHeight * (1f - (1f - t) * (1f - t)); // EaseOut
                if (t >= 1f)
                {
                    boss.Animator.speed = 0f;
                    Next(Step.Hang);
                }
                break;

            case Step.Hang:
                if (timer >= boss.slamHangTime)
                {
                    // 낙하가 끝날 때 착지 프레임에 닿도록 재생 속도 조절
                    float fallTime = Mathf.Sqrt(2f * boss.slamHeight / boss.slamFallGravity);
                    boss.Animator.speed = (boss.slamLandNormalizedTime - boss.slamApexNormalizedTime) * boss.ClipLength(ClipName) / Mathf.Max(0.01f, fallTime);
                    fallSpeed = 0f;
                    Next(Step.Fall);
                }
                break;

            case Step.Fall:
                fallSpeed += boss.slamFallGravity * dt;
                pos.y -= fallSpeed * dt;
                if (pos.y <= boss.groundY)
                {
                    pos.y = boss.groundY;
                    Land(pos);
                }
                break;

            case Step.Recover:
                if (timer >= boss.slamRecoverTime)
                    boss.Machine.Change(boss.ExitState);
                break;
        }
        boss.transform.position = pos;
    }

    private void Land(Vector3 pos)
    {
        boss.Animator.speed = 1f;
        (Pool<PooledAudio>.Instance as AudioPool)?.PlaySFX(boss.slamSfx);
        CameraManager.Instance.CameraShake(boss.slamShakeAmplitude, boss.slamShakeFrequency, boss.slamShakeDuration, CameraShakeMode.DECREMENT);

        if (boss.shockwavePrefab != null)
        {
            float speed = Mathf.Abs(boss.Player.transform.position.z - pos.z) / boss.shockwaveTravelTime;
            foreach (float dir in new[] { 1f, -1f })
                Object.Instantiate(boss.shockwavePrefab, pos, Quaternion.identity).Init(dir, speed, boss.shockwaveLifetime);
        }
        Next(Step.Recover);
    }

    private void Next(Step next)
    {
        step = next;
        timer = 0f;
    }

    public override void Exit()
    {
        boss.Animator.speed = 1f;
        Vector3 pos = boss.transform.position;
        pos.y = boss.groundY;
        boss.transform.position = pos;
        boss.Player.SetBossViewLock(false);
    }
}
