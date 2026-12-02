using System.Collections.Generic;
using UnityEngine;

public class NeonIndustrialCityBuilder : MonoBehaviour
{
    public Material WetAsphaltMaterial { get; private set; }
    public Light[] CityNeonLights { get; private set; }
    public Transform[] RoadWaypoints { get; private set; }
    public Transform[] SidewalkWaypoints { get; private set; }
    public Transform[] PoliceSpawnPoints { get; private set; }
    public Transform[] SafehouseLocations { get; private set; }

    private readonly List<Light> _neonLights = new List<Light>();

    public void BuildIndustrialMetropolis()
    {
        GameObject cityRoot = new GameObject("IndustrialMetropolis_World");
        cityRoot.transform.SetParent(transform, false);

        // Wet Asphalt PBR Material with procedural puddle gloss
        Texture2D asphaltTex = NeonSmoothMeshFactory.CreateWetAsphaltTexture(512);
        WetAsphaltMaterial = NeonSmoothMeshFactory.CreatePbrMaterial(Color.white, 0.08f, 0.9f);
        WetAsphaltMaterial.mainTexture = asphaltTex;
        WetAsphaltMaterial.mainTextureScale = new Vector2(18f, 18f);

        // Main City Ground Plane (DrivableGround Layer 8)
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "WetAsphaltRoadGrid";
        ground.transform.SetParent(cityRoot.transform, false);
        ground.transform.position = new Vector3(0f, -0.5f, 0f);
        ground.transform.localScale = new Vector3(360f, 1f, 360f);
        ground.layer = 8;
        ground.tag = "Ground";
        ground.GetComponent<Renderer>().sharedMaterial = WetAsphaltMaterial;

        // Baked-style Reflection Probe for crisp neon reflections on rain-slicked roads
        GameObject probeGo = new GameObject("CityWetReflectionProbe");
        probeGo.transform.SetParent(cityRoot.transform, false);
        probeGo.transform.position = new Vector3(0f, 6f, 0f);
        ReflectionProbe probe = probeGo.AddComponent<ReflectionProbe>();
        probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
        probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.OnAwake;
        probe.size = new Vector3(360f, 80f, 360f);
        probe.resolution = 128;
        probe.intensity = 1.35f;

        // City Block High-Rises & Industrial Warehouses (aligned cleanly outside road grid avenues)
        Color[] neonPalette =
        {
            new Color(0.08f, 0.92f, 1f),
            new Color(1f, 0.16f, 0.56f),
            new Color(1f, 0.65f, 0.12f),
            new Color(0.55f, 0.25f, 1f)
        };

        Material[] facadeMats = new Material[neonPalette.Length];
        for (int i = 0; i < neonPalette.Length; i++)
        {
            Texture2D fTex = NeonSmoothMeshFactory.CreateBuildingFacadeTexture(neonPalette[i], 512);
            facadeMats[i] = NeonSmoothMeshFactory.CreatePbrMaterial(Color.white, 0.25f, 0.72f, neonPalette[i] * 0.35f);
            facadeMats[i].mainTexture = fTex;
        }

        int blockIdx = 0;
        for (int gx = -2; gx <= 2; gx++)
        {
            for (int gz = -2; gz <= 2; gz++)
            {
                // Leave central plaza open for player spawn & parked vehicles
                if (gx == 0 && gz == 0) continue;

                Vector3 blockCenter = new Vector3(gx * 62f, 0f, gz * 62f);
                float w = 34f;
                float d = 34f;
                float h = 24f + ((Mathf.Abs(gx * 7 + gz * 13) % 5) * 14f);

                // Sidewalk curb plinth
                GameObject curb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                curb.name = $"Curb_{gx}_{gz}";
                curb.transform.SetParent(cityRoot.transform, false);
                curb.transform.position = blockCenter + new Vector3(0f, 0.12f, 0f);
                curb.transform.localScale = new Vector3(w + 6f, 0.24f, d + 6f);
                curb.layer = 8;
                curb.GetComponent<Renderer>().sharedMaterial = NeonSmoothMeshFactory.CreatePbrMaterial(new Color(0.14f, 0.16f, 0.2f), 0.1f, 0.45f);

                // Tower massing
                GameObject tower = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tower.name = $"IndustrialTower_{gx}_{gz}";
                tower.transform.SetParent(cityRoot.transform, false);
                tower.transform.position = blockCenter + new Vector3(0f, h * 0.5f, 0f);
                tower.transform.localScale = new Vector3(w, h, d);
                tower.GetComponent<Renderer>().sharedMaterial = facadeMats[blockIdx % facadeMats.Length];

                // Stepped Upper Penthouse Tier + Industrial Rooftop Spire
                Color neon = neonPalette[blockIdx % neonPalette.Length];
                Material neonMat = NeonSmoothMeshFactory.CreateUnlitEmissiveMaterial(neon * 3.2f);
                Material darkSteel = NeonSmoothMeshFactory.CreatePbrMaterial(new Color(0.09f, 0.11f, 0.15f), 0.75f, 0.62f);

                GameObject penthouse = GameObject.CreatePrimitive(PrimitiveType.Cube);
                penthouse.name = $"Penthouse_{gx}_{gz}";
                penthouse.transform.SetParent(cityRoot.transform, false);
                penthouse.transform.position = blockCenter + new Vector3(0f, h + 4.5f, 0f);
                penthouse.transform.localScale = new Vector3(w * 0.62f, 9f, d * 0.62f);
                Destroy(penthouse.GetComponent<Collider>());
                penthouse.GetComponent<Renderer>().sharedMaterial = facadeMats[(blockIdx + 1) % facadeMats.Length];

                GameObject spire = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                spire.name = $"Spire_{gx}_{gz}";
                spire.transform.SetParent(cityRoot.transform, false);
                spire.transform.position = blockCenter + new Vector3(0f, h + 13f, 0f);
                spire.transform.localScale = new Vector3(0.45f, 5.5f, 0.45f);
                Destroy(spire.GetComponent<Collider>());
                spire.GetComponent<Renderer>().sharedMaterial = darkSteel;

                // Emissive Neon Roof Crown & Vertical Corner Accents
                GameObject sign = GameObject.CreatePrimitive(PrimitiveType.Cube);
                sign.name = $"NeonCrown_{gx}_{gz}";
                sign.transform.SetParent(cityRoot.transform, false);
                sign.transform.position = blockCenter + new Vector3(0f, h - 1.2f, 0f);
                sign.transform.localScale = new Vector3(w + 0.6f, 0.9f, d + 0.6f);
                Destroy(sign.GetComponent<Collider>());
                sign.GetComponent<Renderer>().sharedMaterial = neonMat;

                GameObject streetAwning = GameObject.CreatePrimitive(PrimitiveType.Cube);
                streetAwning.name = $"NeonStorefront_{gx}_{gz}";
                streetAwning.transform.SetParent(cityRoot.transform, false);
                streetAwning.transform.position = blockCenter + new Vector3(0f, 4.4f, 0f);
                streetAwning.transform.localScale = new Vector3(w + 0.8f, 0.45f, d + 0.8f);
                Destroy(streetAwning.GetComponent<Collider>());
                streetAwning.GetComponent<Renderer>().sharedMaterial = neonMat;

                if (blockIdx % 3 == 0)
                {
                    GameObject lampGo = new GameObject($"NeonGlow_{gx}_{gz}");
                    lampGo.transform.SetParent(cityRoot.transform, false);
                    lampGo.transform.position = blockCenter + new Vector3(0f, 9f, -d * 0.5f - 4f);
                    Light l = lampGo.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = neon;
                    l.range = 28f;
                    l.intensity = 4.5f;
                    l.shadows = LightShadows.None;
                    _neonLights.Add(l);
                }

                blockIdx++;
            }
        }

        // Elevated Highway Overpass + Two Stunt Ramps
        BuildOverpassAndRamps(cityRoot.transform);

        // Pay-and-Spray Safehouse Zones
        SafehouseLocations = new[]
        {
            BuildSafehouseZone(cityRoot.transform, new Vector3(-31f, 0f, -31f), "Safehouse_WestDock"),
            BuildSafehouseZone(cityRoot.transform, new Vector3(93f, 0f, 93f), "Safehouse_NorthIndustrial")
        };

        // Waypoint Loops for Traffic, Pedestrians & Police Arterial Spawns
        RoadWaypoints = CreateLoopWaypoints(cityRoot.transform, "RoadWaypoints", new[]
        {
            new Vector3(-31f, 0.3f, -93f),
            new Vector3( 31f, 0.3f, -93f),
            new Vector3( 31f, 0.3f,  93f),
            new Vector3(-31f, 0.3f,  93f)
        });

        SidewalkWaypoints = CreateLoopWaypoints(cityRoot.transform, "SidewalkWaypoints", new[]
        {
            new Vector3(-22f, 0.3f, -22f),
            new Vector3( 22f, 0.3f, -22f),
            new Vector3( 22f, 0.3f,  22f),
            new Vector3(-22f, 0.3f,  22f)
        });

        PoliceSpawnPoints = CreateLoopWaypoints(cityRoot.transform, "PoliceSpawnPoints", new[]
        {
            new Vector3( 0f, 0.8f,  93f),
            new Vector3( 0f, 0.8f, -93f),
            new Vector3( 93f, 0.8f,  0f),
            new Vector3(-93f, 0.8f,  0f)
        });

        CityNeonLights = _neonLights.ToArray();
    }

