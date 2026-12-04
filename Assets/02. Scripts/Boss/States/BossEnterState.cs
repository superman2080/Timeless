// 두 번째 등장부터: 플레이어 뒤(화면 밖)에서 추격 위치(HP 비례 거리)까지 달려 들어옴. 보스 카메라로 전환
public class BossEnterState : BossState
{
    public BossEnterState(Boss boss) : base(boss) { }

    public override void Enter()
    {
        boss.SetPosition(boss.groundY, boss.spawnZ);
        boss.SetModelVisible(true);
        boss.framingZ = boss.ChaseZ; // 카메라는 도착 지점에 먼저 맞춰 두고 쿠파가 달려 들어옴
        CameraManager.Instance.SetBossCamera(BossCamMode.Chase, boss.chaseBlend);
    }

    public override void Tick(float dt)
    {
        boss.framingZ = boss.ChaseZ;
        if (boss.MoveTowardsZ(boss.ChaseZ, boss.enterSpeed, dt))
            boss.Machine.Change(boss.ChaseState);
    }
}
