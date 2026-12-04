using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// 보스 카메라 상태. Intro: 컷씬 카메라(뷰 무관), Chase: 3D면 보스 추격 카메라 / 2D면 보스 2D 카메라
public enum BossCamMode
{
    None,
    Intro,
    Chase,
}

public enum CameraShakeMode
{
    CONSTANT = 0,
    DECREMENT,
    INCREMENT,
}

//
public class CameraManager : Singleton<CameraManager>
{
    [SerializeField] private CinemachineCamera vCam3D;
    [SerializeField] private CinemachineCamera vCam2D;
    [SerializeField] private CinemachineBrain cinemachineBrain;
    [SerializeField] private CinemachineCamera vCamBoss3D;
    [SerializeField] private CinemachineCamera vCamBossIntro;
    [SerializeField] private CinemachineCamera vCamBoss2D;
    [Tooltip("3D 보스 카메라 Z = 쿠파 Z + 이 값")]
    [SerializeField] private float boss3DCamOffsetZ = -3.5f;
    [Tooltip("2D 보스 카메라: 쿠파 뒤로 남기는 화면 여백(Z)")]
    [SerializeField] private float boss2DMarginZ = 1.5f;
    [Tooltip("2D 보스 카메라: 쿠파 머리 위 여백")]
    [SerializeField] private float boss2DMarginY = 0.5f;
    [Tooltip("2D 보스 카메라: 높이 추적 속도 (지수 보간 계수)")]
    [SerializeField] private float boss2DFollowYSpeed = 6f;
    private BossCamMode bossCamMode = BossCamMode.None;
    private Coroutine cameraShakeCor;
    private CinemachineCamera cam => cinemachineBrain.ActiveVirtualCamera as CinemachineCamera;

    #region PostProcessing Feature
    private Queue<IEnumerator> cameraAction = new();
    public FullScreenPassRendererFeature glitchPassFeature;
    public PixelateRendererFeature pixelateRendererFeature;
    private Coroutine glitchFadeCor;
    #endregion

    void Start()
    {
        cinemachineBrain = Camera.main.GetComponent<CinemachineBrain>();

        StartCoroutine(CameraActionCoroutine());

        
    }

    #region PostProcessing Feature

    public void SetGlitch(float value)
    {
        glitchPassFeature.passMaterial.SetFloat("_Alpha", Mathf.Clamp01(value));
    }

    public void SetPixelateIntensity(int intensity)
    {
        var settings = pixelateRendererFeature.settings;
        settings.pixelScale = Mathf.Clamp(intensity, 1, 16);
        pixelateRendererFeature.settings = settings;

#if UNITY_EDITOR
        EditorUtility.SetDirty(pixelateRendererFeature);
#endif

        // 또는 URP 렌더러 데이터 갱신
        var renderPipelineAsset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (renderPipelineAsset != null)
        {
            // 렌더러 파이프라인 재초기화
            QualitySettings.renderPipeline = renderPipelineAsset;
        }
    }

    public void FadeGlitch(float startValue, float targetValue, float duration)
    {
        if(glitchFadeCor != null)
            StopCoroutine(glitchFadeCor);

        glitchFadeCor = StartCoroutine(FadeGlitchCoroutine(startValue, targetValue, duration));
    }

    private IEnumerator FadeGlitchCoroutine(float startValue, float targetValue, float duration)
    {
        float elapsedTime = 0f;
        while (elapsedTime < duration)
        {
            float currentValue = Mathf.Clamp01(Mathf.Lerp(startValue, targetValue, elapsedTime / duration));
            SetGlitch(currentValue);
            elapsedTime += Time.deltaTime;
            yield return null;
        }
        SetGlitch(targetValue);
        glitchFadeCor = null;
    }

    #endregion

    private IEnumerator CameraActionCoroutine()
    {
        while (true)
        {
            yield return new WaitUntil(() => cameraAction.Count > 0);
            yield return StartCoroutine(cameraAction.Dequeue());
            yield return null;
        }
    }

    public void SwitchCamera(ViewMode mode, float switchTime = 1.5f)
    {
        cameraAction.Enqueue(SwitchCameraCoroutine(mode, switchTime));
    }

    private IEnumerator SwitchCameraCoroutine(ViewMode mode, float switchTime)
    {
        if (vCam2D == null || vCam3D == null)
        {
            Debug.LogError("Cinemachine Cameras are not assigned.");
            yield break;
        }

        cinemachineBrain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseOut, switchTime);

