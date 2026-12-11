using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;

// 사망 컷씬 효과음. director.time 기준으로 큐(프레임, 클립, 볼륨)를 재생한다.
// 컷씬 씬에는 AudioPool/SoundManager가 없으므로(빈 싱글톤 자동 생성 방지) 자체 AudioSource를 쓰고,
// 볼륨은 SoundManager와 같은 PlayerPrefs(Volume.Master × Volume.SFX)를 직접 곱한다.
// 리빌드 도구(DeadCutsceneSetupEditor)가 씬을 새로 만들어도 유지되도록 설정은 프리팹(DeadCutsceneAudio.prefab)에 둔다.
[RequireComponent(typeof(AudioSource))]
public class DeadCutsceneAudio : MonoBehaviour
{
    [Serializable]
    public struct Cue
    {
        [Tooltip("타임라인 프레임 (frameRate 기준)")]
        public int frame;
        public AudioClip clip;
        [Range(0f, 1f)] public float volume;
    }

    [Tooltip("비어 있으면 씬에서 찾음")]
    public PlayableDirector director;
    public float frameRate = 24f;
    [Tooltip("같은 프레임에 여러 개를 두면 레이어로 겹쳐 재생")]
    public List<Cue> cues = new();

    private AudioSource source;
    private double lastTime = -1;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = PlayerPrefs.GetFloat("Volume." + VolumeChannel.Master, 1f)
                      * PlayerPrefs.GetFloat("Volume." + VolumeChannel.SFX, 1f);

        if (director == null)
            director = FindAnyObjectByType<PlayableDirector>();
    }

    private void Update()
    {
        if (director == null)
            return;

        double now = director.time;
        if (now < lastTime) // 리플레이로 시간이 되감기면 처음부터 다시
            lastTime = -1;

        foreach (var cue in cues)
        {
            double t = cue.frame / frameRate;
            if (cue.clip != null && t > lastTime && t <= now)
                source.PlayOneShot(cue.clip, cue.volume);
        }
        lastTime = now;
    }
}
