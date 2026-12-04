// 숨어 있는 상태. 첫 등장은 firstAppearDelay 후 컷씬, 이후는 HP 비례 주기(CurrentInterval, 매 Tick 재계산) 후 뒤에서 달려 들어옴
public class BossHiddenState : BossState
{
    private float timer;

    public BossHiddenState(Boss boss) : base(boss) { }

    public override void Enter()
    {
        boss.SetModelVisible(false);
        timer = 0f;
    }

    public override void Tick(float dt)
    {
        timer += dt;
        if (!boss.introPlayed)
        {
            if (timer >= boss.firstAppearDelay)
                boss.Machine.Change(boss.IntroState);
        }
        else if (timer >= boss.CurrentInterval)
            boss.Machine.Change(boss.EnterState);
    }
}
