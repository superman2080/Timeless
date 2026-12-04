// 추격: HP 비례 거리(ChaseZ)를 유지하며 플레이어 X를 따라감. stayDuration 후 현재 시점의 퇴장 패턴(3D 펀치 / 2D 슬램)
public class BossChaseState : BossState
{
    private float timer;

    public BossChaseState(Boss boss) : base(boss) { }

    public override void Enter()
    {
        timer = 0f;
        // 컷씬에서 넘어온 경우 추격 카메라로 블렌드 (Enter에서 넘어온 경우는 이미 Chase라 변화 없음)
        CameraManager.Instance.SetBossCamera(BossCamMode.Chase, boss.chaseBlend);
    }

    public override void Tick(float dt)
    {
        boss.MoveTowardsZ(boss.ChaseZ, boss.enterSpeed, dt);
        boss.framingZ = boss.transform.position.z;

        timer += dt;
        if (timer >= boss.stayDuration)
            boss.Machine.Change(GameManager.Instance.currentViewMode == ViewMode.View2D ? boss.Slam2DState : boss.Punch3DState);
    }
}
