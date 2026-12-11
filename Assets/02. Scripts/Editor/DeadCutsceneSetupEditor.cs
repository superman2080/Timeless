using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;

/// <summary>
/// Builds Assets/01. Scenes/Deadcutscene.unity with the original dark horror corridor lighting:
/// pitch-dark void, exponential dungeon fog, 7 flickering warm wall torch lights,
/// cold blue back-rim spotlight, dim foreground spotlight, low-angle Mario dolly, and blood/dust/fade-out VFX.
/// </summary>
[InitializeOnLoad]
public static class DeadCutsceneSetupEditor
{
    private const string ScenePath = "Assets/01. Scenes/Deadcutscene.unity";
    private const string AnimFolder = "Assets/04. Animations/DeadCutscene";
    private const string TexFolder = AnimFolder + "/Textures";
    private const string MatFolder = AnimFolder + "/Materials";

    private const string CorridorFbxPath = AnimFolder + "/DeadCutscene_DungeonCorridor.fbx";
    private const string BowserFbxPath = AnimFolder + "/Bowser_SlamAttack.fbx";
    private const string MarioFbxPath = AnimFolder + "/Mario_HitCollapse.fbx";

    private const string BowserMatPath = "Assets/TripoModels/bowser_3d_model/Materials/turtle_monster_3d_model.mat";
    private const string MarioMatPath = "Assets/TripoModels/creepy_mario_figure_3d_model/Materials/creepy_mario_figure_3d_model.mat";

    private const string BowserControllerPath = AnimFolder + "/Bowser_DeadCutscene.controller";
    private const string MarioControllerPath = AnimFolder + "/Mario_DeadCutscene.controller";
    private const string TimelinePath = AnimFolder + "/DeadCutscene.playable";
    private const string AudioPrefabPath = "Assets/07. Prefabs/Sound/DeadCutsceneAudio.prefab";

    private const string RollbackPrefKey = "Timeless_DeadCutscene_RollbackDarkHorror_v5";

    static DeadCutsceneSetupEditor()
    {
        EditorApplication.delayCall += TryAutoBuildOnce;
    }

