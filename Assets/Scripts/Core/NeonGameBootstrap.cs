using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

public class NeonGameBootstrap : MonoBehaviour
{
    private static bool _hasBootstrapped;
    private readonly List<string> _bootErrors = new List<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void EnsureBootstrapExists()
    {
        if (_hasBootstrapped) return;
        if (FindFirstObjectByType<NeonGameBootstrap>() == null)
        {
            GameObject go = new GameObject("NeonGameBootstrap_Auto");
            go.AddComponent<NeonGameBootstrap>();
        }
    }

    private void Awake()
    {
        if (_hasBootstrapped)
        {
            Destroy(gameObject);
            return;
        }
        _hasBootstrapped = true;

        Application.targetFrameRate = 60;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;

        // 1. Spawn MainCamera FIRST with Sunny Coastal Sky Background & Gradient Sky Dome
        GameObject mainCamGo = new GameObject("MainCamera");
        mainCamGo.tag = "MainCamera";
        mainCamGo.transform.position = new Vector3(0.5f, 1.8f, -3.5f);
        mainCamGo.transform.rotation = Quaternion.Euler(8f, 0f, 0f);
        Camera mainCam = mainCamGo.AddComponent<Camera>();
        mainCam.clearFlags = CameraClearFlags.SolidColor;
        mainCam.backgroundColor = new Color(0.45f, 0.72f, 0.96f, 1f);
        mainCam.nearClipPlane = 0.2f;
        mainCam.farClipPlane = 420f;
        mainCamGo.AddComponent<AudioListener>();

        UniversalAdditionalCameraData urpCamData = mainCamGo.AddComponent<UniversalAdditionalCameraData>();
        urpCamData.renderPostProcessing = true;
        urpCamData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

        SafeStep("CoastalSkyDome", () =>
        {
            NeonSmoothMeshFactory.CreateDaylightSkyDome(mainCamGo.transform);
        });

        // 2. Core Managers & Touch EventSystem
        SafeStep("CoreManagers", () =>
        {
            gameObject.AddComponent<InputRouter>();
            gameObject.AddComponent<NeonAssetRegistry>();
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                GameObject es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                es.transform.SetParent(transform, false);
            }
        });

        SafeStep("ProceduralAudio", () =>
        {
            gameObject.AddComponent<ProceduralAudioSynthesizer>();
        });

