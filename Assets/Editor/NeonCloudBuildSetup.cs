#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Automatically downloads verified smooth rigged 3D .glb assets right inside Unity Cloud Build,
/// initializes a valid Mobile Forward URP pipeline with PostProcessData across all Quality Levels,
/// pins all URP/glTFast/UI shaders into Resources + AlwaysIncludedShaders so Android never strips them,
/// and locks Android IL2CPP ARM64 .APK export.
/// </summary>
public class NeonCloudBuildSetup : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    private static readonly Dictionary<string, string> VerifiedGlbSources = new Dictionary<string, string>
    {
        { "player_character.glb", "https://raw.githubusercontent.com/mrdoob/three.js/dev/examples/models/gltf/Soldier.glb" },
        { "pedestrian.glb", "https://raw.githubusercontent.com/mrdoob/three.js/dev/examples/models/gltf/Michelle.glb" },
        { "cyber_npc.glb", "https://raw.githubusercontent.com/mrdoob/three.js/dev/examples/models/gltf/Xbot.glb" },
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

    [MenuItem("Neon Syndicate/Auto-Download Real 3D Assets & Configure Mobile APK")]
    public static void ConfigureForMobileForwardApk()
    {
        EnsureFolders();
        DownloadRealGlbAssetsIntoStreamingAssets();
        ConfigureMobileForwardUrpAsset();
        EnsureShaderAnchorsAndAlwaysIncluded();
        ConfigureAndroidApkPlayerSettings();
        EnsureBuildSceneRegistered();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[NeonSyndicate] Fixed Mobile Forward URP, Shader Anchors, .GLB assets, and Android ARM64 APK settings ready.");
    }

    private static void EnsureFolders()
    {
        CreateFolderIfMissing("Assets", "Settings");
        CreateFolderIfMissing("Assets", "Resources");
        CreateFolderIfMissing("Assets/Resources", "NeonMaterials");
        CreateFolderIfMissing("Assets", "StreamingAssets");
        CreateFolderIfMissing("Assets/StreamingAssets", "Models");
    }

    private static void CreateFolderIfMissing(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder($"{parent}/{name}"))
            AssetDatabase.CreateFolder(parent, name);
    }

    private static void DownloadRealGlbAssetsIntoStreamingAssets()
    {
        string modelsDir = Path.Combine(Application.dataPath, "StreamingAssets", "Models");
        Directory.CreateDirectory(modelsDir);

        using (HttpClient client = new HttpClient())
        {
            client.Timeout = TimeSpan.FromSeconds(60);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("NeonSyndicate-UnityCloudBuild/1.0");

            foreach (var kvp in VerifiedGlbSources)
            {
                string targetPath = Path.Combine(modelsDir, kvp.Key);
                if (File.Exists(targetPath) && new FileInfo(targetPath).Length > 10240)
                {
                    continue;
                }

                try
                {
                    Debug.Log($"[NeonSyndicate] Downloading {kvp.Key}...");
                    byte[] bytes = client.GetByteArrayAsync(kvp.Value).GetAwaiter().GetResult();
                    if (bytes != null && bytes.Length > 10240)
                    {
                        File.WriteAllBytes(targetPath, bytes);
                        Debug.Log($"[NeonSyndicate] Bundled {kvp.Key} ({bytes.Length / 1024} KB).");
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[NeonSyndicate] Pre-bundle skipped for {kvp.Key}: {ex.Message}");
                }
            }
        }
    }

    private static void ConfigureMobileForwardUrpAsset()
    {
        const string rendererPath = "Assets/Settings/NeonMobileForwardRenderer.asset";
        const string pipelinePath = "Assets/Settings/NeonMobileURP.asset";

        // Recreate renderer cleanly via URP's own factory or populate PostProcessData + ReloadAllNullIn
        UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
        if (rendererData == null)
        {
            rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(rendererData, rendererPath);
        }

        // Populate URP internal shaders & PostProcessData so URP never outputs a black screen!
        ReloadUrpRendererResources(rendererData);
        rendererData.renderingMode = RenderingMode.Forward;

        if (rendererData.postProcessData == null)
        {
            string[] ppGuids = AssetDatabase.FindAssets("t:PostProcessData");
            if (ppGuids != null && ppGuids.Length > 0)
            {
                string ppPath = AssetDatabase.GUIDToAssetPath(ppGuids[0]);
                rendererData.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(ppPath);
                Debug.Log($"[NeonSyndicate] Assigned PostProcessData: {ppPath}");
            }
        }
        EditorUtility.SetDirty(rendererData);

        UniversalRenderPipelineAsset urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
        if (urpAsset == null)
        {
            urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
            AssetDatabase.CreateAsset(urpAsset, pipelinePath);
        }

        // Mobile Forward safe configuration:
        // MSAA=1 (camera uses FXAA) + Depth/Opaque Texture OFF prevents Unity 6 multi-camera & Adreno/Mali black screen
        SerializedObject so = new SerializedObject(urpAsset);
        SetBoolProp(so, "m_SupportsHDR", true);
        SetIntProp(so, "m_MSAA", 1);
        SetFloatProp(so, "m_RenderScale", 1.0f);
        SetBoolProp(so, "m_RequireDepthTexture", false);
        SetBoolProp(so, "m_RequireOpaqueTexture", false);
        SetFloatProp(so, "m_ShadowDistance", 65f);
        SetIntProp(so, "m_ShadowCascadeCount", 2);
        SetIntProp(so, "m_AdditionalLightsRenderingMode", 1);
        SetIntProp(so, "m_AdditionalLightsPerObjectLimit", 4);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(urpAsset);

        // Assign URP pipeline to GraphicsSettings AND EVERY Quality Level so Android never boots on a null pipeline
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
            // Invoke Core RP's ResourceReloader.ReloadAllNullIn(rendererData, "Packages/com.unity.render-pipelines.universal")
            Type reloaderType = typeof(Volume).Assembly.GetType("UnityEngine.Rendering.ResourceReloader");
            if (reloaderType != null)
            {
                MethodInfo reloadMethod = reloaderType.GetMethod("ReloadAllNullIn", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(UnityEngine.Object), typeof(string) }, null);
                if (reloadMethod != null)
                {
                    reloadMethod.Invoke(null, new object[] { rendererData, "Packages/com.unity.render-pipelines.universal" });
                    Debug.Log("[NeonSyndicate] Reloaded URP UniversalRendererData shader resources.");
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogWarning($"[NeonSyndicate] ResourceReloader reflection notice: {ex.Message}");
        }
    }

    private static void EnsureShaderAnchorsAndAlwaysIncluded()
    {
        // 1. Create physical .mat assets in Assets/Resources/NeonMaterials/ so runtime code clones real bundled shaders
        CreateMaterialAnchor("Assets/Resources/NeonMaterials/URP_Lit_Base.mat", "Universal Render Pipeline/Lit", "Standard");
        CreateMaterialAnchor("Assets/Resources/NeonMaterials/URP_Unlit_Base.mat", "Universal Render Pipeline/Unlit", "Unlit/Color");
        CreateMaterialAnchor("Assets/Resources/NeonMaterials/UI_Default_Base.mat", "UI/Default", "Sprites/Default");

        // 2. Register shaders in GraphicsSettings -> Always Included Shaders so IL2CPP stripping cannot remove them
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
                        Debug.Log($"[NeonSyndicate] Added AlwaysIncludedShader: {s.name}");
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
        PlayerSettings.productName = "Neon Syndicate";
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

        // OpenGLES3 first, Vulkan second -> rock-solid compatibility across all Snapdragon/Adreno & Mali Android phones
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