    private void BuildOverpassAndRamps(Transform parent)
    {
        Material steelMat = NeonSmoothMeshFactory.CreatePbrMaterial(new Color(0.16f, 0.19f, 0.24f), 0.72f, 0.55f);

        GameObject deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
        deck.name = "HighwayOverpassDeck";
        deck.transform.SetParent(parent, false);
        deck.transform.position = new Vector3(0f, 6.8f, -31f);
        deck.transform.localScale = new Vector3(110f, 0.8f, 14f);
        deck.layer = 8;
        deck.tag = "Ground";
        deck.GetComponent<Renderer>().sharedMaterial = steelMat;

        CreateRamp(parent, "OverpassRamp_West", new Vector3(-72f, 3.2f, -31f), new Vector3(0f, 0f, 14f), new Vector3(36f, 0.6f, 13.5f), steelMat);
        CreateRamp(parent, "OverpassRamp_East", new Vector3( 72f, 3.2f, -31f), new Vector3(0f, 0f, -14f), new Vector3(36f, 0.6f, 13.5f), steelMat);

        // Overpass Support Pillars + Cyan Neon Guardrails
        Material cyanRail = NeonSmoothMeshFactory.CreateUnlitEmissiveMaterial(new Color(0.08f, 0.95f, 1f) * 2.8f);
        for (int p = -2; p <= 2; p++)
        {
            GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pillar.name = $"OverpassPillar_{p}";
            pillar.transform.SetParent(parent, false);
            pillar.transform.position = new Vector3(p * 24f, 3.3f, -31f);
            pillar.transform.localScale = new Vector3(1.6f, 3.4f, 1.6f);
            pillar.GetComponent<Renderer>().sharedMaterial = steelMat;
        }
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rail.name = side < 0 ? "OverpassRail_S" : "OverpassRail_N";
            rail.transform.SetParent(parent, false);
            rail.transform.position = new Vector3(0f, 7.65f, -31f + side * 6.8f);
            rail.transform.localScale = new Vector3(110f, 0.28f, 0.25f);
            Destroy(rail.GetComponent<Collider>());
            rail.GetComponent<Renderer>().sharedMaterial = cyanRail;
        }

