using UnityEngine;

// 쿠파 2D 슬램 충격파. 바닥을 따라 Z로 이동하다 수명이 끝나면 제거.
// 플레이어 기준 좌표로 움직임(mapSpeed 무시) → 마리오까지 도달 시간이 항상 일정
public class BossShockwave : MonoBehaviour
{
    private Vector3 velocity;
    private float life;

    // dir: +1 = 마리오 쪽(+Z), -1 = 반대쪽
    public void Init(float dir, float speed, float lifetime)
    {
        velocity = new Vector3(0f, 0f, dir * speed);
        life = lifetime;
        transform.rotation = Quaternion.Euler(0f, dir < 0f ? 180f : 0f, 0f);
    }

    private void Update()
    {
        transform.position += velocity * Time.deltaTime;
        life -= Time.deltaTime;
        if (life <= 0f)
            Destroy(gameObject); // ponytail: 패턴당 2개뿐이라 풀링 안 함. 잦아지면 EffectPool로
    }
}
