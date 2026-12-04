using UnityEngine;

// 보스 공격 판정. 활성화될 때마다 플레이어를 한 번만 때림.
// 점프 회피는 콜라이더 높이로 결정 (윗면을 점프 정점 발 높이 1.5보다 낮게).
// trigger 콜백 대신 매 FixedUpdate 겹침 검사: 제자리 MovePosition 중인 플레이어 Rigidbody가 잠들면
// 새로 켜진 정적 trigger(판정 Box)와 OnTriggerEnter가 오지 않기 때문
[RequireComponent(typeof(BoxCollider))]
public class BossHitbox : MonoBehaviour
{
    public float damage = 10f;
    public SfxType hitSfx = SfxType.HIT;

    private static readonly Collider[] buffer = new Collider[16];
    private BoxCollider box;
    private bool hit;

    private void Awake() => box = GetComponent<BoxCollider>();

    private void OnEnable() => hit = false;

    private void FixedUpdate()
    {
        if (hit)
            return;

        Vector3 half = Vector3.Scale(box.size, transform.lossyScale) * 0.5f;
        int count = Physics.OverlapBoxNonAlloc(transform.TransformPoint(box.center), half, buffer, transform.rotation, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < count; i++)
        {
            if (buffer[i].TryGetComponent(out Player player))
            {
                Hit(player);
                return;
            }
        }
    }

    private void Hit(Player player)
    {
        hit = true;
        if (player.IsInvincible)
            return;

        CameraManager.Instance.FadeGlitch(0.5f, 0.01f, 0.2f);
        CameraManager.Instance.CameraShake(0.3f, 5f, 0.2f, CameraShakeMode.DECREMENT);
        (Pool<PooledAudio>.Instance as AudioPool)?.PlaySFX(hitSfx);
        player.TakeHit(damage);
    }
}
