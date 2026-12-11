using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Playables;
using UnityEngine.AddressableAssets;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Controls synchronized playback of the brutal 190-frame (24fps) dark dungeon death cutscene:
/// Mario flees -> Bowser grabs him -> violently ragdoll-slams him Left / Right / Left ->
/// hurls him onto the cobblestones -> crushes him with both fists.
/// Drives low-angle Mario-tracking dolly camera, 5 escalating impact shakes, dust & blood VFX,
/// flickering torchlight, and completion events.
/// </summary>
public class DeadCutsceneController : MonoBehaviour
{
    [Header("References")]
    public PlayableDirector director;
    public Animator bowserAnimator;
    public Animator marioAnimator;
    public Transform cameraTransform;
    [Tooltip("Auto-resolved to Mario's mixamorig:Spine1 bone if left empty.")]
    public Transform marioTrackTarget;
    [Tooltip("Auto-resolved to Bowser's Chest bone if left empty.")]
    public Transform bowserTrackTarget;
    public DeadCutsceneVFX vfx;
    public Light[] torchLights;

    [Header("Playback")]
    public bool playOnStart = true;
    public bool loop = false;
    [Tooltip("Press R in Play Mode to replay the cutscene.")]
    public bool allowReplayKey = false;

    [Header("Low-Angle Mario Dolly Camera")]
    public bool enableLowAngleDolly = true;
    public float chaseLeadDistance = 2.35f;
    public float chaseLowHeight = 0.44f;
    public float floorLowHeight = 0.34f;
    public float maxCorridorZ = 5.05f;
    public float dollySmoothSpeed = 9.0f;
    public float chaseHandheldAmount = 0.028f;
    public float lowAngleFov = 50f;

    [Header("Brutal Impact Timings (24 fps synced)")]
    public float grabTime = 40f / 24f;
    public float slamLeft1Time = 54f / 24f;
    public float slamRight2Time = 71f / 24f;
    public float slamLeft3Time = 88f / 24f;
    public float throwImpactTime = 110f / 24f;
    public float finalCrushTime = 156f / 24f;

    [Header("Torch Flicker")]
    public bool flickerTorches = true;
    public float flickerAmplitude = 0.65f;
    public float flickerSpeed = 9.5f;

    [Header("Fade Out (After Cutscene)")]
    public bool fadeOutOnComplete = true;
    [Tooltip("컷씬 마지막 프레임 유지 후 페이드아웃이 시작되기까지의 대기 시간(초)")]
    [Min(0f)] public float fadeOutDelay = 0.25f;
    [Tooltip("화면이 완전히 어두워질 때까지의 페이드아웃 시간(초)")]
    [Min(0.05f)] public float fadeOutDuration = 1.4f;
    public Color fadeOutColor = Color.black;

    [Header("Events & Optional Scene Transition")]
    public UnityEvent onGrabbed;
    public UnityEvent onRagdollSlam;
    public UnityEvent onThrowImpact;
    public UnityEvent onFinalCrush;
    public UnityEvent onCutsceneComplete;
    public UnityEvent onFadeOutComplete;
    [Tooltip("Addressables scene address to load after fade-out completes. Leave empty to stay on black.")]
    public string nextSceneName = "Title";
    public float postCutsceneDelay = 0.3f;

    private Camera _cam;
    private float[] _baseTorchIntensities;
    private float _elapsed;
    private bool _isPlaying;

    private bool _grabFired;
    private bool _slam1Fired;
    private bool _slam2Fired;
    private bool _slam3Fired;
    private bool _throwFired;
    private bool _crushFired;
    private bool _completeFired;
    private bool _fadeCompleteFired;
    private float _postCompleteElapsed;
    private float _sceneLoadTimer;

    private float _shakeTimer;
    private float _shakeDuration;
    private float _shakeIntensity;

    private bool _dollyInitialized;
    private Vector3 _smoothedCamPos;
    private Vector3 _smoothedLookTarget;