        if (mode == ViewMode.View3D)
            Camera.main.cullingMask = ~0;
        else
            Camera.main.cullingMask &= ~LayerMask.GetMask("Right");
        ApplyPriorities(mode);
        yield return new WaitForSeconds(switchTime);
    }

    // 보스 카메라 전환. 우선순위는 상태(뷰 모드 + 보스 모드)로 계산되므로 큐를 거치지 않고 즉시 적용
    // (큐의 WaitForSeconds는 컷씬 정지 중 멈추기 때문). blend <= 0이면 컷
    public void SetBossCamera(BossCamMode mode, float blend)
    {
        if (mode == bossCamMode)
            return;

        bossCamMode = mode;
        cinemachineBrain.DefaultBlend = blend <= 0f
            ? new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f)
            : new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, blend);
        ApplyPriorities(GameManager.Instance.currentViewMode);
    }

    private void ApplyPriorities(ViewMode mode)
    {
        bool is2D = mode == ViewMode.View2D;
        vCam3D.Priority = is2D ? 5 : 10;
        vCam2D.Priority = is2D ? 10 : 5;
        if (vCamBoss3D != null)
            vCamBoss3D.Priority = bossCamMode == BossCamMode.Chase && !is2D ? 20 : 0;
        if (vCamBossIntro != null)
            vCamBossIntro.Priority = bossCamMode == BossCamMode.Intro ? 30 : 0;
        if (vCamBoss2D != null)
            vCamBoss2D.Priority = bossCamMode == BossCamMode.Chase && is2D ? 20 : 0;
    }

    // 보스 추격 카메라를 쿠파 위치에 맞춤.
    // 3D: 쿠파 뒤를 따라감
    // 2D: 화면 앞쪽 끝은 기본 vCam_2D와 같게 유지(앞에서 오는 오브젝트가 보이는 시간 유지), 뒤쪽 끝은 쿠파까지 넓힘.
    //     플레이어는 항상 화면 중앙 이하(왼쪽). 넓어진 만큼 옆으로 물러남. 높이는 쿠파 머리를 따라가되 화면 위쪽 끝이 천장(ceilingY)을 넘지 않음
    // bossTopY: 쿠파 메시 꼭대기 높이 (클립 자세에 따라 달라지므로 렌더러 bounds 사용)
    public void UpdateBossFraming(Vector3 bossPos, float bossTopY, Vector3 playerPos, float ceilingY)
    {
        float bossZ = bossPos.z;
        if (vCamBoss3D != null)
        {
            Vector3 p = vCamBoss3D.transform.position;
            p.z = bossZ + boss3DCamOffsetZ;
            vCamBoss3D.transform.position = p;
        }
        if (vCamBoss2D != null && vCam2D != null)
        {
            Vector3 basePos = vCam2D.transform.position;
            float tanV = Mathf.Tan(vCamBoss2D.Lens.FieldOfView * 0.5f * Mathf.Deg2Rad);
            float tanH = tanV * Camera.main.aspect;
            float baseDist = basePos.x - playerPos.x;

            float rightZ = Mathf.Max(basePos.z + baseDist * tanH, 2f * playerPos.z - (bossZ - boss2DMarginZ)); // 앞쪽 시야 유지 + 플레이어 ≤ 중앙
            float leftZ = Mathf.Min(bossZ - boss2DMarginZ, basePos.z - baseDist * tanH);
            float dist = Mathf.Max(baseDist, (rightZ - leftZ) * 0.5f / tanH);

            float halfV = dist * tanV;
            float targetY = Mathf.Max(basePos.y, Mathf.Min(bossTopY + boss2DMarginY - halfV, ceilingY - halfV));
            Vector3 cur = vCamBoss2D.transform.position;
            float y = vCamBoss2D.Priority > 0 ? Mathf.Lerp(cur.y, targetY, 1f - Mathf.Exp(-boss2DFollowYSpeed * Time.deltaTime)) : targetY;

            vCamBoss2D.transform.SetPositionAndRotation(new Vector3(playerPos.x + dist, y, (leftZ + rightZ) * 0.5f), vCam2D.transform.rotation);
        }
    }

    // unscaled: true면 Time.timeScale 0(컷씬 정지) 중에도 흔들림
    public void CameraShake(float amplitude, float frequency, float duration, CameraShakeMode mode, bool unscaled = false)
    {
        if (cameraShakeCor != null)
            StopCoroutine(cameraShakeCor);
        cameraShakeCor = StartCoroutine(LinearCameraShakeCor(amplitude, frequency, duration, mode, unscaled));
    }

    private IEnumerator LinearCameraShakeCor(float amplitude, float frequency, float duration, CameraShakeMode mode, bool unscaled)
    {
        if (cam == null)
        {
            Debug.LogWarning("No CinemachineCamera found.");
            yield break;
        }

        // Stage.Noise에서 CinemachineComponentBase 가져오기
        var component = cam.GetCinemachineComponent(CinemachineCore.Stage.Noise);

        // CinemachineBasicMultiChannelPerlin으로 캐스팅
        if (component is CinemachineBasicMultiChannelPerlin noise)
        {
            noise.AmplitudeGain = amplitude;
            noise.FrequencyGain = frequency;
            switch (mode)
            {
                case CameraShakeMode.CONSTANT:
                    yield return unscaled ? (object)new WaitForSecondsRealtime(duration) : new WaitForSeconds(duration);
                    break;
                case CameraShakeMode.DECREMENT:
                    for (float elapsedTime = 0; elapsedTime < duration; elapsedTime += unscaled ? Time.unscaledDeltaTime : Time.deltaTime)
                    {
                        noise.AmplitudeGain = Mathf.Lerp(amplitude, 0, elapsedTime / duration);
                        yield return null;
                    }
                    break;
                case CameraShakeMode.INCREMENT:
                    for (float elapsedTime = 0; elapsedTime < duration; elapsedTime += unscaled ? Time.unscaledDeltaTime : Time.deltaTime)
                    {
                        noise.AmplitudeGain = Mathf.Lerp(0, amplitude, elapsedTime / duration);
                        yield return null;
                    }
                    break;
                default:
                    break;
            }
            noise.AmplitudeGain = 0;
            noise.FrequencyGain = 0;
            cameraShakeCor = null;
        }
        else
        {
            Debug.LogWarning("There's no CinemachineBasicMultiChannelPerlin component.");
        }
    }

    private void OnApplicationQuit()
    {
        SetGlitch(0.002f);
        SetPixelateIntensity(1);
    }
}
