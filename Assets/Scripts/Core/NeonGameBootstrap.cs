using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

public class NeonGameBootstrap : MonoBehaviour
{
    private void Awake()
    {
        Application.targetFrameRate = 60;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;

        // 1. Core Singletons
        gameObject.AddComponent<InputRouter>();
        gameObject.AddComponent<NeonAssetRegistry>();
        gameObject.AddComponent<ProceduralAudioSynthesizer>();

        // 2. EventSystem for Touch & Desktop UI
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            es.transform.SetParent(transform, false);
        }

        // 3. Directional Sun/Moon Light (Stationary-style single main shadow caster for Mobile Forward)
        GameObject sunGo = new GameObject("SunMoonLight");
        sunGo.transform.SetParent(transform, false);
        Light sunLight = sunGo.AddComponent<Light>();
        sunLight.type = LightType.Directional;
        sunLight.shadows = LightShadows.Soft;
        sunLight.intensity = 0.42f;
        sunLight.color = new Color(0.38f, 0.52f, 0.92f);
        sunGo.transform.rotation = Quaternion.Euler(32f, 145f, 0f);

        // 4. URP Global Post-Processing Volume (Bloom for Neon/Sirens + ACES Tonemapping + Speed Motion Blur + Vignette)
        GameObject ppGo = new GameObject("GlobalPostProcessVolume");
        ppGo.transform.SetParent(transform, false);
        Volume ppVol = ppGo.AddComponent<Volume>();
        ppVol.isGlobal = true;
        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();

        Bloom bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(0.92f);
        bloom.intensity.Override(1.35f);
        bloom.scatter.Override(0.65f);

        Tonemapping tone = profile.Add<Tonemapping>(true);
        tone.mode.Override(TonemappingMode.ACES);

        Vignette vig = profile.Add<Vignette>(true);
        vig.intensity.Override(0.24f);

        MotionBlur blur = profile.Add<MotionBlur>(true);
        blur.intensity.Override(0f);

        ppVol.profile = profile;

        // 5. Build Industrial Neon Metropolis
        NeonIndustrialCityBuilder cityBuilder = gameObject.AddComponent<NeonIndustrialCityBuilder>();
        cityBuilder.BuildIndustrialMetropolis();

        // 6. Spawn Rigged Player + Starting Hero Vehicles right beside spawn
        ThirdPersonCharacterController player = cityBuilder.SpawnPlayer(new Vector3(0f, 0.2f, 0f));

        cityBuilder.SpawnVehicle("SportsCoupe_GT", new Vector3(4.5f, 0.6f, 5.5f), Quaternion.Euler(0f, 20f, 0f),
            new Color(0.05f, 0.72f, 0.95f), false, false, 245f, 13800f, "sports_coupe.glb");

        cityBuilder.SpawnVehicle("MuscleCar_V8", new Vector3(-4.8f, 0.6f, 5.8f), Quaternion.Euler(0f, -18f, 0f),
            new Color(0.92f, 0.14f, 0.24f), false, false, 218f, 13200f, "muscle_car.glb");

        cityBuilder.SpawnVehicle("PoliceInterceptor_Parked", new Vector3(0f, 0.6f, 15.5f), Quaternion.Euler(0f, 180f, 0f),
            new Color(0.09f, 0.11f, 0.16f), true, false, 232f, 13600f, "police_interceptor.glb");

        // 7. Pre-Pool Police Interceptors, SWAT Enforcers, Ambient Traffic & Pedestrians (Zero GC spikes)
        List<ArcadeSimVehicleController> policePool = new List<ArcadeSimVehicleController>();
        for (int i = 0; i < 6; i++)
        {
            bool isSwat = i >= 4;
            var cop = cityBuilder.SpawnVehicle(
                isSwat ? $"SWAT_Enforcer_{i}" : $"Police_Interceptor_{i}",
                new Vector3(0f, -40f, 0f), Quaternion.identity,
                isSwat ? new Color(0.06f, 0.08f, 0.11f) : new Color(0.09f, 0.12f, 0.18f),
                true, isSwat, isSwat ? 195f : 235f, isSwat ? 18500f : 14200f,
                isSwat ? "swat_enforcer.glb" : "police_interceptor.glb");
            policePool.Add(cop);
        }