    private void Awake()
    {
        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;

        if (cameraTransform != null)
            _cam = cameraTransform.GetComponent<Camera>();

        if (_cam != null && enableLowAngleDolly)
            _cam.fieldOfView = lowAngleFov;

        if (marioTrackTarget == null && marioAnimator != null)
        {
            Transform t = FindDeepChild(marioAnimator.transform, "mixamorig:Spine1");
            if (t == null) t = FindDeepChild(marioAnimator.transform, "mixamorig:Hips");
            if (t == null) t = marioAnimator.transform;
            marioTrackTarget = t;
        }

        if (bowserTrackTarget == null && bowserAnimator != null)
        {
            Transform t = FindDeepChild(bowserAnimator.transform, "Chest");
            if (t == null) t = FindDeepChild(bowserAnimator.transform, "Hips");
            if (t == null) t = bowserAnimator.transform;
            bowserTrackTarget = t;
        }

        if (vfx == null)
        {
            vfx = GetComponent<DeadCutsceneVFX>();
            if (vfx == null)
                vfx = gameObject.AddComponent<DeadCutsceneVFX>();
        }

        if (torchLights != null && torchLights.Length > 0)
        {
            _baseTorchIntensities = new float[torchLights.Length];
            for (int i = 0; i < torchLights.Length; i++)
                _baseTorchIntensities[i] = torchLights[i] != null ? torchLights[i].intensity : 0f;
        }
    }

    private void Start()
    {
        if (playOnStart)
            PlayCutscene();
    }

    public void PlayCutscene()
    {
        _elapsed = 0f;
        _isPlaying = true;
        ResetImpactFlags();
        _completeFired = false;
        _fadeCompleteFired = false;
        _postCompleteElapsed = 0f;
        _sceneLoadTimer = 0f;
        _shakeTimer = 0f;
        _dollyInitialized = false;

        if (vfx != null)
            vfx.ResetVFX();

        if (director != null && director.playableAsset != null)
        {
            director.extrapolationMode = loop ? DirectorWrapMode.Loop : DirectorWrapMode.Hold;
            director.time = 0.0;
            director.Play();
            director.Evaluate();
        }
        else
        {
            if (bowserAnimator != null)
                bowserAnimator.Play(0, 0, 0f);
            if (marioAnimator != null)
                marioAnimator.Play(0, 0, 0f);
        }
    }

    private void ResetImpactFlags()
    {
        _grabFired = false;
        _slam1Fired = false;
        _slam2Fired = false;
        _slam3Fired = false;
        _throwFired = false;
        _crushFired = false;
    }

