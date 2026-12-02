using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using GLTFast;
using UnityEngine;
using UnityEngine.Networking;

public class NeonAssetRegistry : MonoBehaviour
{
    public static NeonAssetRegistry Instance { get; private set; }

    private static readonly Dictionary<string, string> RemoteFallbackUrls = new Dictionary<string, string>
    {
        { "player_character.glb", "https://raw.githubusercontent.com/mrdoob/three.js/dev/examples/models/gltf/Soldier.glb" },
        { "pedestrian.glb", "https://raw.githubusercontent.com/mrdoob/three.js/dev/examples/models/gltf/Michelle.glb" },
        { "cyber_npc.glb", "https://raw.githubusercontent.com/mrdoob/three.js/dev/examples/models/gltf/Xbot.glb" },
        { "sports_coupe.glb", "https://raw.githubusercontent.com/mrdoob/three.js/dev/examples/models/gltf/ferrari.glb" },
        { "muscle_car.glb", "https://raw.githubusercontent.com/mrdoob/three.js/dev/examples/models/gltf/ferrari.glb" },
        { "police_interceptor.glb", "https://raw.githubusercontent.com/mrdoob/three.js/dev/examples/models/gltf/ferrari.glb" },
        { "swat_enforcer.glb", "https://raw.githubusercontent.com/mrdoob/three.js/dev/examples/models/gltf/ferrari.glb" },
        { "traffic_sedan.glb", "https://raw.githubusercontent.com/mrdoob/three.js/dev/examples/models/gltf/ferrari.glb" }
    };

    private readonly Dictionary<string, Task<GltfImport>> _importTasks = new Dictionary<string, Task<GltfImport>>();
    private readonly List<GltfImport> _ownedImports = new List<GltfImport>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void OnDestroy()
    {
        for (int i = 0; i < _ownedImports.Count; i++)
        {
            _ownedImports[i]?.Dispose();
        }
        _ownedImports.Clear();
    }

