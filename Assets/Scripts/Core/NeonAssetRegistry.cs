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
        { "civilian_alt.glb", "https://raw.githubusercontent.com/mrdoob/three.js/dev/examples/models/gltf/Xbot.glb" },
        { "sports_coupe.glb", "https://raw.githubusercontent.com/mrdoob/three.js/dev/examples/models/gltf/ferrari.glb" }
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

    private string ResolveCanonicalKey(string fileName)
    {
        if (fileName == "muscle_car.glb" || fileName == "police_interceptor.glb" ||
            fileName == "swat_enforcer.glb" || fileName == "traffic_sedan.glb")
        {
            return "sports_coupe.glb";
        }
        return fileName;
    }

    /// <summary>
    /// Instantiates the smooth 3D model directly under targetParent (NO extra parent layer that breaks AnimationClip bone paths!).
    /// </summary>
    public async Task<GameObject> InstantiateGlbModelAsync(
        string fileName,
        Transform targetParent,
        Vector3 localOffset,
        Vector3 localEuler,
        Vector3 localScale)
    {
        if (targetParent == null || string.IsNullOrEmpty(fileName)) return null;

        string canonical = ResolveCanonicalKey(fileName);
        string resourceName = "Models/" + Path.GetFileNameWithoutExtension(canonical);

        // PATH 1 (FASTEST & 100% NATIVE): Pre-imported native Unity Prefab compiled on Cloud Build!
        GameObject nativePrefab = Resources.Load<GameObject>(resourceName);
        if (nativePrefab != null)
        {
            // Instantiate DIRECTLY under targetParent so AnimationClip relative bone paths match 1:1!
            GameObject instance = Instantiate(nativePrefab, targetParent, false);
            instance.name = $"NativeModel_{Path.GetFileNameWithoutExtension(canonical)}";
            instance.transform.localPosition = localOffset;
            instance.transform.localRotation = Quaternion.Euler(localEuler);
            instance.transform.localScale = localScale;

            RepairLoadedRenderers(instance, targetParent.gameObject.layer);
            return instance;
        }

        // PATH 2 (BACKUP): Runtime glTFast loader from StreamingAssets / Persistent Cache / HTTPS
        GltfImport gltfImport = await GetOrLoadGltfImportAsync(canonical);
        if (gltfImport == null) return null;

        GameObject glbHolder = new GameObject($"GLB_{Path.GetFileNameWithoutExtension(canonical)}");
        glbHolder.transform.SetParent(targetParent, false);
        glbHolder.transform.localPosition = localOffset;
        glbHolder.transform.localRotation = Quaternion.Euler(localEuler);
        glbHolder.transform.localScale = localScale;

        var instantiator = new GameObjectInstantiator(gltfImport, glbHolder.transform);
        bool ok = await gltfImport.InstantiateMainSceneAsync(instantiator);
        if (!ok)
        {
            Destroy(glbHolder);
            return null;
        }

        RepairLoadedRenderers(glbHolder, targetParent.gameObject.layer);
        return glbHolder;
    }

    private void RepairLoadedRenderers(GameObject root, int targetLayer)
    {
        foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
        {
            child.gameObject.layer = targetLayer;
            Renderer rend = child.GetComponent<Renderer>();
            if (rend == null) continue;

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
                        else if (mat.HasProperty("baseColorTexture")) mainTex = mat.GetTexture("baseColorTexture");
                    }
                    Material safeMat = NeonSmoothMeshFactory.CreatePbrMaterial(tint, 0.2f, 0.5f);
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

    public async void TryUpgradeVehicleVisualAsync(
        ArcadeSimVehicleController vehicle,
        string glbFileName,
        GameObject fallbackVisualRoot,
        Color paintColor,
        Vector3 visualScale)
    {
        if (vehicle == null) return;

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

        string baseName = Path.GetFileNameWithoutExtension(ResolveCanonicalKey(glbFileName));
        RuntimeAnimatorController compiledCtrl = Resources.Load<RuntimeAnimatorController>($"Animators/{baseName}_Controller");

        if (compiledCtrl != null)
        {
            // Remove any conflicting Legacy Animation component before binding Mecanim Animator
            foreach (Animation oldLegacy in mounted.GetComponentsInChildren<Animation>(true))
            {
                Destroy(oldLegacy);
            }

            Animator animator = mounted.GetComponent<Animator>();
            if (animator == null) animator = mounted.GetComponentInChildren<Animator>(true);
            if (animator == null) animator = mounted.AddComponent<Animator>();

            animator.runtimeAnimatorController = compiledCtrl;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Rebind();
            animator.Update(0f);
            character.BindExternalAnimator(animator);
        }
        else
        {
            Animation legacyAnim = mounted.GetComponentInChildren<Animation>(true);
            if (legacyAnim != null)
            {
                character.BindLegacyAnimation(legacyAnim);
            }
        }

        character.BindLoadedHumanoidRoot(mounted.transform);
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

        string baseName = Path.GetFileNameWithoutExtension(ResolveCanonicalKey(glbFileName));
        RuntimeAnimatorController compiledCtrl = Resources.Load<RuntimeAnimatorController>($"Animators/{baseName}_Controller");

        bool hasClip = false;
        if (compiledCtrl != null)
        {
            foreach (Animation oldLegacy in mounted.GetComponentsInChildren<Animation>(true))
            {
                Destroy(oldLegacy);
            }

            Animator animator = mounted.GetComponent<Animator>();
            if (animator == null) animator = mounted.GetComponentInChildren<Animator>(true);
            if (animator == null) animator = mounted.AddComponent<Animator>();

            animator.runtimeAnimatorController = compiledCtrl;
            animator.applyRootMotion = false;
            animator.Rebind();
            animator.SetFloat("Speed", 2.2f);
            animator.Update(0f);
            hasClip = true;
        }
        else
        {
            Animation anim = mounted.GetComponentInChildren<Animation>(true);
            if (anim != null)
            {
                foreach (AnimationState state in anim)
                {
                    if (state.name.ToLowerInvariant().Contains("tpose")) continue;
                    state.wrapMode = WrapMode.Loop;
                    anim.Play(state.name);
                    hasClip = true;
                    break;
                }
            }
        }

        // Attach intelligent world-space anti-T-pose guard (only intervenes if arms are stuck horizontal!)
        var guard = pedRoot.gameObject.AddComponent<ProceduralPedestrianPoseGuard>();
        guard.BindSkeleton(mounted.transform, !hasClip);
    }

    private Task<GltfImport> GetOrLoadGltfImportAsync(string canonicalFileName)
    {
        if (_importTasks.TryGetValue(canonicalFileName, out Task<GltfImport> existing))
        {
            return existing;
        }
        Task<GltfImport> loadTask = LoadGltfImportInternalAsync(canonicalFileName);
        _importTasks[canonicalFileName] = loadTask;
        return loadTask;
    }

    private async Task<GltfImport> LoadGltfImportInternalAsync(string canonicalFileName)
    {
        byte[] bytes = await TryReadUrlBytesAsync(BuildStreamingModelUrl(canonicalFileName));

        string cacheDir = Path.Combine(Application.persistentDataPath, "Models");
        string cacheFile = Path.Combine(cacheDir, canonicalFileName);
        if ((bytes == null || bytes.Length < 64) && File.Exists(cacheFile))
        {
            try { bytes = File.ReadAllBytes(cacheFile); } catch { bytes = null; }
        }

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
                catch { }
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
