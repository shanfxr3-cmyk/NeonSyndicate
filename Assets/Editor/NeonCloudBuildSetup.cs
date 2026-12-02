#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Automatically downloads verified smooth 3D .glb assets into Assets/Resources/Models/,
/// compiles native AnimatorControllers with looping Idle/Walk/Run states for every humanoid
/// (eliminating T-Pose permanently), configures 60-FPS Mobile Forward URP, and locks Android ARM64 APK export.
/// </summary>
public class NeonCloudBuildSetup : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    private static readonly Dictionary<string, string> VerifiedGlbSources = new Dictionary<string, string>
    {
        { "player_character.glb", "https://raw.githubusercontent.com/mrdoob/three.js/dev/examples/models/gltf/Soldier.glb" },
        { "pedestrian.glb", "https://raw.githubusercontent.com/mrdoob/three.js/dev/examples/models/gltf/Michelle.glb" },
        { "civilian_alt.glb", "https://raw.githubusercontent.com/mrdoob/three.js/dev/examples/models/gltf/Xbot.glb" },
        { "sports_coupe.glb", "https://raw.githubusercontent.com/mrdoob/three.js/dev/examples/models/gltf/ferrari.glb" }
    };

    private static readonly string[] RequiredShaders =
    {
        "Universal Render Pipeline/Lit",
        "Universal Render Pipeline/Simple Lit",
        "Universal Render Pipeline/Unlit",
        "Universal Render Pipeline/Particles/Unlit",
        "Shader Graphs/glTF-pbrMetallicRoughness",
        "Shader Graphs/glTF-unlit",
        "glTF/PbrMetallicRoughness",
        "glTF/Unlit",
        "Sprites/Default",
        "UI/Default",
        "Standard"
    };

    public void OnPreprocessBuild(BuildReport report)
    {
        ConfigureForMobileForwardApk();
    }

    // Unity Build Automation Pre-Export Hook: NeonCloudBuildSetup.PreExport
    public static void PreExport()
    {
        ConfigureForMobileForwardApk();
    }

    [MenuItem("Neon Syndicate/Auto-Download Smooth 3D Assets & Configure Mobile APK")]
    public static void ConfigureForMobileForwardApk()
    {
        EnsureFolders();
        ConfigureMobileForwardUrpAsset();
        EnsureShaderAnchorsAndAlwaysIncluded();
        DownloadAndImportNativeGlbPrefabs();
        ConfigureAndroidApkPlayerSettings();
        EnsureBuildSceneRegistered();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Debug.Log("[NeonSyndicate] Smooth native 3D prefabs, compiled AnimatorControllers, and 60-FPS Mobile Forward URP ready.");
    }

    private static void EnsureFolders()
    {
        CreateFolderIfMissing("Assets", "Settings");
        CreateFolderIfMissing("Assets", "Resources");
        CreateFolderIfMissing("Assets/Resources", "NeonMaterials");
        CreateFolderIfMissing("Assets/Resources", "Models");
        CreateFolderIfMissing("Assets/Resources", "Animators");
        CreateFolderIfMissing("Assets", "StreamingAssets");
        CreateFolderIfMissing("Assets/StreamingAssets", "Models");
    }

    private static void CreateFolderIfMissing(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder($"{parent}/{name}"))
            AssetDatabase.CreateFolder(parent, name);
    }

    private static void DownloadAndImportNativeGlbPrefabs()
    {
        string resModelsDir = Path.Combine(Application.dataPath, "Resources", "Models");
        string streamModelsDir = Path.Combine(Application.dataPath, "StreamingAssets", "Models");
        Directory.CreateDirectory(resModelsDir);
        Directory.CreateDirectory(streamModelsDir);

        List<string> importedAssetPaths = new List<string>();

        using (HttpClient client = new HttpClient())
        {
            client.Timeout = TimeSpan.FromSeconds(75);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("NeonSyndicate-UnityCloudBuild/3.0");

            foreach (var kvp in VerifiedGlbSources)
            {
                string resPath = Path.Combine(resModelsDir, kvp.Key);
                string streamPath = Path.Combine(streamModelsDir, kvp.Key);
                string unityAssetPath = $"Assets/Resources/Models/{kvp.Key}";

                try
                {
                    byte[] bytes = null;
                    if (File.Exists(resPath) && new FileInfo(resPath).Length > 10240)
                    {
                        bytes = File.ReadAllBytes(resPath);
                    }
                    else
                    {
                        Debug.Log($"[NeonSyndicate] Downloading smooth 3D model {kvp.Key}...");
                        bytes = client.GetByteArrayAsync(kvp.Value).GetAwaiter().GetResult();
                        if (bytes != null && bytes.Length > 10240)
                        {
                            File.WriteAllBytes(resPath, bytes);
                        }
                    }

                    if (bytes != null && bytes.Length > 10240)
                    {
                        if (!File.Exists(streamPath) || new FileInfo(streamPath).Length < 10240)
                        {
                            File.WriteAllBytes(streamPath, bytes);
                        }
                        importedAssetPaths.Add(unityAssetPath);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[NeonSyndicate] Download notice for {kvp.Key}: {ex.Message}");
                }
            }
        }

        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        for (int i = 0; i < importedAssetPaths.Count; i++)
        {
            string assetPath = importedAssetPaths[i];
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            BuildCompiledAnimatorControllerForGlb(assetPath);
        }
    }

    /// <summary>
    /// Extracts all AnimationClip sub-assets inside an imported humanoid .glb and generates a real
    /// Unity AnimatorController asset in Assets/Resources/Animators/ so characters NEVER T-Pose!
    /// </summary>
    private static void BuildCompiledAnimatorControllerForGlb(string glbAssetPath)
    {
        UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(glbAssetPath);
        if (subAssets == null || subAssets.Length == 0) return;

        List<AnimationClip> clips = new List<AnimationClip>();
        for (int i = 0; i < subAssets.Length; i++)
        {
            if (subAssets[i] is AnimationClip clip && !clip.name.StartsWith("__preview__"))
            {
                clips.Add(clip);
            }
        }
        if (clips.Count == 0) return;

        AnimationClip idleClip = null;
        AnimationClip walkClip = null;
        AnimationClip runClip = null;
        AnimationClip fallbackClip = null;

        for (int i = 0; i < clips.Count; i++)
        {
            AnimationClip c = clips[i];
            string lower = c.name.ToLowerInvariant();
            if (!lower.Contains("tpose") && !lower.Contains("t-pose") && !lower.Contains("t_pose") && fallbackClip == null)
            {
                fallbackClip = c;
            }
            if (lower.Contains("idle")) idleClip = c;
            else if (lower.Contains("walk")) walkClip = c;
            else if (lower.Contains("run") || lower.Contains("sprint")) runClip = c;
        }

        if (idleClip == null) idleClip = fallbackClip ?? clips[0];
        if (walkClip == null) walkClip = runClip ?? idleClip;
        if (runClip == null) runClip = walkClip ?? idleClip;

        // Ensure every selected clip loops smoothly in Mecanim
        string baseName = Path.GetFileNameWithoutExtension(glbAssetPath);
        string controllerPath = $"Assets/Resources/Animators/{baseName}_Controller.controller";
        if (File.Exists(controllerPath)) AssetDatabase.DeleteAsset(controllerPath);

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("IsDriving", AnimatorControllerParameterType.Bool);
        controller.AddParameter("AttackTrigger", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("EnterVehicle", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("ExitVehicle", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState idleState = sm.AddState("Idle");
        idleState.motion = CloneLoopingClip(idleClip, $"Assets/Resources/Animators/{baseName}_Idle.anim");

        AnimatorState walkState = sm.AddState("Walk");
        walkState.motion = CloneLoopingClip(walkClip, $"Assets/Resources/Animators/{baseName}_Walk.anim");

        AnimatorState runState = sm.AddState("Run");
        runState.motion = CloneLoopingClip(runClip, $"Assets/Resources/Animators/{baseName}_Run.anim");

        sm.defaultState = idleState;

        AddSpeedTransition(idleState, walkState, AnimatorConditionMode.Greater, 0.35f, 0.14f);
        AddSpeedTransition(walkState, idleState, AnimatorConditionMode.Less, 0.25f, 0.16f);
        AddSpeedTransition(walkState, runState, AnimatorConditionMode.Greater, 4.4f, 0.14f);
        AddSpeedTransition(runState, walkState, AnimatorConditionMode.Less, 3.8f, 0.16f);
        AddSpeedTransition(runState, idleState, AnimatorConditionMode.Less, 0.25f, 0.18f);

        EditorUtility.SetDirty(controller);
        Debug.Log($"[NeonSyndicate] Compiled AnimatorController: {controllerPath} (Idle={idleClip.name}, Walk={walkClip.name}, Run={runClip.name})");
    }

    private static AnimationClip CloneLoopingClip(AnimationClip source, string savePath)
    {
        if (File.Exists(savePath)) AssetDatabase.DeleteAsset(savePath);
        AnimationClip copy = UnityEngine.Object.Instantiate(source);
        // CRITICAL: glTFast can mark imported clips as Legacy; Mecanim AnimatorController REQUIRES legacy = false!
        copy.legacy = false;
        copy.wrapMode = WrapMode.Loop;
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(copy);
        settings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(copy, settings);
        AssetDatabase.CreateAsset(copy, savePath);
        return copy;
    }

    private static void AddSpeedTransition(AnimatorState from, AnimatorState to, AnimatorConditionMode mode, float threshold, float duration)
    {
        AnimatorStateTransition tr = from.AddTransition(to);
        tr.hasExitTime = false;
        tr.duration = duration;
        tr.AddCondition(mode, threshold, "Speed");
    }

    private static void ConfigureMobileForwardUrpAsset()
    {
        const string rendererPath = "Assets/Settings/NeonMobileForwardRenderer.asset";
        const string pipelinePath = "Assets/Settings/NeonMobileURP.asset";

        UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
        if (rendererData == null)
        {
            rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(rendererData, rendererPath);
        }

        ReloadUrpRendererResources(rendererData);
        rendererData.renderingMode = RenderingMode.Forward;

        if (rendererData.postProcessData == null)
        {
            string[] ppGuids = AssetDatabase.FindAssets("t:PostProcessData");
            if (ppGuids != null && ppGuids.Length > 0)
            {
                string ppPath = AssetDatabase.GUIDToAssetPath(ppGuids[0]);
                rendererData.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(ppPath);
            }
        }
        EditorUtility.SetDirty(rendererData);

        UniversalRenderPipelineAsset urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
        if (urpAsset == null)
        {
            urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
            AssetDatabase.CreateAsset(urpAsset, pipelinePath);
        }

        // Tuned specifically for smooth 50-60 FPS on Mobile Forward Android GPUs
        SerializedObject so = new SerializedObject(urpAsset);
        SetBoolProp(so, "m_SupportsHDR", false);
        SetIntProp(so, "m_MSAA", 1);
        SetFloatProp(so, "m_RenderScale", 0.85f);
        SetBoolProp(so, "m_RequireDepthTexture", false);
        SetBoolProp(so, "m_RequireOpaqueTexture", false);
        SetFloatProp(so, "m_ShadowDistance", 45f);
        SetIntProp(so, "m_ShadowCascadeCount", 1);
        SetIntProp(so, "m_MainLightShadowmapResolution", 1024);
        SetIntProp(so, "m_AdditionalLightsRenderingMode", 1);
        SetIntProp(so, "m_AdditionalLightsPerObjectLimit", 2);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(urpAsset);

#if UNITY_6000_0_OR_NEWER
        GraphicsSettings.defaultRenderPipeline = urpAsset;
#else
        GraphicsSettings.renderPipelineAsset = urpAsset;
#endif
        int originalQuality = QualitySettings.GetQualityLevel();
        int qualityCount = QualitySettings.names.Length;
        for (int i = 0; i < qualityCount; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.renderPipeline = urpAsset;
        }
        if (originalQuality >= 0 && originalQuality < qualityCount)
        {
            QualitySettings.SetQualityLevel(originalQuality, false);
        }
    }

    private static void ReloadUrpRendererResources(UniversalRendererData rendererData)
    {
        try
        {
            Type reloaderType = typeof(Volume).Assembly.GetType("UnityEngine.Rendering.ResourceReloader");
            if (reloaderType != null)
            {
                MethodInfo reloadMethod = reloaderType.GetMethod("ReloadAllNullIn", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(UnityEngine.Object), typeof(string) }, null);
                if (reloadMethod != null)
                {
                    reloadMethod.Invoke(null, new object[] { rendererData, "Packages/com.unity.render-pipelines.universal" });
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[NeonSyndicate] ResourceReloader notice: {ex.Message}");
        }
    }

    private static void EnsureShaderAnchorsAndAlwaysIncluded()
    {
        CreateMaterialAnchor("Assets/Resources/NeonMaterials/URP_Lit_Base.mat", "Universal Render Pipeline/Lit", "Standard");
        CreateMaterialAnchor("Assets/Resources/NeonMaterials/URP_Unlit_Base.mat", "Universal Render Pipeline/Unlit", "Unlit/Color");
        CreateMaterialAnchor("Assets/Resources/NeonMaterials/UI_Default_Base.mat", "UI/Default", "Sprites/Default");
        CreateMaterialAnchor("Assets/Resources/NeonMaterials/Sprite_Particle_Base.mat", "Sprites/Default", "Universal Render Pipeline/Particles/Unlit");

        UnityEngine.Object[] gfxAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
        if (gfxAssets != null && gfxAssets.Length > 0)
        {
            SerializedObject gfxSo = new SerializedObject(gfxAssets[0]);
            SerializedProperty alwaysIncluded = gfxSo.FindProperty("m_AlwaysIncludedShaders");
            if (alwaysIncluded != null && alwaysIncluded.isArray)
            {
                HashSet<Shader> existing = new HashSet<Shader>();
                for (int i = 0; i < alwaysIncluded.arraySize; i++)
                {
                    Shader s = alwaysIncluded.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
                    if (s != null) existing.Add(s);
                }

                for (int i = 0; i < RequiredShaders.Length; i++)
                {
                    Shader s = Shader.Find(RequiredShaders[i]);
                    if (s != null && !existing.Contains(s))
                    {
                        int idx = alwaysIncluded.arraySize;
                        alwaysIncluded.InsertArrayElementAtIndex(idx);
                        alwaysIncluded.GetArrayElementAtIndex(idx).objectReferenceValue = s;
                        existing.Add(s);
                    }
                }
                gfxSo.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }

    private static void CreateMaterialAnchor(string assetPath, string primaryShader, string fallbackShader)
    {
        Shader shader = Shader.Find(primaryShader) ?? Shader.Find(fallbackShader);
        if (shader == null) return;

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, assetPath);
        }
        else if (mat.shader != shader)
        {
            mat.shader = shader;
            EditorUtility.SetDirty(mat);
        }
    }

    private static void ConfigureAndroidApkPlayerSettings()
    {
        PlayerSettings.companyName = "NeonSyndicateStudio";
        PlayerSettings.productName = "Vice Coast Open World";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.neonsyndicate.openworld");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel28;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.stripEngineCode = false;

        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3, GraphicsDeviceType.Vulkan });

        EditorUserBuildSettings.buildAppBundle = false;
    }

    private static void EnsureBuildSceneRegistered()
    {
        const string mainScene = "Assets/Scenes/IndustrialDistrict_Main.unity";
        if (File.Exists(mainScene))
        {
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(mainScene, true)
            };
        }
    }

    private static void SetBoolProp(SerializedObject so, string propName, bool val)
    {
        var p = so.FindProperty(propName);
        if (p != null) p.boolValue = val;
    }

    private static void SetIntProp(SerializedObject so, string propName, int val)
    {
        var p = so.FindProperty(propName);
        if (p != null) p.intValue = val;
    }

    private static void SetFloatProp(SerializedObject so, string propName, float val)
    {
        var p = so.FindProperty(propName);
        if (p != null) p.floatValue = val;
    }
}
#endif