        // Boulevard Streetlamps along Central Avenue
        Material lampGlow = NeonSmoothMeshFactory.CreateUnlitEmissiveMaterial(new Color(0.55f, 0.92f, 1f) * 3.4f);
        for (int z = -90; z <= 90; z += 30)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pole.name = $"StreetLamp_{z}_{side}";
                pole.transform.SetParent(parent, false);
                pole.transform.position = new Vector3(side * 14f, 3.8f, z);
                pole.transform.localScale = new Vector3(0.22f, 3.8f, 0.22f);
                Destroy(pole.GetComponent<Collider>());
                pole.GetComponent<Renderer>().sharedMaterial = steelMat;

                GameObject head = GameObject.CreatePrimitive(PrimitiveType.Cube);
                head.transform.SetParent(pole.transform, false);
                head.transform.localPosition = new Vector3(-side * 2.5f, 0.98f, 0f);
                head.transform.localScale = new Vector3(6.5f, 0.06f, 1.6f);
                Destroy(head.GetComponent<Collider>());
                head.GetComponent<Renderer>().sharedMaterial = lampGlow;
            }
        }
    }

    private void CreateRamp(Transform parent, string name, Vector3 pos, Vector3 euler, Vector3 scale, Material mat)
    {
        GameObject ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ramp.name = name;
        ramp.transform.SetParent(parent, false);
        ramp.transform.position = pos;
        ramp.transform.eulerAngles = euler;
        ramp.transform.localScale = scale;
        ramp.layer = 8;
        ramp.tag = "Ground";
        ramp.GetComponent<Renderer>().sharedMaterial = mat;
    }

    private Transform BuildSafehouseZone(Transform parent, Vector3 pos, string name)
    {
        GameObject zone = new GameObject(name);
        zone.transform.SetParent(parent, false);
        zone.transform.position = pos;
        zone.tag = "SafeZone";
        zone.layer = 10;

        BoxCollider trigger = zone.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = new Vector3(12f, 5f, 12f);
        trigger.center = new Vector3(0f, 2.5f, 0f);

        // Glowing green Pay-and-Spray arch beacon
        GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.transform.SetParent(zone.transform, false);
        ring.transform.localPosition = new Vector3(0f, 0.06f, 0f);
        ring.transform.localScale = new Vector3(10f, 0.05f, 10f);
        Destroy(ring.GetComponent<Collider>());
        ring.GetComponent<Renderer>().sharedMaterial = NeonSmoothMeshFactory.CreateUnlitEmissiveMaterial(new Color(0.1f, 1f, 0.45f) * 2.2f);

        return zone.transform;
    }

    private Transform[] CreateLoopWaypoints(Transform parent, string groupName, Vector3[] points)
    {
        GameObject group = new GameObject(groupName);
        group.transform.SetParent(parent, false);
        Transform[] arr = new Transform[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            GameObject wp = new GameObject($"{groupName}_{i}");
            wp.transform.SetParent(group.transform, false);
            wp.transform.position = points[i];
            arr[i] = wp.transform;
        }
        return arr;
    }

    /// <summary>
    /// Spawns a fully rigged, smooth curved multi-part drivable vehicle AND automatically upgrades it
    /// to a real .glb model if present in StreamingAssets/Models/.
    /// </summary>
    public ArcadeSimVehicleController SpawnVehicle(
        string vehicleName,
        Vector3 position,
        Quaternion rotation,
        Color paintColor,
        bool isPolice,
        bool isSwat,
        float topSpeedKmh,
        float driveForce,
        string glbFileName)
    {
        GameObject root = new GameObject(vehicleName);
        root.transform.SetPositionAndRotation(position, rotation);
        root.layer = 7;
        root.tag = isPolice ? "Police" : "Vehicle";

        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.mass = isSwat ? 2800f : (isPolice ? 1680f : 1480f);
        rb.linearDamping = 0.05f;
        rb.angularDamping = 0.4f;

        float len = isSwat ? 5.6f : 4.55f;
        float wid = isSwat ? 2.25f : 1.96f;
        float hgt = isSwat ? 1.85f : 1.32f;

        BoxCollider chassisCol = root.AddComponent<BoxCollider>();
        chassisCol.center = new Vector3(0f, hgt * 0.56f, 0f);
        chassisCol.size = new Vector3(wid * 0.92f, hgt * 0.62f, len * 0.94f);

        // Smooth curved sculptural body (automatically hidden if real .glb loads)
        GameObject fallbackVisual = new GameObject("SculptedFallbackBody");
        fallbackVisual.transform.SetParent(root.transform, false);

        MeshFilter bodyMf = fallbackVisual.AddComponent<MeshFilter>();
        bodyMf.sharedMesh = NeonSmoothMeshFactory.BuildSculptedVehicleBodyMesh(len, wid, hgt, isSwat);
        MeshRenderer bodyMr = fallbackVisual.AddComponent<MeshRenderer>();
        bodyMr.sharedMaterial = NeonSmoothMeshFactory.CreatePbrMaterial(paintColor, 0.72f, 0.92f);

        // Driver Door Pivot
        GameObject doorPivot = new GameObject("DoorPivot_FL");
        doorPivot.transform.SetParent(root.transform, false);
        doorPivot.transform.localPosition = new Vector3(-wid * 0.46f, 0.65f, 0.45f);

        // Steering Wheel & Hand IK Targets
        GameObject steerPivot = new GameObject("SteeringWheelPivot");
        steerPivot.transform.SetParent(root.transform, false);
        steerPivot.transform.localPosition = new Vector3(-0.42f, 0.92f, 0.42f);

        GameObject lHandIK = new GameObject("LeftHandIKTarget");
        lHandIK.transform.SetParent(steerPivot.transform, false);
        lHandIK.transform.localPosition = new Vector3(-0.18f, 0f, 0f);

        GameObject rHandIK = new GameObject("RightHandIKTarget");
        rHandIK.transform.SetParent(steerPivot.transform, false);
        rHandIK.transform.localPosition = new Vector3(0.18f, 0f, 0f);

        GameObject seatAnchor = new GameObject("DriverSeatAnchor");
        seatAnchor.transform.SetParent(root.transform, false);
        seatAnchor.transform.localPosition = new Vector3(-0.42f, 0.42f, -0.05f);

        GameObject exitLeft = new GameObject("ExitPoint_L");
        exitLeft.transform.SetParent(root.transform, false);
        exitLeft.transform.localPosition = new Vector3(-wid * 0.88f, 0.25f, 0f);

        GameObject camFocus = new GameObject("CameraFocusPoint");
        camFocus.transform.SetParent(root.transform, false);
        camFocus.transform.localPosition = new Vector3(0f, 1.1f, 0f);

        // 4 Independent Raycast Wheels + Multi-Spoke Meshes + Brake Calipers + Skid Trails + Drift Smoke
        Mesh wheelMesh = NeonSmoothMeshFactory.BuildSculptedWheelMesh(0.37f, 0.27f, 24);
        Material tireMat = NeonSmoothMeshFactory.CreatePbrMaterial(new Color(0.08f, 0.08f, 0.09f), 0.22f, 0.42f);
        Material caliperMat = NeonSmoothMeshFactory.CreatePbrMaterial(new Color(0.95f, 0.14f, 0.16f), 0.7f, 0.8f);
        Material skidMat = NeonSmoothMeshFactory.CreateUnlitEmissiveMaterial(new Color(0.05f, 0.05f, 0.06f, 0.75f));

        Vector3[] mountOffsets =
        {
            new Vector3(-wid * 0.45f, 0.62f,  len * 0.31f),
            new Vector3( wid * 0.45f, 0.62f,  len * 0.31f),
            new Vector3(-wid * 0.45f, 0.62f, -len * 0.31f),
            new Vector3( wid * 0.45f, 0.62f, -len * 0.31f)
        };
        string[] labels = { "FL", "FR", "RL", "RR" };

        var rw = new ArcadeSimVehicleController.RaycastWheel[4];
        for (int i = 0; i < 4; i++)
        {
            GameObject mount = new GameObject($"WheelMount_{labels[i]}");
            mount.transform.SetParent(root.transform, false);
            mount.transform.localPosition = mountOffsets[i];

            GameObject wVisual = new GameObject($"WheelMesh_{labels[i]}");
            wVisual.transform.SetParent(fallbackVisual.transform, false);
            wVisual.AddComponent<MeshFilter>().sharedMesh = wheelMesh;
            wVisual.AddComponent<MeshRenderer>().sharedMaterial = tireMat;

            GameObject caliper = GameObject.CreatePrimitive(PrimitiveType.Cube);
            caliper.name = $"Caliper_{labels[i]}";
            caliper.transform.SetParent(fallbackVisual.transform, false);
            caliper.transform.localScale = new Vector3(0.08f, 0.18f, 0.14f);
            Destroy(caliper.GetComponent<Collider>());
            caliper.GetComponent<Renderer>().sharedMaterial = caliperMat;

            GameObject skidGo = new GameObject($"SkidTrail_{labels[i]}");
            skidGo.transform.SetParent(mount.transform, false);
            TrailRenderer tr = skidGo.AddComponent<TrailRenderer>();
            tr.time = 3.5f;
            tr.startWidth = 0.22f;
            tr.endWidth = 0.22f;
            tr.emitting = false;
            tr.sharedMaterial = skidMat;

            ParticleSystem driftPs = i >= 2 ? CreateParticleVfx(mount.transform, "DriftSmoke", new Color(0.85f, 0.88f, 0.94f, 0.45f), 0.65f, 14f) : null;

            rw[i] = new ArcadeSimVehicleController.RaycastWheel
            {
                label = labels[i],
                mountPoint = mount.transform,
                wheelMesh = wVisual.transform,
                caliperMesh = caliper.transform,
                skidTrail = tr,
                driftSmoke = driftPs,
                isSteerable = i < 2,
                isDriven = true,
                isRear = i >= 2
            };
        }

        // Working Headlights, Emissive Taillights & Police Lightbar
        Light[] heads =
        {
            CreateSpotLight(root.transform, "Headlight_L", new Vector3(-wid * 0.34f, 0.65f, len * 0.48f), Color.white, 28f, 8f),
            CreateSpotLight(root.transform, "Headlight_R", new Vector3( wid * 0.34f, 0.65f, len * 0.48f), Color.white, 28f, 8f)
        };

        GameObject tailBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
        tailBar.name = "BrakeTaillightBar";
        tailBar.transform.SetParent(fallbackVisual.transform, false);
        tailBar.transform.localPosition = new Vector3(0f, 0.68f, -len * 0.49f);
        tailBar.transform.localScale = new Vector3(wid * 0.78f, 0.11f, 0.06f);
        Destroy(tailBar.GetComponent<Collider>());
        Renderer tailRend = tailBar.GetComponent<Renderer>();
        tailRend.sharedMaterial = NeonSmoothMeshFactory.CreatePbrMaterial(new Color(0.5f, 0.04f, 0.04f), 0.2f, 0.8f, Color.red * 1.5f);

        Light redSiren = null;
        Light blueSiren = null;
        if (isPolice)
        {
            GameObject lightBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lightBar.name = "PoliceLightbar";
            lightBar.transform.SetParent(root.transform, false);
            lightBar.transform.localPosition = new Vector3(0f, isSwat ? 1.56f : 1.26f, -0.15f);
            lightBar.transform.localScale = new Vector3(wid * 0.56f, 0.11f, 0.24f);
            Destroy(lightBar.GetComponent<Collider>());
            lightBar.GetComponent<Renderer>().sharedMaterial = NeonSmoothMeshFactory.CreateUnlitEmissiveMaterial(new Color(0.2f, 0.65f, 1f) * 3f);

            redSiren = CreatePointLight(root.transform, "SirenRed", new Vector3(-0.35f, hgt * 1.15f, -0.05f), new Color(1f, 0.1f, 0.15f), 14f, 6f);
            blueSiren = CreatePointLight(root.transform, "SirenBlue", new Vector3(0.35f, hgt * 1.15f, -0.05f), new Color(0.15f, 0.5f, 1f), 14f, 6f);
            redSiren.enabled = false;
            blueSiren.enabled = false;
        }

        // Damage & Destruction VFX
        ParticleSystem hoodSmoke = CreateParticleVfx(root.transform, "HoodSmokeVFX", new Color(0.25f, 0.25f, 0.28f, 0.65f), 0.9f, 16f, new Vector3(0f, 0.9f, len * 0.34f));
        ParticleSystem engineFire = CreateParticleVfx(root.transform, "EngineFireVFX", new Color(1f, 0.38f, 0.08f, 0.85f), 0.75f, 24f, new Vector3(0f, 0.95f, len * 0.34f));
        ParticleSystem sparks = CreateParticleVfx(root.transform, "ImpactSparksVFX", new Color(1f, 0.85f, 0.25f, 1f), 0.2f, 35f, Vector3.zero, true);
        ParticleSystem explosion = CreateParticleVfx(root.transform, "ExplosionVFX", new Color(1f, 0.45f, 0.1f, 0.95f), 2.4f, 55f, Vector3.up, true);

        ArcadeSimVehicleController ctrl = root.AddComponent<ArcadeSimVehicleController>();
        ctrl.ConfigureRuntimeVehicle(
            isPolice, topSpeedKmh, driveForce,
            seatAnchor.transform, exitLeft.transform, doorPivot.transform,
            steerPivot.transform, lHandIK.transform, rHandIK.transform, camFocus.transform,
            rw, heads, null, tailRend, redSiren, blueSiren,
            hoodSmoke, engineFire, sparks, explosion);

        ParticleSystem nitroFlame = CreateParticleVfx(root.transform, "NitroFlameVFX", new Color(0.12f, 0.85f, 1f, 0.95f), 0.36f, 45f, new Vector3(0f, 0.36f, -len * 0.52f));
        ctrl.SetNitroFlameVfx(nitroFlame);

        if (NeonAssetRegistry.Instance != null && !string.IsNullOrEmpty(glbFileName))
        {
            Vector3 glbScale = isSwat ? new Vector3(1.16f, 1.32f, 1.18f) : Vector3.one;
            NeonAssetRegistry.Instance.TryUpgradeVehicleVisualAsync(ctrl, glbFileName, fallbackVisual, paintColor, glbScale);
        }

        return ctrl;
    }

    public ThirdPersonCharacterController SpawnPlayer(Vector3 spawnPos)
    {
        GameObject playerGo = new GameObject("PlayerRig");
        playerGo.transform.position = spawnPos;
        playerGo.tag = "Player";
        playerGo.layer = 6;

        CharacterController cc = playerGo.AddComponent<CharacterController>();
        cc.height = 1.82f;
        cc.radius = 0.34f;
        cc.center = new Vector3(0f, 0.91f, 0f);
        cc.slopeLimit = 46f;
        cc.stepOffset = 0.38f;

        GameObject camPivot = new GameObject("CameraPivot");
        camPivot.transform.SetParent(playerGo.transform, false);
        camPivot.transform.localPosition = new Vector3(0f, 1.55f, 0f);

        GameObject fallbackVisual = BuildSmoothArticulatedHumanoid(playerGo.transform, new Color(0.12f, 0.16f, 0.24f), new Color(0.08f, 0.92f, 1f),
            out Transform torso, out Transform lArm, out Transform rArm, out Transform lLeg, out Transform rLeg);

        ThirdPersonCharacterController ctrl = playerGo.AddComponent<ThirdPersonCharacterController>();
        ctrl.ConfigureRuntimeRig(camPivot.transform, torso, lArm, rArm, lLeg, rLeg);

        if (NeonAssetRegistry.Instance != null)
        {
            NeonAssetRegistry.Instance.TryUpgradeCharacterVisualAsync(ctrl, "player_character.glb", fallbackVisual);
        }

        return ctrl;
    }

    public Transform SpawnAmbientPedestrian(string name, Color jacketColor)
    {
        GameObject go = new GameObject(name);
        GameObject fallback = BuildSmoothArticulatedHumanoid(go.transform, jacketColor, new Color(0.95f, 0.45f, 0.25f), out _, out _, out _, out _, out _);
        if (NeonAssetRegistry.Instance != null)
        {
            string pedGlb = (name.GetHashCode() & 1) == 0 ? "pedestrian.glb" : "cyber_npc.glb";
            NeonAssetRegistry.Instance.TryUpgradePedestrianVisualAsync(go.transform, pedGlb, fallback);
        }
        return go.transform;
    }

    private GameObject BuildSmoothArticulatedHumanoid(
        Transform parent,
        Color jacketColor,
        Color neonAccent,
        out Transform torsoPivot,
        out Transform lArmPivot,
        out Transform rArmPivot,
        out Transform lLegPivot,
        out Transform rLegPivot)
    {
        GameObject rig = new GameObject("SculptedHumanoidFallback");
        rig.transform.SetParent(parent, false);

        Material jacketMat = NeonSmoothMeshFactory.CreatePbrMaterial(jacketColor, 0.18f, 0.62f);
        Material pantsMat = NeonSmoothMeshFactory.CreatePbrMaterial(new Color(0.09f, 0.1f, 0.14f), 0.1f, 0.4f);
        Material skinMat = NeonSmoothMeshFactory.CreatePbrMaterial(new Color(0.76f, 0.58f, 0.46f), 0.05f, 0.35f);
        Material visorMat = NeonSmoothMeshFactory.CreateUnlitEmissiveMaterial(neonAccent * 2.4f);

        Mesh torsoMesh = NeonSmoothMeshFactory.BuildTaperedLimbMesh(0.58f, 0.22f, 0.17f, 16, 8);
        Mesh limbMesh = NeonSmoothMeshFactory.BuildTaperedLimbMesh(0.54f, 0.085f, 0.058f, 12, 6);
        Mesh legMesh = NeonSmoothMeshFactory.BuildTaperedLimbMesh(0.84f, 0.11f, 0.07f, 12, 6);

        torsoPivot = new GameObject("Torso").transform;
        torsoPivot.SetParent(rig.transform, false);
        torsoPivot.localPosition = new Vector3(0f, 1.46f, 0f);
        torsoPivot.gameObject.AddComponent<MeshFilter>().sharedMesh = torsoMesh;
        torsoPivot.gameObject.AddComponent<MeshRenderer>().sharedMaterial = jacketMat;

        GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        head.transform.SetParent(torsoPivot, false);
        head.transform.localPosition = new Vector3(0f, 0.18f, 0f);
        head.transform.localScale = new Vector3(0.24f, 0.28f, 0.25f);
        Destroy(head.GetComponent<Collider>());
        head.GetComponent<Renderer>().sharedMaterial = skinMat;

        GameObject visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        visor.transform.SetParent(head.transform, false);
        visor.transform.localPosition = new Vector3(0f, 0.08f, 0.42f);
        visor.transform.localScale = new Vector3(0.72f, 0.22f, 0.25f);
        Destroy(visor.GetComponent<Collider>());
        visor.GetComponent<Renderer>().sharedMaterial = visorMat;

        lArmPivot = CreateLimbPart(torsoPivot, "LeftArm", new Vector3(-0.24f, -0.06f, 0f), limbMesh, jacketMat);
        rArmPivot = CreateLimbPart(torsoPivot, "RightArm", new Vector3(0.24f, -0.06f, 0f), limbMesh, jacketMat);
        lLegPivot = CreateLimbPart(rig.transform, "LeftLeg", new Vector3(-0.11f, 0.86f, 0f), legMesh, pantsMat);
        rLegPivot = CreateLimbPart(rig.transform, "RightLeg", new Vector3(0.11f, 0.86f, 0f), legMesh, pantsMat);

        return rig;
    }

    private Transform CreateLimbPart(Transform parent, string name, Vector3 localPos, Mesh mesh, Material mat)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go.transform;
    }

    private Light CreateSpotLight(Transform parent, string name, Vector3 localPos, Color color, float range, float intensity)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Spot;
        l.color = color;
        l.range = range;
        l.spotAngle = 52f;
        l.intensity = intensity;
        l.shadows = LightShadows.None;
        return l;
    }

    private Light CreatePointLight(Transform parent, string name, Vector3 localPos, Color color, float range, float intensity)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.range = range;
        l.intensity = intensity;
        l.shadows = LightShadows.None;
        return l;
    }

    private ParticleSystem CreateParticleVfx(Transform parent, string name, Color color, float startSize, float rate, Vector3 localPos = default, bool oneShot = false)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = !oneShot;
        main.duration = oneShot ? 0.6f : 2f;
        main.startLifetime = oneShot ? 0.5f : 1.1f;
        main.startSpeed = oneShot ? 7f : 1.8f;
        main.startSize = startSize;
        main.startColor = color;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var em = ps.emission;
        em.rateOverTime = oneShot ? 0f : rate;
        if (oneShot) em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.RoundToInt(rate)) });

        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = NeonSmoothMeshFactory.CreateUnlitEmissiveMaterial(color);
        return ps;
    }
}