        // 3. Bright Golden-Afternoon California / Vice City Sunlight + Bright Sky Ambient
        Light sunLight = null;
        SafeStep("DaylightLighting", () =>
        {
            GameObject sunGo = new GameObject("SunLight");
            sunGo.transform.SetParent(transform, false);
            sunLight = sunGo.AddComponent<Light>();
            sunLight.type = LightType.Directional;
            sunLight.shadows = LightShadows.Soft;
            sunLight.intensity = 2.05f;
            sunLight.color = new Color(1.0f, 0.96f, 0.88f);
            sunGo.transform.rotation = Quaternion.Euler(46f, 155f, 0f);

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.78f, 0.98f);
            RenderSettings.ambientEquatorColor = new Color(0.86f, 0.84f, 0.78f);
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.40f, 0.36f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0014f;
            RenderSettings.fogColor = new Color(0.74f, 0.85f, 0.96f);
        });

        // 4. Clean Realistic GTA Post-Processing (ACES Filmic + Subtle Sun Glint Bloom — zero neon glare)
        Volume ppVol = null;
        SafeStep("PostProcessing", () =>
        {
            GameObject ppGo = new GameObject("GlobalPostProcessVolume");
            ppGo.transform.SetParent(transform, false);
            ppVol = ppGo.AddComponent<Volume>();
            ppVol.isGlobal = true;
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();

            Bloom bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.35f);
            bloom.intensity.Override(0.28f);
            bloom.scatter.Override(0.55f);

            Tonemapping tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            Vignette vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.10f);

            MotionBlur blur = profile.Add<MotionBlur>(true);
            blur.intensity.Override(0f);

            ppVol.profile = profile;
        });

        // 5. Sunlit Modern Coastal Metropolis + Smooth Vehicles + Rigged Player
        NeonIndustrialCityBuilder cityBuilder = null;
        ThirdPersonCharacterController player = null;
        List<ArcadeSimVehicleController> policePool = new List<ArcadeSimVehicleController>();
        List<Transform> trafficPool = new List<Transform>();
        List<Transform> pedPool = new List<Transform>();

        SafeStep("ModernCity", () =>
        {
            cityBuilder = gameObject.AddComponent<NeonIndustrialCityBuilder>();
            cityBuilder.BuildIndustrialMetropolis();

            player = cityBuilder.SpawnPlayer(new Vector3(0f, 0.25f, 0f));

            cityBuilder.SpawnVehicle("SportsCoupe_GT", new Vector3(4.5f, 0.65f, 5.5f), Quaternion.Euler(0f, 20f, 0f),
                new Color(0.08f, 0.34f, 0.82f), false, false, 245f, 13800f, "sports_coupe.glb");

            cityBuilder.SpawnVehicle("MuscleCar_V8", new Vector3(-4.8f, 0.65f, 5.8f), Quaternion.Euler(0f, -18f, 0f),
                new Color(0.84f, 0.12f, 0.14f), false, false, 218f, 13200f, "muscle_car.glb");

            cityBuilder.SpawnVehicle("PoliceInterceptor_Parked", new Vector3(0f, 0.65f, 15.5f), Quaternion.Euler(0f, 180f, 0f),
                new Color(0.12f, 0.13f, 0.15f), true, false, 232f, 13600f, "police_interceptor.glb");

            for (int i = 0; i < 6; i++)
            {
                bool isSwat = i >= 4;
                var cop = cityBuilder.SpawnVehicle(
                    isSwat ? $"SWAT_Enforcer_{i}" : $"Police_Interceptor_{i}",
                    new Vector3(0f, -40f, 0f), Quaternion.identity,
                    isSwat ? new Color(0.10f, 0.11f, 0.13f) : new Color(0.14f, 0.15f, 0.17f),
                    true, isSwat, isSwat ? 195f : 235f, isSwat ? 18500f : 14200f,
                    isSwat ? "swat_enforcer.glb" : "police_interceptor.glb");
                policePool.Add(cop);
            }

            Color[] trafficColors =
            {
                new Color(0.86f, 0.87f, 0.89f),
                new Color(0.55f, 0.58f, 0.62f),
                new Color(0.68f, 0.14f, 0.16f),
                new Color(0.14f, 0.36f, 0.52f),
                new Color(0.88f, 0.72f, 0.22f)
            };
            for (int i = 0; i < 10; i++)
            {
                var car = cityBuilder.SpawnVehicle($"TrafficSedan_{i}", Vector3.zero, Quaternion.identity,
                    trafficColors[i % trafficColors.Length], false, false, 120f, 7500f, "traffic_sedan.glb");
                car.gameObject.tag = "Traffic";
                car.Rb.isKinematic = true;
                trafficPool.Add(car.transform);
            }

            for (int i = 0; i < 12; i++)
            {
                pedPool.Add(cityBuilder.SpawnAmbientPedestrian($"Citizen_{i}", trafficColors[i % trafficColors.Length]));
            }
        });

        // 6. Bind GTA Over-The-Shoulder / Chase Camera
        SafeStep("CameraRig", () =>
        {
            DynamicThirdPersonCamera camCtrl = mainCamGo.AddComponent<DynamicThirdPersonCamera>();
            camCtrl.ConfigureRuntimeCamera(player, ppVol);
        });

        // 7. Crisp Daylight Orthographic Minimap Camera + 512x512 RenderTexture
        Camera miniCam = null;
        RenderTexture minimapRT = null;
        SafeStep("MinimapCamera", () =>
        {
            minimapRT = new RenderTexture(512, 512, 16, RenderTextureFormat.ARGB32);
            minimapRT.filterMode = FilterMode.Bilinear;
            minimapRT.Create();

            GameObject miniCamGo = new GameObject("MinimapCamera");
            miniCam = miniCamGo.AddComponent<Camera>();
            miniCam.orthographic = true;
            miniCam.orthographicSize = 68f;
            miniCam.clearFlags = CameraClearFlags.SolidColor;
            miniCam.backgroundColor = new Color(0.22f, 0.26f, 0.30f);
            miniCam.cullingMask = (1 << 8) | (1 << 9) | (1 << 0);
            miniCam.targetTexture = minimapRT;
            UniversalAdditionalCameraData miniUrpData = miniCamGo.AddComponent<UniversalAdditionalCameraData>();
            miniUrpData.renderPostProcessing = false;
        });

        // 8. Clean Modern GTA Tactical HUD + Touch Controls
        Canvas hudCanvas = null;
        SafeStep("HUDCanvas", () =>
        {
            GameObject canvasGo = new GameObject("HUDCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            hudCanvas = canvasGo.GetComponent<Canvas>();
            hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            HUDAndTouchControlsManager hud = canvasGo.AddComponent<HUDAndTouchControlsManager>();
            hud.BuildRuntimeHudAndRadar(miniCam, minimapRT, player != null ? player.transform : transform, mainCam.transform);
        });

        // 9. World Director
        SafeStep("WorldDirector", () =>
        {
            if (cityBuilder != null && player != null)
            {
                WantedAndPoliceAI director = gameObject.AddComponent<WantedAndPoliceAI>();
                director.ConfigureRuntimeWorld(
                    player, sunLight, cityBuilder.WetAsphaltMaterial, cityBuilder.CityNeonLights,
                    cityBuilder.RoadWaypoints, cityBuilder.SidewalkWaypoints,
                    cityBuilder.PoliceSpawnPoints, cityBuilder.SafehouseLocations,
                    policePool, trafficPool, pedPool);
            }
        });

        if (_bootErrors.Count > 0 && hudCanvas != null)
        {
            ShowBootDiagnosticsBanner(hudCanvas.transform);
        }
    }

    private void SafeStep(string stepName, Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            string msg = $"[{stepName}] {ex.GetType().Name}: {ex.Message}";
            Debug.LogError($"[NeonSyndicate] {msg}\n{ex.StackTrace}");
            _bootErrors.Add(msg);
        }
    }

    private void ShowBootDiagnosticsBanner(Transform canvasTransform)
    {
        GameObject go = new GameObject("BootDiagnosticBanner", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(canvasTransform, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.15f, 0.72f);
        rt.anchorMax = new Vector2(0.85f, 0.92f);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        go.GetComponent<Image>().color = new Color(0.55f, 0.08f, 0.1f, 0.88f);

        GameObject txtGo = new GameObject("DiagText", typeof(RectTransform), typeof(Text));
        txtGo.transform.SetParent(go.transform, false);
        RectTransform trt = txtGo.GetComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(14f, 8f);
        trt.offsetMax = new Vector2(-14f, -8f);
        Text t = txtGo.GetComponent<Text>();
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize = 18;
        t.color = Color.white;
        t.text = "BOOT DIAGNOSTICS:\n" + string.Join("\n", _bootErrors);
    }
}