        List<Transform> trafficPool = new List<Transform>();
        Color[] trafficColors = { new Color(0.28f, 0.32f, 0.38f), new Color(0.68f, 0.18f, 0.2f), new Color(0.18f, 0.45f, 0.32f), new Color(0.75f, 0.62f, 0.22f) };
        for (int i = 0; i < 10; i++)
        {
            var car = cityBuilder.SpawnVehicle($"TrafficSedan_{i}", Vector3.zero, Quaternion.identity,
                trafficColors[i % trafficColors.Length], false, false, 120f, 7500f, "traffic_sedan.glb");
            car.gameObject.tag = "Traffic";
            car.Rb.isKinematic = true;
            trafficPool.Add(car.transform);
        }

        List<Transform> pedPool = new List<Transform>();
        for (int i = 0; i < 12; i++)
        {
            pedPool.Add(cityBuilder.SpawnAmbientPedestrian($"Citizen_{i}", trafficColors[i % trafficColors.Length]));
        }

        // 8. Main Camera + URP Post-Processing Enabled
        GameObject mainCamGo = new GameObject("MainCamera");
        mainCamGo.tag = "MainCamera";
        Camera mainCam = mainCamGo.AddComponent<Camera>();
        mainCam.clearFlags = CameraClearFlags.SolidColor;
        mainCam.backgroundColor = new Color(0.03f, 0.05f, 0.11f);
        mainCam.nearClipPlane = 0.2f;
        mainCam.farClipPlane = 380f;
        mainCamGo.AddComponent<AudioListener>();

        UniversalAdditionalCameraData urpCamData = mainCamGo.AddComponent<UniversalAdditionalCameraData>();
        urpCamData.renderPostProcessing = true;
        urpCamData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

        DynamicThirdPersonCamera camCtrl = mainCamGo.AddComponent<DynamicThirdPersonCamera>();
        camCtrl.ConfigureRuntimeCamera(player, ppVol);

        // 9. Orthographic Minimap Camera + 512x512 RenderTexture
        RenderTexture minimapRT = new RenderTexture(512, 512, 16, RenderTextureFormat.ARGB32);
        minimapRT.filterMode = FilterMode.Bilinear;
        minimapRT.Create();

        GameObject miniCamGo = new GameObject("MinimapCamera");
        Camera miniCam = miniCamGo.AddComponent<Camera>();
        miniCam.orthographic = true;
        miniCam.orthographicSize = 68f;
        miniCam.clearFlags = CameraClearFlags.SolidColor;
        miniCam.backgroundColor = new Color(0.04f, 0.07f, 0.12f);
        miniCam.cullingMask = (1 << 8) | (1 << 9) | (1 << 0);
        miniCam.targetTexture = minimapRT;
        UniversalAdditionalCameraData miniUrpData = miniCamGo.AddComponent<UniversalAdditionalCameraData>();
        miniUrpData.renderPostProcessing = false;

        // 10. Tactical Canvas HUD + Floating Virtual Joystick + Animated Driving Controls
        GameObject canvasGo = new GameObject("HUDCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        HUDAndTouchControlsManager hud = canvasGo.AddComponent<HUDAndTouchControlsManager>();
        hud.BuildRuntimeHudAndRadar(miniCam, minimapRT, player.transform, mainCam.transform);

        // 11. World Director (Wanted 1-5 Stars, Police/SWAT AI, Traffic/Pedestrian Pools, Rain/Day-Night Cycle)
        WantedAndPoliceAI director = gameObject.AddComponent<WantedAndPoliceAI>();
        director.ConfigureRuntimeWorld(
            player, sunLight, cityBuilder.WetAsphaltMaterial, cityBuilder.CityNeonLights,
            cityBuilder.RoadWaypoints, cityBuilder.SidewalkWaypoints,
            cityBuilder.PoliceSpawnPoints, cityBuilder.SafehouseLocations,
            policePool, trafficPool, pedPool);
    }
}
