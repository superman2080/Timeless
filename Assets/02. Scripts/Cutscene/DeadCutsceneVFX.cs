using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// Self-contained URP horror VFX system for the Deadcutscene:
/// - Ground shockwave dust clouds & flying stone debris chips
/// - Directional arterial blood spray & dark blood mist
/// - Persistent wet glistening blood stains & slowly expanding final blood pool on the dungeon floor
/// - Screen-edge horror blood flash & lens blood splatter vignette overlay
/// Uses procedural alpha textures and standard URP shaders so it works out of the box with zero missing assets.
/// </summary>
public class DeadCutsceneVFX : MonoBehaviour
{
    [Header("VFX Toggles & Intensity")]
    public bool enableDust = true;
    public bool enableBlood = true;
    public bool enableScreenSplatter = true;
    [Range(0.2f, 2.5f)] public float dustIntensity = 1.15f;
    [Range(0.2f, 2.5f)] public float bloodIntensity = 1.25f;

    [Header("Blood Pool Settings")]
    public float floorY = 0.015f;
    public float finalBloodPoolMaxScale = 2.35f;
    public float finalBloodPoolGrowDuration = 1.6f;

    private ParticleSystem _dustPS;
    private ParticleSystem _debrisPS;
    private ParticleSystem _bloodSprayPS;
    private ParticleSystem _bloodMistPS;

    private Material _bloodPoolMat;
    private Texture2D _dustTex;
    private Texture2D _bloodDropTex;
    private Texture2D _bloodPoolTex;
    private Texture2D _screenVignetteTex;

    private Canvas _overlayCanvas;
    private RawImage _hitFlashImage;
    private RawImage _lensBloodImage;
    private RawImage _fadeOutImage;
    private float _hitFlashAlpha;
    private float _lensBloodTargetAlpha;
    private float _lensBloodCurrentAlpha;

    private readonly List<GameObject> _spawnedStains = new List<GameObject>();
    private Transform _expandingPool;
    private float _expandingPoolElapsed;
    private float _expandingPoolStartScale;
    private float _expandingPoolEndScale;

    private void Awake()
    {
        BuildProceduralTextures();
        BuildParticleSystems();
        BuildBloodPoolMaterial();
        BuildScreenOverlay();
    }

    private void Update()
    {
        // Smoothly grow final blood pool under crushed Mario
        if (_expandingPool != null && _expandingPoolElapsed < finalBloodPoolGrowDuration)
        {
            _expandingPoolElapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_expandingPoolElapsed / Mathf.Max(0.05f, finalBloodPoolGrowDuration));
            // Ease-out organic spreading
            float ease = 1f - Mathf.Pow(1f - t, 3f);
            float s = Mathf.Lerp(_expandingPoolStartScale, _expandingPoolEndScale, ease);
            _expandingPool.localScale = new Vector3(s, s, 1f);
        }

        // Decay red impact flash
        if (_hitFlashImage != null && _hitFlashAlpha > 0.001f)
        {
            _hitFlashAlpha = Mathf.MoveTowards(_hitFlashAlpha, 0f, Time.deltaTime * 2.2f);
            _hitFlashImage.color = new Color(0.55f, 0.01f, 0.02f, _hitFlashAlpha);
        }

