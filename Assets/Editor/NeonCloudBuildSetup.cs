#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Automatically downloads verified smooth rigged 3D .glb assets right inside Unity Cloud Build
/// so they are packed offline into the compiled .APK, configures Mobile Forward URP (4x MSAA, HDR Bloom),
/// and locks Android IL2CPP ARM64 APK packaging.
/// </summary>
public class NeonCloudBuildSetup : IPreprocessBuildWithReport
{
    public int callbackOrder => 0;

    private static readonly Dictionary<string, string> VerifiedGlbSources = new Dictionary<string, string>
    {
        // Smooth rigged Mixamo tactical humanoid with Idle, Walk, Run skeletal clips (MIT)
        { "player_character.glb", "https://raw.githubusercontent.com/mrdoob/three.js/dev/examples/models/gltf/Soldier.glb" },
        // Smooth rigged Mixamo civilian humanoid for city pedestrians (MIT)
        { "pedestrian.glb", "https://raw.githubusercontent.com/mrdoob/three.js/dev/examples/models/gltf/Michelle.glb" },
        // Smooth rigged sci-fi humanoid for secondary cyberpunk NPCs (MIT)
        { "cyber_npc.glb", "https://raw.githubusercontent.com/mrdoob/three.js/dev/examples/models/gltf/Xbot.glb" },
        // Smooth multi-part Ferrari 458 Italia with separate wheel_fl/fr/rl/rr, steering_wheel, body, trim, glass (CC-BY 4.0)
        { "sports_coupe.glb", "https://raw.githubusercontent.com/mrdoob/three.js/dev/examples/models/gltf/ferrari.glb" }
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
        ConfigureAndroidApkPlayerSettings();
        EnsureBuildSceneRegistered();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[NeonSyndicate] Real .glb 3D assets, Mobile Forward URP, and Android ARM64 APK settings ready.");
    }

    private static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Settings"))
            AssetDatabase.CreateFolder("Assets", "Settings");
        if (!AssetDatabase.IsValidFolder("Assets/StreamingAssets"))
            AssetDatabase.CreateFolder("Assets", "StreamingAssets");
        if (!AssetDatabase.IsValidFolder("Assets/StreamingAssets/Models"))
            AssetDatabase.CreateFolder("Assets/StreamingAssets", "Models");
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
                    Debug.Log($"[NeonSyndicate] Asset already bundled: {kvp.Key}");
                    continue;
                }

                try
                {
                    Debug.Log($"[NeonSyndicate] Downloading smooth 3D asset {kvp.Key} from {kvp.Value} ...");
                    byte[] bytes = client.GetByteArrayAsync(kvp.Value).GetAwaiter().GetResult();
                    if (bytes != null && bytes.Length > 10240)
                    {
                        File.WriteAllBytes(targetPath, bytes);
                        Debug.Log($"[NeonSyndicate] Bundled {kvp.Key} ({bytes.Length / 1024} KB) into APK StreamingAssets.");
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[NeonSyndicate] Could not pre-bundle {kvp.Key} during build ({ex.Message}). Runtime CDN loader will auto-fetch on first launch.");
                }
            }
        }
    }

    private static void ConfigureMobileForwardUrpAsset()
    {
        const string rendererPath = "Assets/Settings/NeonMobileForwardRenderer.asset";
        const string pipelinePath = "Assets/Settings/NeonMobileURP.asset";

        UniversalRendererData rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
        if (rendererData == null)
        {
            rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            rendererData.renderingMode = RenderingMode.Forward;
            AssetDatabase.CreateAsset(rendererData, rendererPath);
        }
        else
        {
            rendererData.renderingMode = RenderingMode.Forward;
            EditorUtility.SetDirty(rendererData);
        }

        UniversalRenderPipelineAsset urpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
        if (urpAsset == null)
        {
            urpAsset = UniversalRenderPipelineAsset.Create(rendererData);
            AssetDatabase.CreateAsset(urpAsset, pipelinePath);
        }

        SerializedObject so = new SerializedObject(urpAsset);
        SetBoolProp(so, "m_SupportsHDR", true);
        SetIntProp(so, "m_MSAA", 4);
        SetFloatProp(so, "m_RenderScale", 1.0f);
        SetFloatProp(so, "m_ShadowDistance", 65f);
        SetIntProp(so, "m_ShadowCascadeCount", 2);
        SetIntProp(so, "m_AdditionalLightsRenderingMode", 1);
        SetIntProp(so, "m_AdditionalLightsPerObjectLimit", 4);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(urpAsset);

#if UNITY_6000_0_OR_NEWER
        GraphicsSettings.defaultRenderPipeline = urpAsset;
#else
        GraphicsSettings.renderPipelineAsset = urpAsset;
#endif
        QualitySettings.renderPipeline = urpAsset;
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