    private void Update()
    {
        if (allowReplayKey && WasReplayPressed())
        {
            PlayCutscene();
            return;
        }

        float t = GetCutsceneTime(out float duration);

        if (_isPlaying)
        {
            if (director == null || director.playableAsset == null)
            {
                _elapsed += Time.deltaTime;
                t = _elapsed;
            }

            if (loop && t < 0.1f && (_grabFired || _slam1Fired || _crushFired))
            {
                ResetImpactFlags();
                _dollyInitialized = false;
                if (vfx != null) vfx.ResetVFX();
            }

            if (!_grabFired && t >= grabTime)
            {
                _grabFired = true;
                onGrabbed?.Invoke();
            }

            // Slam #1: Violent Left Floor Ragdoll Smash (54f)
            if (!_slam1Fired && t >= slamLeft1Time)
            {
                _slam1Fired = true;
                FireImpact(power: 0.95f, shakeDur: 0.25f, shakeAmp: 0.105f, isFinal: false);
                onRagdollSlam?.Invoke();
            }

            // Slam #2: Violent Right Floor Ragdoll Smash (71f)
            if (!_slam2Fired && t >= slamRight2Time)
            {
                _slam2Fired = true;
                FireImpact(power: 1.15f, shakeDur: 0.27f, shakeAmp: 0.125f, isFinal: false);
                onRagdollSlam?.Invoke();
            }

            // Slam #3: Savage Left Floor Ragdoll Smash (88f)
            if (!_slam3Fired && t >= slamLeft3Time)
            {
                _slam3Fired = true;
                FireImpact(power: 1.30f, shakeDur: 0.30f, shakeAmp: 0.14f, isFinal: false);
                onRagdollSlam?.Invoke();
            }

            // Impact #4: Brutal Throw-Down Crash & Skid (110f)
            if (!_throwFired && t >= throwImpactTime)
            {
                _throwFired = true;
                FireImpact(power: 1.05f, shakeDur: 0.28f, shakeAmp: 0.105f, isFinal: false);
                onThrowImpact?.Invoke();
            }

            // Impact #5: FINISHING TWO-HANDED OVERHEAD CRUSH (156f)
            if (!_crushFired && t >= finalCrushTime)
            {
                _crushFired = true;
                FireImpact(power: 1.95f, shakeDur: 0.48f, shakeAmp: 0.19f, isFinal: true);
                onFinalCrush?.Invoke();
            }

            if (!loop && !_completeFired && t >= duration - 0.02f)
            {
                _completeFired = true;
                _isPlaying = false;
                _postCompleteElapsed = 0f;
                onCutsceneComplete?.Invoke();
            }
        }
        else if (_completeFired)
        {
            _postCompleteElapsed += Time.deltaTime;

            if (fadeOutOnComplete)
            {
                if (!_fadeCompleteFired)
                {
                    float fadeElapsed = _postCompleteElapsed - fadeOutDelay;
                    if (fadeElapsed >= 0f)
                    {
                        float p = Mathf.Clamp01(fadeElapsed / Mathf.Max(0.05f, fadeOutDuration));
                        // Smooth cinematic ease-in-out fade to black
                        float alpha = p * p * (3f - 2f * p);
                        if (vfx != null)
                            vfx.SetFadeOut(fadeOutColor, alpha);

                        if (p >= 1f)
                        {
                            _fadeCompleteFired = true;
                            _sceneLoadTimer = 0f;
                            onFadeOutComplete?.Invoke();
                        }
                    }
                }
                else if (!string.IsNullOrEmpty(nextSceneName))
                {
                    _sceneLoadTimer += Time.deltaTime;
                    if (_sceneLoadTimer >= postCutsceneDelay)
                    {
                        string target = nextSceneName;
                        nextSceneName = "";
                        Addressables.LoadSceneAsync(target);  // Title 등은 Addressables 씬
                    }
                }
            }
            else if (!string.IsNullOrEmpty(nextSceneName))
            {
                if (_postCompleteElapsed >= postCutsceneDelay)
                {
                    string target = nextSceneName;
                    nextSceneName = "";
                    Addressables.LoadSceneAsync(target);  // Title 등은 Addressables 씬
                }
            }
        }

        UpdateTorchFlicker();
    }

    private void FireImpact(float power, float shakeDur, float shakeAmp, bool isFinal)
    {
        TriggerShake(shakeDur, shakeAmp);
        if (vfx != null && marioTrackTarget != null)
            vfx.TriggerImpact(marioTrackTarget.position, power, isFinal);
    }

    private void LateUpdate()
    {
        float t = GetCutsceneTime(out float duration);
        if (!_isPlaying && _completeFired)
            t = duration;

        UpdateLowAngleDollyCamera(t);
    }

    private float GetCutsceneTime(out float duration)
    {
        if (director != null && director.playableAsset != null)
        {
            duration = (float)director.duration;
            return (float)director.time;
        }
        duration = 190f / 24f;
        return _elapsed;
    }

    private void TriggerShake(float duration, float intensity)
    {
        _shakeDuration = Mathf.Max(0.01f, duration);
        _shakeTimer = _shakeDuration;
        _shakeIntensity = intensity;
    }