    private static void TryAutoBuildOnce()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Lightmapping.isRunning)
            return;

        if (!File.Exists(CorridorFbxPath) || !File.Exists(BowserFbxPath) || !File.Exists(MarioFbxPath))
            return;

        if (EditorPrefs.GetBool(RollbackPrefKey, false))
            return;

        Scene activeScene = SceneManager.GetActiveScene();
        if (activeScene.path != ScenePath && activeScene.isDirty)
        {
            Debug.LogWarning("[DeadCutsceneSetupEditor] Current scene has unsaved changes. Save it and click 'Tools/Timeless/Rebuild Deadcutscene'.");
            return;
        }

        BuildDeadCutscene(isAutoRun: true);
    }

    [MenuItem("Tools/Timeless/Rebuild Deadcutscene")]
    public static void RebuildDeadCutsceneMenu()
    {
        BuildDeadCutscene(isAutoRun: false);
    }

    public static void BuildDeadCutscene(bool isAutoRun = false)
    {
        if (!File.Exists(CorridorFbxPath) || !File.Exists(BowserFbxPath) || !File.Exists(MarioFbxPath))
        {
            Debug.LogError("[DeadCutsceneSetupEditor] Missing cutscene FBX files in " + AnimFolder);
            return;
        }

        if (!Directory.Exists(MatFolder))
            Directory.CreateDirectory(MatFolder);

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        // 1. URP Dungeon Corridor Materials
        Texture2D wallTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexFolder + "/T_Dungeon_StoneWall.png");
        Texture2D floorTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexFolder + "/T_Dungeon_CobbleFloor.png");
        Texture2D pillarTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TexFolder + "/T_Dungeon_StonePillar.png");

        var corridorMats = new Dictionary<string, Material>
        {
            ["M_Dungeon_Wall"] = CreateOrUpdateUrpMat(MatFolder + "/M_Dungeon_Wall.mat", wallTex, new Color(0.72f, 0.72f, 0.75f, 1f), 0.0f, 0.14f),
            ["M_Dungeon_Floor"] = CreateOrUpdateUrpMat(MatFolder + "/M_Dungeon_Floor.mat", floorTex, new Color(0.66f, 0.66f, 0.70f, 1f), 0.0f, 0.28f),
            ["M_Dungeon_Pillar"] = CreateOrUpdateUrpMat(MatFolder + "/M_Dungeon_Pillar.mat", pillarTex, new Color(0.76f, 0.76f, 0.78f, 1f), 0.0f, 0.18f),
            ["M_Dungeon_Vault"] = CreateOrUpdateUrpMat(MatFolder + "/M_Dungeon_Vault.mat", wallTex, new Color(0.55f, 0.56f, 0.60f, 1f), 0.0f, 0.10f),
            ["M_Dungeon_Iron"] = CreateOrUpdateUrpMat(MatFolder + "/M_Dungeon_Iron.mat", null, new Color(0.10f, 0.095f, 0.09f, 1f), 0.85f, 0.45f),
            ["M_Dungeon_Void"] = CreateOrUpdateUrpMat(MatFolder + "/M_Dungeon_Void.mat", null, new Color(0.01f, 0.01f, 0.015f, 1f), 0.0f, 0.0f),
            ["M_Dungeon_TorchEmber"] = CreateOrUpdateUrpMat(MatFolder + "/M_Dungeon_TorchEmber.mat", null, new Color(1.0f, 0.52f, 0.12f, 1f), 0.0f, 0.2f, new Color(4.5f, 1.5f, 0.25f, 1f)),
        };

        ConfigureStaticCorridorImporter(CorridorFbxPath, corridorMats);

        // 2. Character FBX Importers
        Material bowserMat = AssetDatabase.LoadAssetAtPath<Material>(BowserMatPath);
        Material marioMat = AssetDatabase.LoadAssetAtPath<Material>(MarioMatPath);

        ConfigureCharacterFbxImporter(BowserFbxPath, "tripo_mat_14f13b4b", bowserMat);
        ConfigureCharacterFbxImporter(MarioFbxPath, "tripo_mat_b5128193", marioMat);

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        // 3. Load AnimationClips
        AnimationClip bowserClip = FindAnimationClip(BowserFbxPath);
        AnimationClip marioClip = FindAnimationClip(MarioFbxPath);

        if (bowserClip == null || marioClip == null)
        {
            Debug.LogError($"[DeadCutsceneSetupEditor] Failed to find animation clips. Bowser={bowserClip}, Mario={marioClip}");
            return;
        }

        // 4. Create / update AnimatorControllers & 24 fps Timeline
        AnimatorController bowserController = CreateOrUpdateController(BowserControllerPath, "Bowser_DeadCutscene", bowserClip);
        AnimatorController marioController = CreateOrUpdateController(MarioControllerPath, "Mario_DeadCutscene", marioClip);
        TimelineAsset timeline = CreateOrUpdateTimeline(TimelinePath, bowserClip, marioClip, out AnimationTrack bowserTrack, out AnimationTrack marioTrack);

        // 5. Open Deadcutscene.unity safely
        Scene activeScene = SceneManager.GetActiveScene();
        bool alreadyInTargetScene = activeScene.path == ScenePath;
        if (!alreadyInTargetScene && activeScene.isDirty)
        {
            if (isAutoRun)
            {
                Debug.LogWarning("[DeadCutsceneSetupEditor] Current scene has unsaved changes. Save it and click 'Tools/Timeless/Rebuild Deadcutscene'.");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
        }

        Scene scene;
        if (alreadyInTargetScene)
        {
            scene = activeScene;
        }
        else
        {
            scene = File.Exists(ScenePath)
                ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        foreach (GameObject root in scene.GetRootGameObjects())
            Object.DestroyImmediate(root);

        // Clear all leftover baked lighting data & lightmap folder so old skybox/lightmap never lingers!
        Lightmapping.Clear();
        Lightmapping.ClearLightingDataAsset();
        Lightmapping.lightingSettings = null;
        if (AssetDatabase.IsValidFolder("Assets/01. Scenes/Deadcutscene"))
            AssetDatabase.DeleteAsset("Assets/01. Scenes/Deadcutscene");

        // --- Original Dark Horror Render Settings & Deep Corridor Fog ---
        RenderSettings.skybox = null;
        RenderSettings.sun = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.035f, 0.042f, 0.062f);
        RenderSettings.ambientEquatorColor = new Color(0.024f, 0.024f, 0.030f);
        RenderSettings.ambientGroundColor = new Color(0.014f, 0.013f, 0.015f);
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = null;
        RenderSettings.reflectionIntensity = 0.25f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.010f, 0.012f, 0.018f, 1f);
        RenderSettings.fogDensity = 0.085f;

        // --- Front-Facing Low-Angle Horror Camera ---
        GameObject camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        camGo.transform.position = new Vector3(0.0f, 0.44f, -0.95f);
        camGo.transform.LookAt(new Vector3(0.0f, 0.85f, -3.30f));

        Camera cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.010f, 0.012f, 0.018f, 1f);
        cam.fieldOfView = 50f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 40f;
        camGo.AddComponent<AudioListener>();
        if (camGo.GetComponent<UniversalAdditionalCameraData>() == null)
            camGo.AddComponent<UniversalAdditionalCameraData>();

        // --- Custom Dark Vaulted Dungeon Corridor ---
        GameObject corridorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CorridorFbxPath);
        GameObject corridorGo = (GameObject)PrefabUtility.InstantiatePrefab(corridorPrefab, scene);
        corridorGo.name = "DeadCutscene_DungeonCorridor";
        corridorGo.transform.position = Vector3.zero;
        corridorGo.transform.rotation = Quaternion.identity;
        corridorGo.transform.localScale = Vector3.one;

        // --- Original Dark Horror Corridor Lighting (URP) ---
        GameObject lightRoot = new GameObject("Horror_Lighting");
        var torchLightList = new List<Light>
        {
            CreatePointLight("Torch_L_Front", lightRoot.transform, new Vector3(1.85f, 2.45f, 3.0f), new Color(1.0f, 0.44f, 0.14f), 4.2f, 7.5f),
            CreatePointLight("Torch_R_Front", lightRoot.transform, new Vector3(-1.85f, 2.45f, 3.0f), new Color(1.0f, 0.42f, 0.12f), 3.6f, 7.5f),
            CreatePointLight("Torch_L_Mid", lightRoot.transform, new Vector3(1.85f, 2.45f, 0.0f), new Color(1.0f, 0.45f, 0.14f), 5.0f, 8.0f),
            CreatePointLight("Torch_R_Mid", lightRoot.transform, new Vector3(-1.85f, 2.45f, 0.0f), new Color(1.0f, 0.45f, 0.14f), 5.0f, 8.0f),
            CreatePointLight("Torch_L_Back", lightRoot.transform, new Vector3(1.85f, 2.45f, -3.0f), new Color(1.0f, 0.40f, 0.12f), 4.5f, 8.0f),
            CreatePointLight("Torch_R_Back", lightRoot.transform, new Vector3(-1.85f, 2.45f, -3.0f), new Color(1.0f, 0.40f, 0.12f), 4.5f, 8.0f),
            CreatePointLight("Torch_DeepGlow", lightRoot.transform, new Vector3(0.0f, 3.0f, -7.5f), new Color(0.95f, 0.26f, 0.09f), 3.5f, 9.5f),
        };

        CreateSpotLight("Horror_BackRim", lightRoot.transform,
            new Vector3(0.0f, 4.1f, -6.2f), new Vector3(0.0f, 1.0f, 0.5f),
            new Color(0.50f, 0.68f, 1.0f), 18.0f, 16.0f, 56f, LightShadows.Soft);

        CreateSpotLight("Horror_FrontKey", lightRoot.transform,
            new Vector3(-0.8f, 3.4f, 4.4f), new Vector3(0.0f, 0.7f, 0.6f),
            new Color(0.80f, 0.86f, 1.0f), 9.5f, 12.0f, 52f, LightShadows.Soft);

        // --- Characters ---
        GameObject bowserPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(BowserFbxPath);
        GameObject marioPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MarioFbxPath);

        GameObject bowserGo = (GameObject)PrefabUtility.InstantiatePrefab(bowserPrefab, scene);
        bowserGo.name = "Bowser_Cutscene";
        bowserGo.transform.position = Vector3.zero;
        bowserGo.transform.rotation = Quaternion.identity;
        bowserGo.transform.localScale = Vector3.one * 2.35f;
        Animator bowserAnim = SetupCharacterAnimator(bowserGo, bowserController, bowserMat);

        GameObject marioGo = (GameObject)PrefabUtility.InstantiatePrefab(marioPrefab, scene);
        marioGo.name = "Mario_Cutscene";
        marioGo.transform.position = Vector3.zero;
        marioGo.transform.rotation = Quaternion.identity;
        marioGo.transform.localScale = Vector3.one * 1.12f;
        Animator marioAnim = SetupCharacterAnimator(marioGo, marioController, marioMat);

        // --- Cutscene Director, VFX & Controller ---
        GameObject directorGo = new GameObject("CutsceneDirector");
        PlayableDirector director = directorGo.AddComponent<PlayableDirector>();
        director.playableAsset = timeline;
        director.playOnAwake = true;
        director.extrapolationMode = DirectorWrapMode.Hold;
        director.SetGenericBinding(bowserTrack, bowserAnim);
        director.SetGenericBinding(marioTrack, marioAnim);

        DeadCutsceneVFX vfx = directorGo.AddComponent<DeadCutsceneVFX>();

        DeadCutsceneController controller = directorGo.AddComponent<DeadCutsceneController>();
        controller.director = director;
        controller.bowserAnimator = bowserAnim;
        controller.marioAnimator = marioAnim;
        controller.cameraTransform = camGo.transform;
        Transform marioTarget = FindDeepChild(marioGo.transform, "mixamorig:Spine1");
        if (marioTarget == null) marioTarget = marioGo.transform;
        controller.marioTrackTarget = marioTarget;

        Transform bowserTarget = FindDeepChild(bowserGo.transform, "Chest");
        if (bowserTarget == null) bowserTarget = bowserGo.transform;
        controller.bowserTrackTarget = bowserTarget;
        controller.vfx = vfx;
        controller.torchLights = torchLightList.ToArray();
        controller.enableLowAngleDolly = true;
        controller.lowAngleFov = 50f;
        controller.playOnStart = true;
        controller.loop = false;

        // Cutscene SFX cues live in a prefab so they survive this rebuild
        GameObject audioPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(AudioPrefabPath);
        if (audioPrefab != null)
            PrefabUtility.InstantiatePrefab(audioPrefab, scene);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        EditorPrefs.SetBool(RollbackPrefKey, true);

        Debug.Log("[DeadCutsceneSetupEditor] Rolled back Deadcutscene.unity to original dark horror lighting!");
    }

    private static void ConfigureStaticCorridorImporter(string fbxPath, Dictionary<string, Material> matMap)
    {
        ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (importer == null)
            return;

        bool dirty = false;
        if (importer.importAnimation) { importer.importAnimation = false; dirty = true; }
        if (importer.animationType != ModelImporterAnimationType.None) { importer.animationType = ModelImporterAnimationType.None; dirty = true; }
        if (importer.materialImportMode != ModelImporterMaterialImportMode.ImportStandard) { importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; dirty = true; }

        var existingMap = importer.GetExternalObjectMap();
        foreach (var kv in matMap)
        {
            if (kv.Value == null) continue;
            var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key);
            if (!existingMap.TryGetValue(id, out Object mapped) || mapped != kv.Value)
            {
                importer.AddRemap(id, kv.Value);
                dirty = true;
            }
        }

        if (dirty) importer.SaveAndReimport();
    }

    private static void ConfigureCharacterFbxImporter(string fbxPath, string externalMatName, Material targetMat)
    {
        ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (importer == null) return;

        bool dirty = false;
        if (importer.animationType != ModelImporterAnimationType.Generic) { importer.animationType = ModelImporterAnimationType.Generic; dirty = true; }
        if (!importer.importAnimation) { importer.importAnimation = true; dirty = true; }
        if (importer.animationCompression != ModelImporterAnimationCompression.Off) { importer.animationCompression = ModelImporterAnimationCompression.Off; dirty = true; }
        if (importer.materialImportMode != ModelImporterMaterialImportMode.ImportStandard) { importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; dirty = true; }

        if (targetMat != null)
        {
            var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), externalMatName);
            var existingMap = importer.GetExternalObjectMap();
            if (!existingMap.TryGetValue(id, out Object mapped) || mapped != targetMat)
            {
                importer.AddRemap(id, targetMat);
                dirty = true;
            }
        }

        if (dirty) importer.SaveAndReimport();
    }

    private static AnimationClip FindAnimationClip(string fbxPath)
    {
        foreach (Object obj in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
        {
            if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                return clip;
        }
        return null;
    }

    private static AnimatorController CreateOrUpdateController(string path, string stateName, AnimationClip clip)
    {
        if (File.Exists(path)) AssetDatabase.DeleteAsset(path);
        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState state = sm.AddState(stateName);
        state.motion = clip;
        sm.defaultState = state;
        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static TimelineAsset CreateOrUpdateTimeline(
        string path, AnimationClip bowserClip, AnimationClip marioClip,
        out AnimationTrack bowserTrack, out AnimationTrack marioTrack)
    {
        if (File.Exists(path)) AssetDatabase.DeleteAsset(path);

        TimelineAsset timeline = ScriptableObject.CreateInstance<TimelineAsset>();
        timeline.editorSettings.frameRate = 24.0;
        AssetDatabase.CreateAsset(timeline, path);

        bowserTrack = timeline.CreateTrack<AnimationTrack>(null, "Bowser Chase & Slam");
        bowserTrack.trackOffset = TrackOffset.ApplySceneOffsets;
        TimelineClip bClip = bowserTrack.CreateClip(bowserClip);
        bClip.displayName = "Bowser_DeadCutscene";
        bClip.start = 0.0;
        bClip.duration = bowserClip.length;
        if (bClip.asset is AnimationPlayableAsset bAsset) bAsset.removeStartOffset = false;

        marioTrack = timeline.CreateTrack<AnimationTrack>(null, "Mario Flee & Collapse");
        marioTrack.trackOffset = TrackOffset.ApplySceneOffsets;
        TimelineClip mClip = marioTrack.CreateClip(marioClip);
        mClip.displayName = "Mario_DeadCutscene";
        mClip.start = 0.0;
        mClip.duration = marioClip.length;
        if (mClip.asset is AnimationPlayableAsset mAsset) mAsset.removeStartOffset = false;

        timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
        timeline.fixedDuration = Mathf.Max(bowserClip.length, marioClip.length);

        EditorUtility.SetDirty(timeline);
        AssetDatabase.SaveAssets();
        return timeline;
    }

    private static Material CreateOrUpdateUrpMat(string path, Texture2D albedoTex, Color baseColor, float metallic, float smoothness, Color? emissionColor = null)
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null) urpLit = Shader.Find("Standard");

        if (mat == null) { mat = new Material(urpLit); AssetDatabase.CreateAsset(mat, path); }
        else if (urpLit != null) { mat.shader = urpLit; }

        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedoTex);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

        if (emissionColor.HasValue)
        {
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emissionColor.Value);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Light CreatePointLight(string name, Transform parent, Vector3 pos, Color color, float intensity, float range)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        Light light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.None;
        if (go.GetComponent<UniversalAdditionalLightData>() == null)
            go.AddComponent<UniversalAdditionalLightData>();
        return light;
    }

    private static Light CreateSpotLight(string name, Transform parent, Vector3 pos, Vector3 target, Color color, float intensity, float range, float spotAngle, LightShadows shadows)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.LookAt(target);
        Light light = go.AddComponent<Light>();
        light.type = LightType.Spot;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.spotAngle = spotAngle;
        light.innerSpotAngle = spotAngle * 0.45f;
        light.shadows = shadows;
        if (go.GetComponent<UniversalAdditionalLightData>() == null)
            go.AddComponent<UniversalAdditionalLightData>();
        return light;
    }

    private static Animator SetupCharacterAnimator(GameObject go, AnimatorController controller, Material fallbackMat)
    {
        Animator anim = go.GetComponent<Animator>();
        if (anim == null)
            anim = go.AddComponent<Animator>();
        anim.runtimeAnimatorController = controller;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        if (fallbackMat != null)
        {
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterial = fallbackMat;
        }
        return anim;
    }

    private static Transform FindDeepChild(Transform parent, string targetName)
    {
        if (parent == null) return null;
        foreach (Transform child in parent)
        {
            if (child.name == targetName) return child;
            Transform found = FindDeepChild(child, targetName);
            if (found != null) return found;
        }
        return null;
    }
}