    public async Task<GameObject> InstantiateGlbModelAsync(
        string fileName,
        Transform targetParent,
        Vector3 localOffset,
        Vector3 localEuler,
        Vector3 localScale)
    {
        if (targetParent == null || string.IsNullOrEmpty(fileName)) return null;

        GltfImport gltfImport = await GetOrLoadGltfImportAsync(fileName);
        if (gltfImport == null) return null;

        GameObject holder = new GameObject($"GLB_{Path.GetFileNameWithoutExtension(fileName)}");
        holder.transform.SetParent(targetParent, false);
        holder.transform.localPosition = localOffset;
        holder.transform.localRotation = Quaternion.Euler(localEuler);
        holder.transform.localScale = localScale;

        var instantiator = new GameObjectInstantiator(gltfImport, holder.transform);
        bool ok = await gltfImport.InstantiateMainSceneAsync(instantiator);
        if (!ok)
        {
            Destroy(holder);
            return null;
        }

        int targetLayer = targetParent.gameObject.layer;
        foreach (Transform child in holder.GetComponentsInChildren<Transform>(true))
        {
            child.gameObject.layer = targetLayer;
            Renderer rend = child.GetComponent<Renderer>();
            if (rend != null)
            {
                Material[] mats = rend.sharedMaterials;
                bool patched = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null || mat.shader == null || mat.shader.name == "Hidden/InternalErrorShader" || !mat.shader.isSupported)
                    {
                        Color tint = Color.white;
                        Texture mainTex = null;
                        if (mat != null)
                        {
                            if (mat.HasProperty("_BaseColor")) tint = mat.GetColor("_BaseColor");
                            else if (mat.HasProperty("_Color")) tint = mat.GetColor("_Color");
                            if (mat.HasProperty("_BaseMap")) mainTex = mat.GetTexture("_BaseMap");
                            else if (mat.HasProperty("_MainTex")) mainTex = mat.GetTexture("_MainTex");
                        }
                        Material safeMat = NeonSmoothMeshFactory.CreatePbrMaterial(tint, 0.25f, 0.55f);
                        if (mainTex != null)
                        {
                            safeMat.mainTexture = mainTex;
                            if (safeMat.HasProperty("_BaseMap")) safeMat.SetTexture("_BaseMap", mainTex);
                        }
                        mats[m] = safeMat;
                        patched = true;
                    }
                }
                if (patched) rend.sharedMaterials = mats;
            }
        }

        return holder;
    }

    public async void TryUpgradeVehicleVisualAsync(
        ArcadeSimVehicleController vehicle,
        string glbFileName,
        GameObject fallbackVisualRoot,
        Color paintColor,
        Vector3 visualScale)
    {
        if (vehicle == null) return;

        // ferrari.glb faces -Z in glTF space; rotating 180 on Y aligns it cleanly with Unity +Z forward
        GameObject mounted = await InstantiateGlbModelAsync(
            glbFileName,
            vehicle.transform,
            new Vector3(0f, 0.04f, 0f),
            new Vector3(0f, 180f, 0f),
            visualScale);

        if (mounted == null) return;

        if (fallbackVisualRoot != null)
        {
            fallbackVisualRoot.SetActive(false);
        }

        vehicle.AutoBindLoadedGlbParts(mounted.transform, paintColor);
    }

    public async void TryUpgradeCharacterVisualAsync(
        ThirdPersonCharacterController character,
        string glbFileName,
        GameObject fallbackVisualRoot)
    {
        if (character == null) return;

        // Soldier.glb faces -Z in glTF space; rotating 180 on Y faces Unity +Z movement direction
        GameObject mounted = await InstantiateGlbModelAsync(
            glbFileName,
            character.transform,
            Vector3.zero,
            new Vector3(0f, 180f, 0f),
            Vector3.one);

        if (mounted == null) return;

        if (fallbackVisualRoot != null)
        {
            fallbackVisualRoot.SetActive(false);
        }

        Animation legacyAnim = mounted.GetComponentInChildren<Animation>(true);
        if (legacyAnim != null)
        {
            character.BindLegacyAnimation(legacyAnim);
        }

        Animator animator = mounted.GetComponentInChildren<Animator>(true);
        if (animator != null)
        {
            character.BindExternalAnimator(animator);
        }
    }

    public async void TryUpgradePedestrianVisualAsync(Transform pedRoot, string glbFileName, GameObject fallbackVisualRoot)
    {
        if (pedRoot == null) return;

        GameObject mounted = await InstantiateGlbModelAsync(
            glbFileName,
            pedRoot,
            Vector3.zero,
            new Vector3(0f, 180f, 0f),
            Vector3.one);

        if (mounted == null) return;

        if (fallbackVisualRoot != null)
        {
            fallbackVisualRoot.SetActive(false);
        }

        Animation anim = mounted.GetComponentInChildren<Animation>(true);
        if (anim != null)
        {
            foreach (AnimationState state in anim)
            {
                state.wrapMode = WrapMode.Loop;
                anim.Play(state.name);
                break;
            }
        }
    }

    private Task<GltfImport> GetOrLoadGltfImportAsync(string requestedFileName)
    {
        // Map shared vehicle variants to bundled sports_coupe.glb if custom variant file is not provided
        string cacheKey = ResolveCanonicalCacheKey(requestedFileName);
        if (_importTasks.TryGetValue(cacheKey, out Task<GltfImport> existing))
        {
            return existing;
        }

        Task<GltfImport> loadTask = LoadGltfImportInternalAsync(requestedFileName, cacheKey);
        _importTasks[cacheKey] = loadTask;
        return loadTask;
    }

    private string ResolveCanonicalCacheKey(string fileName)
    {
        // If custom file exists in persistentDataPath, keep its unique key; otherwise share canonical car asset
        string persistentPath = Path.Combine(Application.persistentDataPath, "Models", fileName);
        if (File.Exists(persistentPath)) return fileName;

        if (fileName == "muscle_car.glb" || fileName == "police_interceptor.glb" || fileName == "swat_enforcer.glb" || fileName == "traffic_sedan.glb")
        {
            return "sports_coupe.glb";
        }
        return fileName;
    }

    private async Task<GltfImport> LoadGltfImportInternalAsync(string requestedFileName, string canonicalFileName)
    {
        // Tier 1: Bundled directly inside APK StreamingAssets/Models/ (100% offline!)
        byte[] bytes = await TryReadUrlBytesAsync(BuildStreamingModelUrl(requestedFileName));
        if ((bytes == null || bytes.Length < 64) && requestedFileName != canonicalFileName)
        {
            bytes = await TryReadUrlBytesAsync(BuildStreamingModelUrl(canonicalFileName));
        }

        // Tier 2: Cached on device storage from a prior launch
        string cacheDir = Path.Combine(Application.persistentDataPath, "Models");
        string cacheFile = Path.Combine(cacheDir, canonicalFileName);
        if ((bytes == null || bytes.Length < 64) && File.Exists(cacheFile))
        {
            try { bytes = File.ReadAllBytes(cacheFile); } catch { bytes = null; }
        }

        // Tier 3: Automatic HTTPS fallback fetch if built without Cloud Build PreExport
        if ((bytes == null || bytes.Length < 64) && RemoteFallbackUrls.TryGetValue(canonicalFileName, out string remoteUrl))
        {
            bytes = await TryReadUrlBytesAsync(remoteUrl);
            if (bytes != null && bytes.Length > 1024)
            {
                try
                {
                    Directory.CreateDirectory(cacheDir);
                    File.WriteAllBytes(cacheFile, bytes);
                }
                catch { /* Ignore read-only cache errors */ }
            }
        }

        if (bytes == null || bytes.Length < 64) return null;

        var importSettings = new ImportSettings
        {
            AnimationMethod = AnimationMethod.Legacy,
            GenerateMipMaps = true,
            AnisotropicFilterLevel = 4
        };

        var gltf = new GltfImport();
        bool loaded = await gltf.LoadGltfBinary(bytes, new Uri(BuildStreamingModelUrl(canonicalFileName)), importSettings);
        if (!loaded)
        {
            gltf.Dispose();
            return null;
        }

        _ownedImports.Add(gltf);
        return gltf;
    }

    private async Task<byte[]> TryReadUrlBytesAsync(string url)
    {
        using (UnityWebRequest req = UnityWebRequest.Get(url))
        {
            req.timeout = 25;
            var op = req.SendWebRequest();
            while (!op.isDone)
            {
                await Task.Yield();
            }
            return req.result == UnityWebRequest.Result.Success ? req.downloadHandler.data : null;
        }
    }

    private string BuildStreamingModelUrl(string fileName)
    {
        string combined = Path.Combine(Application.streamingAssetsPath, "Models", fileName);
        return combined.Contains("://") ? combined : "file://" + combined;
    }
}
