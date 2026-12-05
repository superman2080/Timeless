using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Lightweight procedural dungeon torch flame + rising glowing ember particle effect.
/// Shares cached URP Particle textures & materials across all tiled corridor torches
/// for zero realtime light overhead and smooth endless-runner performance.
/// </summary>
public class DungeonTorchFlame : MonoBehaviour
{
    [Header("Flame Placement (Local to Torch Root)")]
    public Vector3 flameLocalOffset = new Vector3(0f, 0.42f, 0.36f);
    public Transform emberCoreTransform;

    [Header("Flicker")]
    public float scalePulseAmount = 0.12f;
    public float scalePulseSpeed = 11.5f;

    private static Texture2D _sharedFlameTex;
    private static Material _sharedFlameMat;
    private static Material _sharedSparkMat;

    private Vector3 _baseEmberScale = Vector3.one;
    private float _phaseOffset;
    private bool _built;

    private void Awake()
    {
        _phaseOffset = Random.Range(0f, 100f);
        if (emberCoreTransform != null)
            _baseEmberScale = emberCoreTransform.localScale;

        EnsureSharedAssets();
        BuildParticlesIfNeeded();
    }

    private void OnEnable()
    {
        // Reset particle trails cleanly when tiled corridor recycles from pool!
        foreach (ParticleSystem ps in GetComponentsInChildren<ParticleSystem>(true))
        {
            ps.Clear(true);
            ps.Play(true);
        }
    }

    private void Update()
    {
        if (emberCoreTransform != null)
        {
            float n = Mathf.PerlinNoise(_phaseOffset, Time.time * scalePulseSpeed) - 0.5f;
            float s = 1f + n * 2f * scalePulseAmount;
            emberCoreTransform.localScale = new Vector3(
                _baseEmberScale.x * (0.94f + 0.06f * s),
                _baseEmberScale.y * s,
                _baseEmberScale.z * (0.94f + 0.06f * s));
        }
    }

    private void BuildParticlesIfNeeded()
    {
        if (_built) return;
        _built = true;

        // 1. Rising Warm Flame Core
        GameObject flameGo = new GameObject("Torch_FlamePS");
        flameGo.transform.SetParent(transform, false);
        flameGo.transform.localPosition = flameLocalOffset;

        ParticleSystem flamePS = flameGo.AddComponent<ParticleSystem>();
        flamePS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var fm = flamePS.main;
        fm.loop = true;
        fm.playOnAwake = true;
        fm.simulationSpace = ParticleSystemSimulationSpace.Local;
        fm.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.48f);
        fm.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 1.05f);
        fm.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.36f);
        fm.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        fm.maxParticles = 24;

        var fe = flamePS.emission;
        fe.enabled = true;
        fe.rateOverTime = 24f;

        var fs = flamePS.shape;
        fs.enabled = true;
        fs.shapeType = ParticleSystemShapeType.Cone;
        fs.angle = 12f;
        fs.radius = 0.045f;
        fs.rotation = new Vector3(-90f, 0f, 0f);

        var fsol = flamePS.sizeOverLifetime;
        fsol.enabled = true;
        fsol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.75f),
            new Keyframe(0.25f, 1.10f),
            new Keyframe(1f, 0.12f)));

        var fcol = flamePS.colorOverLifetime;
        fcol.enabled = true;
        Gradient fGrad = new Gradient();
        fGrad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1.0f, 0.92f, 0.55f), 0.0f),
                new GradientColorKey(new Color(1.0f, 0.45f, 0.08f), 0.45f),
                new GradientColorKey(new Color(0.75f, 0.12f, 0.02f), 1.0f)
            },
            new[]
            {
                new GradientAlphaKey(0.0f, 0.0f),
                new GradientAlphaKey(0.95f, 0.15f),
                new GradientAlphaKey(0.65f, 0.65f),
                new GradientAlphaKey(0.0f, 1.0f)
            });
        fcol.color = new ParticleSystem.MinMaxGradient(fGrad);

        var fNoise = flamePS.noise;
        fNoise.enabled = true;
        fNoise.strength = 0.18f;
        fNoise.frequency = 2.5f;

        var fRend = flameGo.GetComponent<ParticleSystemRenderer>();
        fRend.sharedMaterial = _sharedFlameMat;
        fRend.shadowCastingMode = ShadowCastingMode.Off;
        fRend.receiveShadows = false;
        flamePS.Play();

        // 2. Floating Rising Ember Sparks
        GameObject sparkGo = new GameObject("Torch_SparksPS");
        sparkGo.transform.SetParent(transform, false);
        sparkGo.transform.localPosition = flameLocalOffset + Vector3.up * 0.08f;

        ParticleSystem sparkPS = sparkGo.AddComponent<ParticleSystem>();
        sparkPS.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var sm = sparkPS.main;
        sm.loop = true;
        sm.playOnAwake = true;
        sm.simulationSpace = ParticleSystemSimulationSpace.Local;
        sm.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.25f);
        sm.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.45f);
        sm.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.055f);
        sm.maxParticles = 14;

        var se = sparkPS.emission;
        se.enabled = true;
        se.rateOverTime = 7f;

        var ss = sparkPS.shape;
        ss.enabled = true;
        ss.shapeType = ParticleSystemShapeType.Cone;
        ss.angle = 22f;
        ss.radius = 0.05f;
        ss.rotation = new Vector3(-90f, 0f, 0f);

        var scol = sparkPS.colorOverLifetime;
        scol.enabled = true;
        Gradient sGrad = new Gradient();
        sGrad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1.0f, 0.85f, 0.35f), 0.0f),
                new GradientColorKey(new Color(1.0f, 0.35f, 0.05f), 1.0f)
            },
            new[]
            {
                new GradientAlphaKey(0.95f, 0.0f),
                new GradientAlphaKey(0.85f, 0.55f),
                new GradientAlphaKey(0.0f, 1.0f)
            });
        scol.color = new ParticleSystem.MinMaxGradient(sGrad);

        var sNoise = sparkPS.noise;
        sNoise.enabled = true;
        sNoise.strength = 0.35f;
        sNoise.frequency = 1.8f;

        var sRend = sparkGo.GetComponent<ParticleSystemRenderer>();
        sRend.sharedMaterial = _sharedSparkMat;
        sRend.shadowCastingMode = ShadowCastingMode.Off;
        sRend.receiveShadows = false;
        sparkPS.Play();
    }

    private static void EnsureSharedAssets()
    {
        if (_sharedFlameTex == null)
        {
            const int size = 64;
            _sharedFlameTex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            _sharedFlameTex.wrapMode = TextureWrapMode.Clamp;
            Color[] cols = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a * (3f - 2f * a);
                    cols[y * size + x] = new Color(1f, 1f, 1f, a);
                }
            }
            _sharedFlameTex.SetPixels(cols);
            _sharedFlameTex.Apply();
        }

        if (_sharedFlameMat == null)
            _sharedFlameMat = CreateAdditiveParticleMat(_sharedFlameTex, new Color(1f, 0.85f, 0.65f, 1f));

        if (_sharedSparkMat == null)
            _sharedSparkMat = CreateAdditiveParticleMat(_sharedFlameTex, new Color(1f, 0.72f, 0.35f, 1f));
    }

    private static Material CreateAdditiveParticleMat(Texture2D tex, Color tint)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh == null) sh = Shader.Find("Sprites/Default");

        Material mat = new Material(sh);
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);

        // Additive glow blending for realistic bright torch flame!
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // Additive
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.One);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent;
        return mat;
    }
}
