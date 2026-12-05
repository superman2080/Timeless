using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds a reusable DungeonTorch.prefab (wrought-iron wall sconce + glowing ember core +
/// flickering flame & rising spark particle effect), mounts it cleanly onto the inward faces
/// of ModularCorridor_Dungeon.prefab's interior pillars, and aligns & bakes warm wall-torch
/// lights in GameScene.unity while preserving GameScene's existing lighting mood.
/// </summary>
[InitializeOnLoad]
public static class GameSceneTorchLightingEditor
{
    private const string GameScenePath = "Assets/01. Scenes/GameScene.unity";
    private const string DungeonCorridorPrefabPath = "Assets/07. Prefabs/Prefab_Background/ModularCorridor_Dungeon.prefab";
    private const string TorchPrefabPath = "Assets/07. Prefabs/Prefab_Background/DungeonTorch.prefab";
    private const string IronMatPath = "Assets/04. Animations/DeadCutscene/Materials/M_Dungeon_Iron.mat";
    private const string EmberMatPath = "Assets/04. Animations/DeadCutscene/Materials/M_Dungeon_TorchEmber.mat";

    private const string BakeLightsRootName = "CorridorBakeLights";
    private const string TorchGroupName = "TorchBakeLights";
    private const string ProbeGroupName = "CorridorLightProbes";
    private const string MountedTorchesRootName = "MountedWallTorches";
    private const string AutoRunPrefKey = "Timeless_DungeonTorchResourceAndBake_v3";

    // Matching the 4m modular corridor bay spacing used by LavaUnderglow_L/R_0..5
    private static readonly float[] TorchZPositions = { 4f, 0f, -4f, -8f, -12f, -16f };
    private const float TorchWallX = 3.05f;
    private const float TorchHeightY = 2.75f;

    // Warm dungeon torch color matching the cutscene torches
    private static readonly Color TorchColor = new Color(1.0f, 0.46f, 0.15f, 1f);
    private const float TorchIntensity = 2.35f;
    private const float TorchRange = 7.0f;

    static GameSceneTorchLightingEditor()
    {
        // Defer two ticks so Deadcutscene rollback runs cleanly before GameScene bake starts
        EditorApplication.delayCall += () => EditorApplication.delayCall += TryAutoSetupOnce;
    }

    private static void TryAutoSetupOnce()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Lightmapping.isRunning)
            return;

        if (EditorPrefs.GetBool(AutoRunPrefKey, false))
            return;

        if (!File.Exists(GameScenePath) || !File.Exists(DungeonCorridorPrefabPath))
            return;

        Scene activeScene = SceneManager.GetActiveScene();
        if (activeScene.isDirty)
        {
            Debug.LogWarning("[GameSceneTorchLightingEditor] Active scene has unsaved changes. Save it and run 'Tools/Timeless/Add Dungeon Torches & Bake (GameScene)'.");
            return;
        }

        ApplyTorchesAndBake(autoBake: true);
    }

    [MenuItem("Tools/Timeless/Add Dungeon Torches & Bake (GameScene)")]
    public static void ApplyAndBakeMenu()
    {
        ApplyTorchesAndBake(autoBake: true);
    }

    [MenuItem("Tools/Timeless/Remove Dungeon Torches (GameScene)")]
    public static void RemoveTorchesMenu()
    {
        // Remove mounted torches from ModularCorridor_Dungeon.prefab
        if (File.Exists(DungeonCorridorPrefabPath))
        {
            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(DungeonCorridorPrefabPath);
            Transform mounted = prefabRoot.transform.Find(MountedTorchesRootName);
            if (mounted != null)
            {
                Object.DestroyImmediate(mounted.gameObject);
                PrefabUtility.SaveAsPrefabAsset(prefabRoot, DungeonCorridorPrefabPath);
            }
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }

        if (!EnsureGameSceneOpen(allowPrompt: true, out Scene scene))
            return;

        GameObject bakeRoot = FindRootObject(scene, BakeLightsRootName);
        if (bakeRoot != null)
        {
            Transform torchGroup = bakeRoot.transform.Find(TorchGroupName);
            if (torchGroup != null)
            {
                Object.DestroyImmediate(torchGroup.gameObject);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, GameScenePath);
                StartAsyncBakeAndSave();
                Debug.Log("[GameSceneTorchLightingEditor] Removed dungeon torches and started re-bake.");
            }
        }
    }

    public static void ApplyTorchesAndBake(bool autoBake)
    {
        // 1. Build reusable DungeonTorch.prefab (iron sconce + glowing ember + flame/spark VFX)
        GameObject torchPrefab = CreateOrUpdateTorchPrefab();

        // 2. Mount torches cleanly on interior pillars (1..5) of ModularCorridor_Dungeon.prefab
        if (torchPrefab != null && File.Exists(DungeonCorridorPrefabPath))
            MountTorchesOnDungeonCorridorPrefab(torchPrefab);

        // 3. Add/update aligned baked torch lights in GameScene.unity (preserving all existing lights & ambiance!)
        if (!EnsureGameSceneOpen(allowPrompt: !autoBake, out Scene scene))
            return;

        GameObject bakeRoot = FindRootObject(scene, BakeLightsRootName);
        if (bakeRoot == null)
        {
            bakeRoot = new GameObject(BakeLightsRootName);
            SceneManager.MoveGameObjectToScene(bakeRoot, scene);
        }

        Transform existingTorchGroup = bakeRoot.transform.Find(TorchGroupName);
        if (existingTorchGroup != null)
            Object.DestroyImmediate(existingTorchGroup.gameObject);

        GameObject torchGroup = new GameObject(TorchGroupName);
        torchGroup.transform.SetParent(bakeRoot.transform, false);

        for (int i = 0; i < TorchZPositions.Length; i++)
        {
            float z = TorchZPositions[i];
            CreateBakedTorchLight($"TorchBake_L_{i}", torchGroup.transform, new Vector3(TorchWallX, TorchHeightY, z));
            CreateBakedTorchLight($"TorchBake_R_{i}", torchGroup.transform, new Vector3(-TorchWallX, TorchHeightY, z));
        }

        // Keep existing probes + ensure upper torch-height probe layer exists
        GameObject probeGo = FindRootObject(scene, ProbeGroupName);
        if (probeGo != null)
        {
            LightProbeGroup lpg = probeGo.GetComponent<LightProbeGroup>();
            if (lpg != null)
                AddUpperTorchProbeLayer(lpg, upperY: 2.5f);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, GameScenePath);
        AssetDatabase.SaveAssets();
        EditorPrefs.SetBool(AutoRunPrefKey, true);

        if (autoBake)
            StartAsyncBakeAndSave();

        Debug.Log("[GameSceneTorchLightingEditor] Mounted wall torches + flame VFX onto ModularCorridor_Dungeon.prefab and aligned baked torch lights in GameScene.unity!");
    }

    private static GameObject CreateOrUpdateTorchPrefab()
    {
        Material ironMat = AssetDatabase.LoadAssetAtPath<Material>(IronMatPath);
        Material emberMat = AssetDatabase.LoadAssetAtPath<Material>(EmberMatPath);

        if (ironMat == null)
            ironMat = CreateSimpleUrpMat(IronMatPath, new Color(0.10f, 0.095f, 0.09f, 1f), 0.85f, 0.45f, null);
        if (emberMat == null)
            emberMat = CreateSimpleUrpMat(EmberMatPath, new Color(1.0f, 0.52f, 0.12f, 1f), 0.0f, 0.2f, new Color(4.5f, 1.5f, 0.25f, 1f));

        GameObject root = new GameObject("DungeonTorch");

        // Wrought-iron wall sconce projecting along +Z (origin = exact pillar mount point)
        CreatePart(PrimitiveType.Cube, "Backplate", root.transform, new Vector3(0f, 0f, 0.03f), Vector3.zero, new Vector3(0.16f, 0.42f, 0.06f), ironMat);
        CreatePart(PrimitiveType.Cube, "BandTop", root.transform, new Vector3(0f, 0.14f, 0.055f), Vector3.zero, new Vector3(0.19f, 0.05f, 0.04f), ironMat);
        CreatePart(PrimitiveType.Cube, "BandBottom", root.transform, new Vector3(0f, -0.14f, 0.055f), Vector3.zero, new Vector3(0.19f, 0.05f, 0.04f), ironMat);
        CreatePart(PrimitiveType.Cube, "Arm", root.transform, new Vector3(0f, 0.04f, 0.17f), Vector3.zero, new Vector3(0.065f, 0.065f, 0.28f), ironMat);
        CreatePart(PrimitiveType.Cube, "Strut", root.transform, new Vector3(0f, -0.06f, 0.13f), new Vector3(-38f, 0f, 0f), new Vector3(0.045f, 0.045f, 0.24f), ironMat);
        CreatePart(PrimitiveType.Cylinder, "Shaft", root.transform, new Vector3(0f, 0.13f, 0.31f), new Vector3(14f, 0f, 0f), new Vector3(0.085f, 0.20f, 0.085f), ironMat);
        CreatePart(PrimitiveType.Cylinder, "BrazierCup", root.transform, new Vector3(0f, 0.31f, 0.36f), new Vector3(10f, 0f, 0f), new Vector3(0.22f, 0.085f, 0.22f), ironMat);

        GameObject emberGo = CreatePart(PrimitiveType.Sphere, "EmberCore", root.transform, new Vector3(0f, 0.40f, 0.37f), Vector3.zero, new Vector3(0.15f, 0.18f, 0.15f), emberMat);

        DungeonTorchFlame flame = root.AddComponent<DungeonTorchFlame>();
        flame.flameLocalOffset = new Vector3(0f, 0.44f, 0.37f);
        flame.emberCoreTransform = emberGo.transform;

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, TorchPrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static void MountTorchesOnDungeonCorridorPrefab(GameObject torchPrefab)
    {
        GameObject prefabRoot = PrefabUtility.LoadPrefabContents(DungeonCorridorPrefabPath);
        try
        {
            Transform existing = prefabRoot.transform.Find(MountedTorchesRootName);
            if (existing != null)
                Object.DestroyImmediate(existing.gameObject);

            GameObject mountRoot = new GameObject(MountedTorchesRootName);
            mountRoot.transform.SetParent(prefabRoot.transform, false);

            int placed = 0;
            foreach (Transform t in prefabRoot.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("Pillar_L_") && !t.name.StartsWith("Pillar_R_"))
                    continue;

                // Skip boundary seam pillars 0 and 6 so adjacent tiled corridors never overlap torches!
                if (t.name.EndsWith("_0") || t.name.EndsWith("_6"))
                    continue;

                Renderer r = t.GetComponent<Renderer>();
                if (r == null)
                    continue;

                Bounds b = r.bounds; // In prefab root space since root is at identity
                float inwardSign = b.center.x > 0f ? -1f : 1f;

                // Flush against inward side of pillar shaft at authentic dungeon torch height
                float mountX = b.center.x + inwardSign * (b.extents.x * 0.48f);
                float mountY = b.min.y + 2.25f;
                float mountZ = b.center.z;

                GameObject torchInst = (GameObject)PrefabUtility.InstantiatePrefab(torchPrefab);
                torchInst.name = "Torch_" + t.name;
                torchInst.transform.SetParent(mountRoot.transform, false);
                torchInst.transform.localPosition = new Vector3(mountX, mountY, mountZ);
                torchInst.transform.localRotation = Quaternion.LookRotation(new Vector3(inwardSign, 0f, 0f), Vector3.up);
                torchInst.transform.localScale = Vector3.one * 1.15f;
                placed++;
            }

            PrefabUtility.SaveAsPrefabAsset(prefabRoot, DungeonCorridorPrefabPath);
            Debug.Log($"[GameSceneTorchLightingEditor] Mounted {placed} DungeonTorch instances with flame VFX on ModularCorridor_Dungeon.prefab.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(prefabRoot);
        }
    }

    private static GameObject CreatePart(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 localEuler, Vector3 localScale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Collider col = go.GetComponent<Collider>();
        if (col != null) Object.DestroyImmediate(col);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(localEuler);
        go.transform.localScale = localScale;
        Renderer r = go.GetComponent<Renderer>();
        if (r != null && mat != null)
        {
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        return go;
    }

    private static Material CreateSimpleUrpMat(string path, Color color, float metallic, float smoothness, Color? emission)
    {
        string dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            Directory.CreateDirectory(dir);

        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");
        Material mat = new Material(sh);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (emission.HasValue)
        {
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission.Value);
        }
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private static void CreateBakedTorchLight(string name, Transform parent, Vector3 localPos)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;

        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.lightmapBakeType = LightmapBakeType.Baked;
        l.color = TorchColor;
        l.intensity = TorchIntensity;
        l.range = TorchRange;
        l.shadows = LightShadows.None;

        if (go.GetComponent<UniversalAdditionalLightData>() == null)
            go.AddComponent<UniversalAdditionalLightData>();
    }

    private static void AddUpperTorchProbeLayer(LightProbeGroup lpg, float upperY)
    {
        Vector3[] existing = lpg.probePositions;
        if (existing == null || existing.Length == 0)
            return;

        foreach (Vector3 p in existing)
        {
            if (p.y > upperY - 0.35f)
                return;
        }

        var list = new List<Vector3>(existing);
        var addedXZ = new HashSet<string>();
        foreach (Vector3 p in existing)
        {
            string key = $"{Mathf.RoundToInt(p.x * 10)}_{Mathf.RoundToInt(p.z * 10)}";
            if (addedXZ.Add(key))
                list.Add(new Vector3(p.x, upperY, p.z));
        }

        lpg.probePositions = list.ToArray();
        EditorUtility.SetDirty(lpg);
    }

    private static void StartAsyncBakeAndSave()
    {
        if (Lightmapping.isRunning)
            Lightmapping.Cancel();

        Lightmapping.bakeCompleted -= OnBakeCompleted;
        Lightmapping.bakeCompleted += OnBakeCompleted;

        bool started = Lightmapping.BakeAsync();
        if (started)
            Debug.Log("[GameSceneTorchLightingEditor] Started async lightmap/probe bake for GameScene.unity...");
        else
            Debug.LogWarning("[GameSceneTorchLightingEditor] Could not start async bake automatically. Please click 'Generate Lighting' in Window -> Rendering -> Lighting.");
    }

    private static void OnBakeCompleted()
    {
        Lightmapping.bakeCompleted -= OnBakeCompleted;
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path == GameScenePath)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, GameScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[GameSceneTorchLightingEditor] Baked torch lighting completed and saved to GameScene.unity!");
        }
    }

    private static bool EnsureGameSceneOpen(bool allowPrompt, out Scene scene)
    {
        scene = SceneManager.GetActiveScene();
        if (scene.path == GameScenePath)
            return true;

        if (scene.isDirty)
        {
            if (!allowPrompt || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return false;
        }

        scene = EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
        return scene.IsValid();
    }

    private static GameObject FindRootObject(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == name)
                return root;
        }
        return null;
    }
}