        // Smoothly ramp camera lens blood splatter vignette
        if (_lensBloodImage != null && !Mathf.Approximately(_lensBloodCurrentAlpha, _lensBloodTargetAlpha))
        {
            _lensBloodCurrentAlpha = Mathf.MoveTowards(_lensBloodCurrentAlpha, _lensBloodTargetAlpha, Time.deltaTime * 3.5f);
            _lensBloodImage.color = new Color(0.45f, 0.01f, 0.02f, _lensBloodCurrentAlpha);
        }
    }

    public void ResetVFX()
    {
        if (_dustPS != null) _dustPS.Clear();
        if (_debrisPS != null) _debrisPS.Clear();
        if (_bloodSprayPS != null) _bloodSprayPS.Clear();
        if (_bloodMistPS != null) _bloodMistPS.Clear();

        foreach (GameObject go in _spawnedStains)
        {
            if (go != null) Destroy(go);
        }
        _spawnedStains.Clear();
        _expandingPool = null;
        _expandingPoolElapsed = 0f;

        _hitFlashAlpha = 0f;
        _lensBloodTargetAlpha = 0f;
        _lensBloodCurrentAlpha = 0f;
        if (_hitFlashImage != null) _hitFlashImage.color = Color.clear;
        if (_lensBloodImage != null) _lensBloodImage.color = Color.clear;
        if (_fadeOutImage != null) _fadeOutImage.color = Color.clear;
    }

    public void SetFadeOut(Color color, float alpha)
    {
        if (_fadeOutImage == null)
            return;
        color.a = Mathf.Clamp01(alpha);
        _fadeOutImage.color = color;
    }

    /// <summary>
    /// Fires synchronized dust cloud, stone chips, directional blood spray, floor blood stain, and screen blood flash.
    /// power: ~0.8-1.1 for left/right floor slams, ~1.8-2.0 for the final two-handed crush.
    /// </summary>
    public void TriggerImpact(Vector3 worldPos, float power = 1.0f, bool isFinalCrush = false)
    {
        Vector3 groundPos = new Vector3(worldPos.x, floorY + 0.04f, worldPos.z);
        Vector3 bodyPos = new Vector3(worldPos.x, Mathf.Max(0.18f, worldPos.y), worldPos.z);

        // 1. Shockwave Dust Cloud + Stone Chips
        if (enableDust)
        {
            if (_dustPS != null)
            {
                _dustPS.transform.position = groundPos;
                int count = Mathf.RoundToInt((isFinalCrush ? 55 : 28) * power * dustIntensity);
                var emit = new ParticleSystem.EmitParams { applyShapeToPosition = true };
                _dustPS.Emit(emit, count);
            }
            if (_debrisPS != null)
            {
                _debrisPS.transform.position = groundPos + Vector3.up * 0.04f;
                int count = Mathf.RoundToInt((isFinalCrush ? 34 : 16) * power * dustIntensity);
                _debrisPS.Emit(count);
            }
        }

        // 2. Arterial Blood Spray + Dark Blood Mist + Wet Floor Stain / Expanding Pool
        if (enableBlood)
        {
            if (_bloodSprayPS != null)
            {
                _bloodSprayPS.transform.position = bodyPos;
                int count = Mathf.RoundToInt((isFinalCrush ? 95 : 40) * power * bloodIntensity);
                _bloodSprayPS.Emit(count);
            }
            if (_bloodMistPS != null)
            {
                _bloodMistPS.transform.position = bodyPos;
                int count = Mathf.RoundToInt((isFinalCrush ? 26 : 12) * power * bloodIntensity);
                _bloodMistPS.Emit(count);
            }

            SpawnFloorBloodStain(
                new Vector3(worldPos.x, floorY + _spawnedStains.Count * 0.0015f, worldPos.z),
                isFinalCrush ? 0.55f : (0.65f * power),
                isFinalCrush ? finalBloodPoolMaxScale : (0.95f * power),
                isFinalCrush);
        }

        // 3. Horror Screen Hit Flash & Cumulative Lens Blood Splatter
        if (enableScreenSplatter)
        {
            _hitFlashAlpha = Mathf.Clamp(isFinalCrush ? 0.42f : (0.14f * power), 0f, 0.50f);
            float addLens = isFinalCrush ? 0.55f : (0.12f * power);
            _lensBloodTargetAlpha = Mathf.Clamp(_lensBloodTargetAlpha + addLens, 0f, 0.82f);
        }
    }

    private void SpawnFloorBloodStain(Vector3 pos, float startScale, float endScale, bool slowExpand)
    {
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = slowExpand ? "BloodPool_Final" : "BloodStain";
        Destroy(quad.GetComponent<Collider>());
        quad.transform.SetParent(transform, true);
        quad.transform.position = pos;
        quad.transform.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0f);
        quad.transform.localScale = new Vector3(startScale, startScale, 1f);

        Renderer r = quad.GetComponent<Renderer>();
        r.sharedMaterial = _bloodPoolMat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = true;

        _spawnedStains.Add(quad);

        if (slowExpand)
        {
            _expandingPool = quad.transform;
            _expandingPoolElapsed = 0f;
            _expandingPoolStartScale = startScale;
            _expandingPoolEndScale = endScale;
        }
        else
        {
            quad.transform.localScale = new Vector3(endScale, endScale, 1f);
        }
    }

    private void BuildParticleSystems()
    {
        Material dustMat = CreateParticleMat(_dustTex, new Color(0.54f, 0.49f, 0.45f, 0.72f));
        Material debrisMat = CreateParticleMat(_bloodDropTex, new Color(0.24f, 0.22f, 0.21f, 0.95f));
        Material bloodSprayMat = CreateParticleMat(_bloodDropTex, new Color(0.65f, 0.02f, 0.03f, 0.95f));
        Material bloodMistMat = CreateParticleMat(_dustTex, new Color(0.45f, 0.01f, 0.02f, 0.65f));

        // 1. Expanding Ground Shockwave Dust Cloud
        _dustPS = CreateBasePS("VFX_DustCloud", dustMat, ParticleSystemRenderMode.Billboard);
        var dm = _dustPS.main;
        dm.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.35f);
        dm.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 4.2f);
        dm.startSize = new ParticleSystem.MinMaxCurve(0.32f, 0.78f);
        dm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        dm.gravityModifier = -0.06f;
        dm.maxParticles = 250;
        var ds = _dustPS.shape;
        ds.shapeType = ParticleSystemShapeType.Circle;
        ds.radius = 0.28f;
        ds.rotation = new Vector3(-90f, 0f, 0f);
        var dDrag = _dustPS.limitVelocityOverLifetime;
        dDrag.enabled = true;
        dDrag.dampen = 0.14f;
        dDrag.limit = 0.5f;
        ConfigureSizeAndAlpha(_dustPS, 0.55f, 2.3f, 0.68f);

        // 2. Flying Dungeon Stone Chips / Debris
        _debrisPS = CreateBasePS("VFX_StoneDebris", debrisMat, ParticleSystemRenderMode.Billboard);
        var bm = _debrisPS.main;
        bm.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
        bm.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.8f);
        bm.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.11f);
        bm.gravityModifier = 2.4f;
        bm.maxParticles = 200;
        var bs = _debrisPS.shape;
        bs.shapeType = ParticleSystemShapeType.Hemisphere;
        bs.radius = 0.22f;
        var bCol = _debrisPS.collision;
        bCol.enabled = true;
        bCol.type = ParticleSystemCollisionType.Planes;
        bCol.bounce = 0.35f;
        bCol.dampen = 0.35f;
        GameObject floorPlane = new GameObject("VFX_FloorCollisionPlane");
        floorPlane.transform.SetParent(transform, false);
        floorPlane.transform.position = new Vector3(0f, floorY, 0f);
        bCol.SetPlane(0, floorPlane.transform);

        // 3. High-Velocity Brutal Blood Splatter Spray
        _bloodSprayPS = CreateBasePS("VFX_BloodSpray", bloodSprayMat, ParticleSystemRenderMode.Stretch);
        var bsm = _bloodSprayPS.main;
        bsm.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 1.05f);
        bsm.startSpeed = new ParticleSystem.MinMaxCurve(2.6f, 7.2f);
        bsm.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.19f);
        bsm.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.52f, 0.015f, 0.02f, 1f),
            new Color(0.18f, 0.004f, 0.008f, 1f));
        bsm.gravityModifier = 2.0f;
        bsm.maxParticles = 400;
        var bss = _bloodSprayPS.shape;
        bss.shapeType = ParticleSystemShapeType.Hemisphere;
        bss.radius = 0.18f;
        var bsr = _bloodSprayPS.GetComponent<ParticleSystemRenderer>();
        bsr.velocityScale = 0.09f;
        bsr.lengthScale = 1.6f;
        var bsCol = _bloodSprayPS.collision;
        bsCol.enabled = true;
        bsCol.type = ParticleSystemCollisionType.Planes;
        bsCol.bounce = 0.08f;
        bsCol.dampen = 0.85f;
        bsCol.SetPlane(0, floorPlane.transform);
        ConfigureSizeAndAlpha(_bloodSprayPS, 1.0f, 0.45f, 0.96f);

        // 4. Heavy Crimson Blood Mist Cloud
        _bloodMistPS = CreateBasePS("VFX_BloodMist", bloodMistMat, ParticleSystemRenderMode.Billboard);
        var bmm = _bloodMistPS.main;
        bmm.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.90f);
        bmm.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.5f);
        bmm.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.68f);
        bmm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        bmm.gravityModifier = 0.25f;
        bmm.maxParticles = 150;
        var bms = _bloodMistPS.shape;
        bms.shapeType = ParticleSystemShapeType.Sphere;
        bms.radius = 0.20f;
        ConfigureSizeAndAlpha(_bloodMistPS, 0.65f, 1.95f, 0.62f);
    }

    private ParticleSystem CreateBasePS(string goName, Material mat, ParticleSystemRenderMode renderMode)
    {
        GameObject go = new GameObject(goName);
        go.transform.SetParent(transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var em = ps.emission;
        em.enabled = false; // Burst-driven only via Emit()

        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.renderMode = renderMode;
        rend.sharedMaterial = mat;
        rend.shadowCastingMode = ShadowCastingMode.Off;
        rend.receiveShadows = false;
        return ps;
    }

    private static void ConfigureSizeAndAlpha(ParticleSystem ps, float startSizeMul, float endSizeMul, float peakAlpha)
    {
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        AnimationCurve sc = new AnimationCurve(
            new Keyframe(0f, startSizeMul),
            new Keyframe(1f, endSizeMul));
        sol.size = new ParticleSystem.MinMaxCurve(1f, sc);

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(peakAlpha, 0.12f),
                new GradientAlphaKey(peakAlpha * 0.7f, 0.55f),
                new GradientAlphaKey(0f, 1f)
            });
        col.color = new ParticleSystem.MinMaxGradient(grad);
    }

    private Material CreateParticleMat(Texture2D tex, Color tint)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) sh = Shader.Find("Sprites/Default");

        Material mat = new Material(sh);
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);

        // Configure URP Transparent Alpha Blending
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent;
        return mat;
    }

    private void BuildBloodPoolMaterial()
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");
        _bloodPoolMat = new Material(sh);
        if (_bloodPoolMat.HasProperty("_BaseMap")) _bloodPoolMat.SetTexture("_BaseMap", _bloodPoolTex);
        if (_bloodPoolMat.HasProperty("_BaseColor")) _bloodPoolMat.SetColor("_BaseColor", new Color(0.28f, 0.008f, 0.012f, 0.94f));
        if (_bloodPoolMat.HasProperty("_Metallic")) _bloodPoolMat.SetFloat("_Metallic", 0.05f);
        if (_bloodPoolMat.HasProperty("_Smoothness")) _bloodPoolMat.SetFloat("_Smoothness", 0.90f); // Wet glistening crimson sheen!

        if (_bloodPoolMat.HasProperty("_Surface")) _bloodPoolMat.SetFloat("_Surface", 1f);
        if (_bloodPoolMat.HasProperty("_Blend")) _bloodPoolMat.SetFloat("_Blend", 0f);
        if (_bloodPoolMat.HasProperty("_SrcBlend")) _bloodPoolMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (_bloodPoolMat.HasProperty("_DstBlend")) _bloodPoolMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (_bloodPoolMat.HasProperty("_ZWrite")) _bloodPoolMat.SetFloat("_ZWrite", 0f);
        _bloodPoolMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        _bloodPoolMat.SetOverrideTag("RenderType", "Transparent");
        _bloodPoolMat.renderQueue = (int)RenderQueue.Transparent - 1;
    }

    private void BuildScreenOverlay()
    {
        GameObject canvasGo = new GameObject("VFX_HorrorBloodOverlay");
        canvasGo.transform.SetParent(transform, false);
        _overlayCanvas = canvasGo.AddComponent<Canvas>();
        _overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _overlayCanvas.sortingOrder = 50;

        // 1. Brief full-screen impact crimson flash
        GameObject flashGo = new GameObject("HitFlash");
        flashGo.transform.SetParent(canvasGo.transform, false);
        _hitFlashImage = flashGo.AddComponent<RawImage>();
        _hitFlashImage.color = Color.clear;
        _hitFlashImage.raycastTarget = false;
        StretchFull(_hitFlashImage.rectTransform);

        // 2. Cumulative blood-splattered horror lens vignette
        GameObject lensGo = new GameObject("LensBloodSplatter");
        lensGo.transform.SetParent(canvasGo.transform, false);
        _lensBloodImage = lensGo.AddComponent<RawImage>();
        _lensBloodImage.texture = _screenVignetteTex;
        _lensBloodImage.color = Color.clear;
        _lensBloodImage.raycastTarget = false;
        StretchFull(_lensBloodImage.rectTransform);

        // 3. Top-most full-screen fade-out overlay (fades cleanly over both scene and blood vignette)
        GameObject fadeGo = new GameObject("FadeOutOverlay");
        fadeGo.transform.SetParent(canvasGo.transform, false);
        _fadeOutImage = fadeGo.AddComponent<RawImage>();
        _fadeOutImage.color = Color.clear;
        _fadeOutImage.raycastTarget = false;
        StretchFull(_fadeOutImage.rectTransform);
    }

    private static void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private void BuildProceduralTextures()
    {
        // Soft radial noise cloud for dust & mist
        _dustTex = GenerateRadialBlobTex(128, 3.2f, 0.35f, 1.8f, 11.3f);
        // Tighter organic jagged splatter for blood droplets
        _bloodDropTex = GenerateRadialBlobTex(128, 5.5f, 0.45f, 3.2f, 27.7f);
        // Irregular organic blood pool with ragged edge + satellite droplets
        _bloodPoolTex = GenerateBloodPoolTex(256);
        // Screen-edge horror blood vignette + splatters
        _screenVignetteTex = GenerateScreenBloodVignetteTex(256);
    }

    private static Texture2D GenerateRadialBlobTex(int size, float noiseFreq, float noiseAmp, float edgeSharpness, float seed)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color[] cols = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            float ny = (y / (float)(size - 1)) * 2f - 1f;
            for (int x = 0; x < size; x++)
            {
                float nx = (x / (float)(size - 1)) * 2f - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float n = Mathf.PerlinNoise(nx * noiseFreq + seed, ny * noiseFreq + seed) * 2f - 1f;
                float d = r + n * noiseAmp;
                float a = Mathf.Clamp01(1f - d);
                a = Mathf.Pow(a, edgeSharpness);
                cols[y * size + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels(cols);
        tex.Apply();
        return tex;
    }

    private static Texture2D GenerateBloodPoolTex(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color[] cols = new Color[size * size];

        // Deterministic satellite splatter drops around main pool
        Vector3[] drops =
        {
            new Vector3(0.62f, 0.35f, 0.14f), new Vector3(-0.68f, 0.22f, 0.11f),
            new Vector3(0.40f, -0.66f, 0.13f), new Vector3(-0.48f, -0.55f, 0.16f),
            new Vector3(0.76f, -0.25f, 0.08f), new Vector3(-0.22f, 0.74f, 0.10f),
            new Vector3(0.18f, 0.68f, 0.07f), new Vector3(-0.74f, -0.15f, 0.08f)
        };

        for (int y = 0; y < size; y++)
        {
            float ny = (y / (float)(size - 1)) * 2f - 1f;
            for (int x = 0; x < size; x++)
            {
                float nx = (x / (float)(size - 1)) * 2f - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float n1 = Mathf.PerlinNoise(nx * 2.6f + 7.1f, ny * 2.6f + 4.3f) * 2f - 1f;
                float n2 = Mathf.PerlinNoise(nx * 6.5f + 19.4f, ny * 6.5f + 13.7f) * 2f - 1f;

                float poolVal = Mathf.Clamp01((0.68f - (r + n1 * 0.18f + n2 * 0.06f)) * 7.5f);
                float dropVal = 0f;
                for (int i = 0; i < drops.Length; i++)
                {
                    float dr = Vector2.Distance(new Vector2(nx, ny), new Vector2(drops[i].x, drops[i].y));
                    float dv = Mathf.Clamp01((drops[i].z - (dr + n2 * 0.03f)) * 14f);
                    dropVal = Mathf.Max(dropVal, dv);
                }

                float alpha = Mathf.Max(poolVal, dropVal);
                // Darker coagulated center, slightly brighter crimson rim
                float shade = Mathf.Lerp(1.0f, 0.55f, Mathf.Clamp01(1f - r));
                cols[y * size + x] = new Color(shade, shade * 0.35f, shade * 0.35f, alpha);
            }
        }
        tex.SetPixels(cols);
        tex.Apply();
        return tex;
    }

    private static Texture2D GenerateScreenBloodVignetteTex(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color[] cols = new Color[size * size];

        // Irregular blood splashes around screen corners/edges
        Vector3[] splats =
        {
            new Vector3(-0.78f, 0.72f, 0.26f), new Vector3(0.82f, 0.66f, 0.24f),
            new Vector3(-0.84f, -0.58f, 0.30f), new Vector3(0.75f, -0.68f, 0.28f),
            new Vector3(0.15f, 0.88f, 0.18f), new Vector3(-0.42f, -0.84f, 0.22f),
            new Vector3(0.55f, 0.42f, 0.10f), new Vector3(-0.52f, 0.28f, 0.09f)
        };

        for (int y = 0; y < size; y++)
        {
            float ny = (y / (float)(size - 1)) * 2f - 1f;
            for (int x = 0; x < size; x++)
            {
                float nx = (x / (float)(size - 1)) * 2f - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                float n = Mathf.PerlinNoise(nx * 5.2f + 31.1f, ny * 5.2f + 17.8f) * 2f - 1f;

                // Soft horror vignette ring at outer screen edge
                float vig = Mathf.Clamp01((r - 0.62f + n * 0.12f) * 1.45f);
                vig *= vig;

                float splatVal = 0f;
                for (int i = 0; i < splats.Length; i++)
                {
                    float dr = Vector2.Distance(new Vector2(nx, ny), new Vector2(splats[i].x, splats[i].y));
                    float sv = Mathf.Clamp01((splats[i].z - (dr + n * 0.07f)) * 9f);
                    splatVal = Mathf.Max(splatVal, sv * 0.85f);
                }

                float alpha = Mathf.Clamp01(Mathf.Max(vig * 0.85f, splatVal));
                cols[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }
        tex.SetPixels(cols);
        tex.Apply();
        return tex;
    }
}