    private void UpdateLowAngleDollyCamera(float t)
    {
        if (!enableLowAngleDolly || cameraTransform == null || marioTrackTarget == null)
            return;

        float frame = t * 24f;
        Vector3 mp = marioTrackTarget.position;
        Vector3 bp = bowserTrackTarget != null ? bowserTrackTarget.position : mp + Vector3.back * 1.2f;

        // Smooth act blend weights matching our 190-frame brutal horror choreography
        float bGrab = SmoothStep(37f, 46f, frame);
        float bSlams = SmoothStep(46f, 54f, frame) * (1f - SmoothStep(95f, 106f, frame));
        float bThrow = SmoothStep(102f, 114f, frame);
        float bLoom = SmoothStep(124f, 146f, frame);
        float bEnd = SmoothStep(168f, 190f, frame);

        // Anchor Z shifts subtly to Bowser during left-right ragdoll slams so BOTH slam zones fit cleanly in frame!
        float anchorZ = Mathf.Lerp(mp.z, bp.z, bSlams);
        float lead = chaseLeadDistance
            + 1.05f * bGrab
            - 0.85f * bThrow
            - 0.30f * bLoom
            + 0.65f * bEnd;

        float desiredZ = Mathf.Min(maxCorridorZ, anchorZ + lead);
        float desiredY = chaseLowHeight
            + 0.08f * bSlams
            - (chaseLowHeight - floorLowHeight) * bThrow
            - 0.02f * bLoom
            + 0.22f * bEnd;
        float lateralFactor = frame < 46f ? 0.28f : (frame < 102f ? 0.18f : 0.25f);
        float desiredX = mp.x * lateralFactor;

        if (frame <= 38f && chaseHandheldAmount > 0f)
        {
            desiredY += Mathf.Sin(frame * 0.95f) * chaseHandheldAmount;
            desiredX += Mathf.Cos(frame * 0.48f) * chaseHandheldAmount * 1.15f;
        }

        float slamDip = SmoothStep(153f, 157f, frame) * (1f - SmoothStep(168f, 178f, frame));
        float tgtX = mp.x * (frame < 46f ? 0.45f : (frame < 104f ? 0.35f : 0.40f));
        float tgtZ = Mathf.Lerp(mp.z, bp.z, 0.35f * bLoom);
        float tgtY = mp.y + 0.28f + 0.16f * bGrab - 0.12f * bThrow + 0.58f * bLoom - 0.12f * bEnd - 0.28f * slamDip;

        Vector3 desiredPos = new Vector3(desiredX, desiredY, desiredZ);
        Vector3 desiredLook = new Vector3(tgtX, tgtY, tgtZ);

        if (!_dollyInitialized)
        {
            _smoothedCamPos = desiredPos;
            _smoothedLookTarget = desiredLook;
            _dollyInitialized = true;
        }
        else
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            float factor = 1f - Mathf.Exp(-dollySmoothSpeed * dt);
            _smoothedCamPos = Vector3.Lerp(_smoothedCamPos, desiredPos, factor);
            _smoothedLookTarget = Vector3.Lerp(_smoothedLookTarget, desiredLook, factor * 0.94f);
        }

        Vector3 shakeOffset = Vector3.zero;
        if (_shakeTimer > 0f)
        {
            _shakeTimer -= Time.deltaTime;
            float n = Mathf.Clamp01(_shakeTimer / _shakeDuration);
            float amp = _shakeIntensity * n * n;
            float sx = (Mathf.PerlinNoise(Time.time * 50f, 0.31f) - 0.5f) * 2f * amp;
            float sy = (Mathf.PerlinNoise(0.73f, Time.time * 56f) - 0.5f) * 2f * amp;
            float sz = (Mathf.PerlinNoise(Time.time * 42f, 1.17f) - 0.5f) * 1.4f * amp;
            shakeOffset = new Vector3(sx, sy, sz);
        }

        cameraTransform.position = _smoothedCamPos + shakeOffset;
        cameraTransform.LookAt(_smoothedLookTarget);
    }

    private void UpdateTorchFlicker()
    {
        if (!flickerTorches || torchLights == null || _baseTorchIntensities == null)
            return;

        for (int i = 0; i < torchLights.Length; i++)
        {
            if (torchLights[i] == null)
                continue;
            float noise = Mathf.PerlinNoise(i * 3.7f, Time.time * flickerSpeed) - 0.5f;
            float pulse = Mathf.Sin(Time.time * (flickerSpeed * 1.7f) + i * 2.1f) * 0.25f;
            torchLights[i].intensity = Mathf.Max(0.2f, _baseTorchIntensities[i] + (noise + pulse) * flickerAmplitude);
        }
    }

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-5f, edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    private static Transform FindDeepChild(Transform parent, string targetName)
    {
        if (parent == null) return null;
        foreach (Transform child in parent)
        {
            if (child.name == targetName)
                return child;
            Transform found = FindDeepChild(child, targetName);
            if (found != null)
                return found;
        }
        return null;
    }

    private static bool WasReplayPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.R);
#endif
    }
}
