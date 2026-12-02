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

    private readonly List<Light> _streetLights = new List<Light>();

    public void BuildIndustrialMetropolis()
    {
        GameObject cityRoot = new GameObject("ViceCoast_ModernCity");
        cityRoot.transform.SetParent(transform, false);

        // 1. Bright Sunlit Modern Asphalt Road Grid (DrivableGround Layer 8)
        Texture2D asphaltTex = NeonSmoothMeshFactory.CreateSunlitAsphaltTexture(512);
        WetAsphaltMaterial = NeonSmoothMeshFactory.CreatePbrMaterial(Color.white, 0.04f, 0.34f);
        WetAsphaltMaterial.mainTexture = asphaltTex;
        WetAsphaltMaterial.mainTextureScale = new Vector2(18f, 18f);

        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.name = "CityAsphaltRoadGrid";
        ground.transform.SetParent(cityRoot.transform, false);
        ground.transform.position = new Vector3(0f, -10f, 0f);
        ground.transform.localScale = new Vector3(380f, 20f, 380f);
        ground.layer = 8;
        ground.tag = "Ground";
        ground.GetComponent<Renderer>().sharedMaterial = WetAsphaltMaterial;

        // Daylight Sky Reflection Probe for crisp car clearcoat & skyscraper glass reflections
        GameObject probeGo = new GameObject("CityDaylightReflectionProbe");
        probeGo.transform.SetParent(cityRoot.transform, false);
        probeGo.transform.position = new Vector3(0f, 12f, 0f);
        ReflectionProbe probe = probeGo.AddComponent<ReflectionProbe>();
        probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
        probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.OnAwake;
        probe.size = new Vector3(380f, 90f, 380f);
        probe.resolution = 128;
        probe.intensity = 1.15f;

        // 2. Modern GTA 5 / GTA 6 Architectural Materials (Glass Towers + Miami Pastel Stucco)
        Material[] buildingMats =
        {
            CreateBuildingMat(new Color(0.78f, 0.83f, 0.88f), new Color(0.32f, 0.56f, 0.78f), true, 0.65f, 0.86f),  // Reflective Steel-Blue Glass Tower
            CreateBuildingMat(new Color(0.95f, 0.90f, 0.82f), new Color(0.28f, 0.45f, 0.58f), false, 0.08f, 0.38f), // Warm Miami Cream Art Deco
            CreateBuildingMat(new Color(0.86f, 0.72f, 0.62f), new Color(0.24f, 0.38f, 0.52f), false, 0.08f, 0.36f), // Coastal Terracotta Residence
            CreateBuildingMat(new Color(0.70f, 0.86f, 0.84f), new Color(0.26f, 0.52f, 0.68f), false, 0.12f, 0.42f), // Vice City Ocean Teal Hotel
            CreateBuildingMat(new Color(0.88f, 0.89f, 0.91f), new Color(0.38f, 0.60f, 0.82f), true, 0.55f, 0.82f)   // Modern White Concrete & Glass
        };

        Material sidewalkMat = NeonSmoothMeshFactory.CreatePbrMaterial(Color.white, 0.02f, 0.24f);
        sidewalkMat.mainTexture = NeonSmoothMeshFactory.CreateSidewalkConcreteTexture(256);
        sidewalkMat.mainTextureScale = new Vector2(8f, 8f);

        Material grassMat = NeonSmoothMeshFactory.CreatePbrMaterial(new Color(0.26f, 0.56f, 0.24f), 0.02f, 0.18f);
        Material roofConcreteMat = NeonSmoothMeshFactory.CreatePbrMaterial(new Color(0.68f, 0.68f, 0.66f), 0.05f, 0.25f);
        Material palmTrunkMat = NeonSmoothMeshFactory.CreatePbrMaterial(new Color(0.46f, 0.36f, 0.26f), 0.02f, 0.15f);
        Material palmLeafMat = NeonSmoothMeshFactory.CreatePbrMaterial(new Color(0.18f, 0.54f, 0.22f), 0.04f, 0.32f);

        // Shared Smooth Organic Palm Tree Meshes & Rounded Curb Mesh
        Mesh palmTrunkMesh = NeonSmoothMeshFactory.BuildCurvedPalmTrunkMesh(8.2f, 1.35f, 12, 10);
        Mesh palmCanopyMesh = NeonSmoothMeshFactory.BuildPalmCanopyMesh(9, 3.6f);
        Mesh roundedCurbMesh = NeonSmoothMeshFactory.BuildRoundedArchitecturalMesh(40f, 0.26f, 40f, 4.5f, 0.99f, 6);
        Mesh roundedLawnMesh = NeonSmoothMeshFactory.BuildRoundedArchitecturalMesh(38f, 0.12f, 38f, 4.0f, 0.99f, 6);

        // 3. Build Curved Modern City Blocks + Boulevard Palm Trees (Zero Sharp Minecraft Cubes!)
        int blockIdx = 0;
        for (int gx = -2; gx <= 2; gx++)
        {
            for (int gz = -2; gz <= 2; gz++)
            {
                if (gx == 0 && gz == 0) continue;

                Vector3 blockCenter = new Vector3(gx * 62f, 0f, gz * 62f);
                float w = 31f;
                float d = 31f;
                float h = 18f + ((Mathf.Abs(gx * 7 + gz * 13) % 5) * 13f);
                bool isSkyscraper = h >= 42f;

                // Smooth Rounded Concrete Sidewalk Island
                GameObject curb = new GameObject($"SidewalkIsland_{gx}_{gz}");
                curb.transform.SetParent(cityRoot.transform, false);
                curb.transform.position = blockCenter;
                curb.layer = 8;
                curb.AddComponent<MeshFilter>().sharedMesh = roundedCurbMesh;
                curb.AddComponent<MeshRenderer>().sharedMaterial = sidewalkMat;
                BoxCollider curbCol = curb.AddComponent<BoxCollider>();
                curbCol.center = new Vector3(0f, 0.13f, 0f);
                curbCol.size = new Vector3(39.5f, 0.26f, 39.5f);

                // Landscaped Green Lawn Strip around base
                GameObject lawn = new GameObject($"Lawn_{gx}_{gz}");
                lawn.transform.SetParent(cityRoot.transform, false);
                lawn.transform.position = blockCenter + new Vector3(0f, 0.24f, 0f);
                lawn.AddComponent<MeshFilter>().sharedMesh = roundedLawnMesh;
                lawn.AddComponent<MeshRenderer>().sharedMaterial = grassMat;

                // Smooth Rounded-Corner Modern Tower (Chamfered & Setback — NOT a sharp cube!)
                float cornerRad = isSkyscraper ? 5.2f : 3.2f;
                float taper = isSkyscraper ? 0.93f : 0.98f;
                Mesh towerMesh = NeonSmoothMeshFactory.BuildRoundedArchitecturalMesh(w, h, d, cornerRad, taper, 7);

                GameObject tower = new GameObject($"ModernBuilding_{gx}_{gz}");
                tower.transform.SetParent(cityRoot.transform, false);
                tower.transform.position = blockCenter + new Vector3(0f, 0.26f, 0f);
                tower.AddComponent<MeshFilter>().sharedMesh = towerMesh;
                tower.AddComponent<MeshRenderer>().sharedMaterial = buildingMats[blockIdx % buildingMats.Length];
                BoxCollider towerCol = tower.AddComponent<BoxCollider>();
                towerCol.center = new Vector3(0f, h * 0.5f, 0f);
                towerCol.size = new Vector3(w * 0.96f, h, d * 0.96f);

                // Stepped Rounded Penthouse Tier on Taller Towers
                if (h > 28f)
                {
                    Mesh pentMesh = NeonSmoothMeshFactory.BuildRoundedArchitecturalMesh(w * 0.62f, 7.5f, d * 0.62f, 3.6f, 0.92f, 6);
                    GameObject pent = new GameObject($"Penthouse_{gx}_{gz}");
                    pent.transform.SetParent(cityRoot.transform, false);
                    pent.transform.position = blockCenter + new Vector3(0f, h + 0.2f, 0f);
                    pent.AddComponent<MeshFilter>().sharedMesh = pentMesh;
                    pent.AddComponent<MeshRenderer>().sharedMaterial = buildingMats[(blockIdx + 1) % buildingMats.Length];
                }

                // Rooftop Helipad / AC Dome Detail
                GameObject roofCap = new GameObject($"RoofTerrace_{gx}_{gz}");
                roofCap.transform.SetParent(cityRoot.transform, false);
                roofCap.transform.position = blockCenter + new Vector3(0f, h + 0.28f, 0f);
                roofCap.AddComponent<MeshFilter>().sharedMesh = NeonSmoothMeshFactory.BuildRoundedArchitecturalMesh(w * 0.82f, 0.55f, d * 0.82f, 3.0f, 0.98f, 5);
                roofCap.AddComponent<MeshRenderer>().sharedMaterial = roofConcreteMat;

                // Plant 2 Curved Coastal Palm Trees on opposite corners of every city block
                SpawnPalmTree(cityRoot.transform, blockCenter + new Vector3(17.5f, 0.24f, 17.5f), blockIdx * 55f, palmTrunkMesh, palmCanopyMesh, palmTrunkMat, palmLeafMat);
                SpawnPalmTree(cityRoot.transform, blockCenter + new Vector3(-17.5f, 0.24f, -17.5f), blockIdx * 55f + 165f, palmTrunkMesh, palmCanopyMesh, palmTrunkMat, palmLeafMat);

                blockIdx++;
            }
        }

        // Palm-lined Central Plaza Boulevard sitting cleanly inside raised landscaped sidewalk planters
        for (int z = -18; z <= 18; z += 18)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 pPos = new Vector3(side * 15.5f, 0f, z);
                GameObject planter = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                planter.transform.SetParent(cityRoot.transform, false);
                planter.transform.position = pPos + new Vector3(0f, 0.14f, 0f);
                planter.transform.localScale = new Vector3(2.4f, 0.14f, 2.4f);
                planter.GetComponent<Renderer>().sharedMaterial = grassMat;
                SpawnPalmTree(cityRoot.transform, pPos + new Vector3(0f, 0.22f, 0f), z * 11f + (side > 0 ? 180f : 0f), palmTrunkMesh, palmCanopyMesh, palmTrunkMat, palmLeafMat);
            }
        }

        // 4. Modern Concrete Coastal Highway Overpass + Smooth Ramps
        BuildOverpassAndRamps(cityRoot.transform, roofConcreteMat);

        // 5. Modern LS-Customs / Pay-and-Spray Safehouse Bays
        SafehouseLocations = new[]
        {
            BuildSafehouseZone(cityRoot.transform, new Vector3(-31f, 0f, -31f), "CustomsGarage_West"),
            BuildSafehouseZone(cityRoot.transform, new Vector3(93f, 0f, 93f), "CustomsGarage_North")
        };

        // 6. Traffic, Pedestrian & Police Spawn Waypoint Loops
        RoadWaypoints = CreateLoopWaypoints(cityRoot.transform, "RoadWaypoints", new[]
        {
            new Vector3(-31f, 0.3f, -93f),
            new Vector3( 31f, 0.3f, -93f),
            new Vector3( 31f, 0.3f,  93f),
            new Vector3(-31f, 0.3f,  93f)
        });

        SidewalkWaypoints = CreateLoopWaypoints(cityRoot.transform, "SidewalkWaypoints", new[]
        {
            new Vector3(-18f, 0.3f, -18f),
            new Vector3( 18f, 0.3f, -18f),
            new Vector3( 18f, 0.3f,  18f),
            new Vector3(-18f, 0.3f,  18f)
        });

        PoliceSpawnPoints = CreateLoopWaypoints(cityRoot.transform, "PoliceSpawnPoints", new[]
        {
            new Vector3( 0f, 0.8f,  93f),
            new Vector3( 0f, 0.8f, -93f),
            new Vector3( 93f, 0.8f,  0f),
            new Vector3(-93f, 0.8f,  0f)
        });

        CityNeonLights = _streetLights.ToArray();
    }

    private Material CreateBuildingMat(Color wallTint, Color glassTint, bool isGlass, float metallic, float smoothness)
    {
        Texture2D tex = NeonSmoothMeshFactory.CreateModernBuildingTexture(wallTint, glassTint, isGlass, 512);
        Material mat = NeonSmoothMeshFactory.CreatePbrMaterial(Color.white, metallic, smoothness);
        mat.mainTexture = tex;
        return mat;
    }

    private void SpawnPalmTree(Transform parent, Vector3 pos, float yawDeg, Mesh trunkMesh, Mesh canopyMesh, Material trunkMat, Material leafMat)
    {
        GameObject tree = new GameObject("PalmTree");
        tree.transform.SetParent(parent, false);
        tree.transform.position = pos;
        tree.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

        GameObject trunk = new GameObject("Trunk");
        trunk.transform.SetParent(tree.transform, false);
        trunk.AddComponent<MeshFilter>().sharedMesh = trunkMesh;
        trunk.AddComponent<MeshRenderer>().sharedMaterial = trunkMat;

        GameObject crown = new GameObject("PalmCanopy");
        crown.transform.SetParent(tree.transform, false);
        crown.transform.localPosition = new Vector3(1.33f, 8.15f, 0f);
        crown.AddComponent<MeshFilter>().sharedMesh = canopyMesh;
        MeshRenderer crRend = crown.AddComponent<MeshRenderer>();
        crRend.sharedMaterial = leafMat;
        crRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private void BuildOverpassAndRamps(Transform parent, Material concreteMat)
    {
        Material steelRailMat = NeonSmoothMeshFactory.CreatePbrMaterial(new Color(0.58f, 0.62f, 0.66f), 0.78f, 0.68f);

        GameObject deck = new GameObject("HighwayOverpassDeck");
        deck.transform.SetParent(parent, false);
        deck.transform.position = new Vector3(0f, 6.4f, -31f);
        deck.layer = 8;
        deck.tag = "Ground";
        deck.AddComponent<MeshFilter>().sharedMesh = NeonSmoothMeshFactory.BuildRoundedArchitecturalMesh(110f, 0.8f, 14f, 1.2f, 1f, 4);
        deck.AddComponent<MeshRenderer>().sharedMaterial = WetAsphaltMaterial;
        BoxCollider deckCol = deck.AddComponent<BoxCollider>();
        deckCol.center = new Vector3(0f, 0.4f, 0f);
        deckCol.size = new Vector3(110f, 0.8f, 14f);

        CreateRamp(parent, "OverpassRamp_West", new Vector3(-72f, 3.2f, -31f), new Vector3(0f, 0f, 14f), new Vector3(36f, 0.6f, 13.5f), WetAsphaltMaterial);
        CreateRamp(parent, "OverpassRamp_East", new Vector3( 72f, 3.2f, -31f), new Vector3(0f, 0f, -14f), new Vector3(36f, 0.6f, 13.5f), WetAsphaltMaterial);

        for (int p = -2; p <= 2; p++)
        {
            GameObject pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pillar.name = $"OverpassColumn_{p}";
            pillar.transform.SetParent(parent, false);
            pillar.transform.position = new Vector3(p * 24f, 3.3f, -31f);
            pillar.transform.localScale = new Vector3(1.5f, 3.4f, 1.5f);
            pillar.GetComponent<Renderer>().sharedMaterial = concreteMat;
        }

        for (int side = -1; side <= 1; side += 2)
        {
            GameObject rail = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rail.name = side < 0 ? "Guardrail_S" : "Guardrail_N";
            rail.transform.SetParent(parent, false);
            rail.transform.position = new Vector3(0f, 7.65f, -31f + side * 6.7f);
            rail.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            rail.transform.localScale = new Vector3(0.24f, 55f, 0.24f);
            Destroy(rail.GetComponent<Collider>());
            rail.GetComponent<Renderer>().sharedMaterial = steelRailMat;
        }

        // Modern Cylindrical Boulevard Streetlamps (night lights off during sunlit afternoon)
        for (int z = -90; z <= 90; z += 36)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pole.name = $"StreetLamp_{z}_{side}";
                pole.transform.SetParent(parent, false);
                pole.transform.position = new Vector3(side * 12.2f, 3.6f, z);
                pole.transform.localScale = new Vector3(0.18f, 3.6f, 0.18f);
                Destroy(pole.GetComponent<Collider>());
                pole.GetComponent<Renderer>().sharedMaterial = steelRailMat;

                GameObject arm = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                arm.transform.SetParent(pole.transform, false);
                arm.transform.localPosition = new Vector3(-side * 3.8f, 0.96f, 0f);
                arm.transform.localRotation = Quaternion.Euler(0f, 0f, 82f * side);
                arm.transform.localScale = new Vector3(0.65f, 4.5f, 0.65f);
                Destroy(arm.GetComponent<Collider>());
                arm.GetComponent<Renderer>().sharedMaterial = steelRailMat;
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

        // Clean modern repair bay pad (subtle GTA emerald marker ring)
        GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.transform.SetParent(zone.transform, false);
        ring.transform.localPosition = new Vector3(0f, 0.04f, 0f);
        ring.transform.localScale = new Vector3(9.5f, 0.04f, 9.5f);
        Destroy(ring.GetComponent<Collider>());
        ring.GetComponent<Renderer>().sharedMaterial = NeonSmoothMeshFactory.CreatePbrMaterial(new Color(0.18f, 0.72f, 0.36f), 0.1f, 0.4f);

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

        float len = isSwat ? 5.4f : 4.55f;
        float wid = isSwat ? 2.2f : 1.96f;
        float hgt = isSwat ? 1.8f : 1.32f;

        BoxCollider chassisCol = root.AddComponent<BoxCollider>();
        chassisCol.center = new Vector3(0f, hgt * 0.56f, 0f);
        chassisCol.size = new Vector3(wid * 0.92f, hgt * 0.62f, len * 0.94f);

        GameObject fallbackVisual = new GameObject("SculptedFallbackBody");
        fallbackVisual.transform.SetParent(root.transform, false);

        MeshFilter bodyMf = fallbackVisual.AddComponent<MeshFilter>();
        bodyMf.sharedMesh = NeonSmoothMeshFactory.BuildSculptedVehicleBodyMesh(len, wid, hgt, isSwat);
        MeshRenderer bodyMr = fallbackVisual.AddComponent<MeshRenderer>();
        bodyMr.sharedMaterial = NeonSmoothMeshFactory.CreatePbrMaterial(paintColor, 0.72f, 0.92f);

        GameObject doorPivot = new GameObject("DoorPivot_FL");
        doorPivot.transform.SetParent(root.transform, false);
        doorPivot.transform.localPosition = new Vector3(-wid * 0.46f, 0.65f, 0.45f);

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
        seatAnchor.transform.localPosition = new Vector3(-0.36f, 0.72f, -0.18f);

        GameObject exitLeft = new GameObject("ExitPoint_L");
        exitLeft.transform.SetParent(root.transform, false);
        exitLeft.transform.localPosition = new Vector3(-wid * 0.88f, 0.25f, 0f);

        GameObject camFocus = new GameObject("CameraFocusPoint");
        camFocus.transform.SetParent(root.transform, false);
        camFocus.transform.localPosition = new Vector3(0f, 0.95f, 0f);

        Mesh wheelMesh = NeonSmoothMeshFactory.BuildSculptedWheelMesh(0.37f, 0.27f, 24);
        Material tireMat = NeonSmoothMeshFactory.CreatePbrMaterial(new Color(0.12f, 0.12f, 0.13f), 0.15f, 0.35f);
        Material caliperMat = NeonSmoothMeshFactory.CreatePbrMaterial(new Color(0.92f, 0.14f, 0.16f), 0.7f, 0.8f);
        Material skidMat = NeonSmoothMeshFactory.CreateUnlitEmissiveMaterial(new Color(0.08f, 0.08f, 0.09f, 0.65f));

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

            ParticleSystem driftPs = i >= 2 ? CreateParticleVfx(mount.transform, "DriftSmoke", new Color(0.9f, 0.9f, 0.92f, 0.45f), 0.65f, 14f) : null;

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

        Light[] heads =
        {
            CreateSpotLight(root.transform, "Headlight_L", new Vector3(-wid * 0.34f, 0.65f, len * 0.48f), new Color(1f, 0.98f, 0.92f), 26f, 6f),
            CreateSpotLight(root.transform, "Headlight_R", new Vector3( wid * 0.34f, 0.65f, len * 0.48f), new Color(1f, 0.98f, 0.92f), 26f, 6f)
        };

        GameObject tailBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
        tailBar.name = "BrakeTaillightBar";
        tailBar.transform.SetParent(fallbackVisual.transform, false);
        tailBar.transform.localPosition = new Vector3(0f, 0.68f, -len * 0.49f);
        tailBar.transform.localScale = new Vector3(wid * 0.78f, 0.11f, 0.06f);
        Destroy(tailBar.GetComponent<Collider>());
        Renderer tailRend = tailBar.GetComponent<Renderer>();
        tailRend.sharedMaterial = NeonSmoothMeshFactory.CreatePbrMaterial(new Color(0.65f, 0.05f, 0.05f), 0.2f, 0.8f, Color.red * 1.1f);

        Light redSiren = null;
        Light blueSiren = null;
        if (isPolice)
        {
            GameObject lightBar = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            lightBar.name = "PoliceLightbar";
            lightBar.transform.SetParent(root.transform, false);
            lightBar.transform.localPosition = new Vector3(0f, isSwat ? 1.54f : 1.24f, -0.15f);
            lightBar.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            lightBar.transform.localScale = new Vector3(0.11f, 0.48f, 0.16f);
            Destroy(lightBar.GetComponent<Collider>());
            lightBar.GetComponent<Renderer>().sharedMaterial = NeonSmoothMeshFactory.CreateUnlitEmissiveMaterial(new Color(0.2f, 0.55f, 1f) * 2.2f);

            redSiren = CreatePointLight(root.transform, "SirenRed", new Vector3(-0.35f, hgt * 1.15f, -0.05f), new Color(1f, 0.1f, 0.15f), 14f, 6f);
            blueSiren = CreatePointLight(root.transform, "SirenBlue", new Vector3(0.35f, hgt * 1.15f, -0.05f), new Color(0.15f, 0.5f, 1f), 14f, 6f);
            redSiren.enabled = false;
            blueSiren.enabled = false;
        }

        ParticleSystem hoodSmoke = CreateParticleVfx(root.transform, "HoodSmokeVFX", new Color(0.35f, 0.35f, 0.38f, 0.65f), 0.9f, 16f, new Vector3(0f, 0.9f, len * 0.34f));
        ParticleSystem engineFire = CreateParticleVfx(root.transform, "EngineFireVFX", new Color(1f, 0.42f, 0.08f, 0.85f), 0.75f, 24f, new Vector3(0f, 0.95f, len * 0.34f));
        ParticleSystem sparks = CreateParticleVfx(root.transform, "ImpactSparksVFX", new Color(1f, 0.85f, 0.25f, 1f), 0.2f, 35f, Vector3.zero, true);
        ParticleSystem explosion = CreateParticleVfx(root.transform, "ExplosionVFX", new Color(1f, 0.45f, 0.1f, 0.95f), 2.4f, 55f, Vector3.up, true);

        ArcadeSimVehicleController ctrl = root.AddComponent<ArcadeSimVehicleController>();
        ctrl.ConfigureRuntimeVehicle(
            isPolice, topSpeedKmh, driveForce,
            seatAnchor.transform, exitLeft.transform, doorPivot.transform,
            steerPivot.transform, lHandIK.transform, rHandIK.transform, camFocus.transform,
            rw, heads, null, tailRend, redSiren, blueSiren,
            hoodSmoke, engineFire, sparks, explosion);

        ParticleSystem nitroFlame = CreateParticleVfx(root.transform, "NitroFlameVFX", new Color(1f, 0.55f, 0.12f, 0.9f), 0.34f, 40f, new Vector3(0f, 0.36f, -len * 0.52f));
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

        // Shoulder-level camera pivot for authentic GTA 5 / GTA 6 framing
        GameObject camPivot = new GameObject("CameraPivot");
        camPivot.transform.SetParent(playerGo.transform, false);
        camPivot.transform.localPosition = new Vector3(0f, 1.48f, 0f);

        GameObject fallbackVisual = BuildSmoothArticulatedHumanoid(playerGo.transform, new Color(0.18f, 0.24f, 0.32f),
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
        GameObject fallback = BuildSmoothArticulatedHumanoid(go.transform, jacketColor, out _, out _, out _, out _, out _);
        if (NeonAssetRegistry.Instance != null)
        {
            string pedGlb = (name.GetHashCode() & 1) == 0 ? "pedestrian.glb" : "civilian_alt.glb";
            NeonAssetRegistry.Instance.TryUpgradePedestrianVisualAsync(go.transform, pedGlb, fallback);
        }
        return go.transform;
    }

    private GameObject BuildSmoothArticulatedHumanoid(
        Transform parent,
        Color jacketColor,
        out Transform torsoPivot,
        out Transform lArmPivot,
        out Transform rArmPivot,
        out Transform lLegPivot,
        out Transform rLegPivot)
    {
        GameObject rig = new GameObject("SculptedHumanoidFallback");
        rig.transform.SetParent(parent, false);

        Material jacketMat = NeonSmoothMeshFactory.CreatePbrMaterial(jacketColor, 0.08f, 0.35f);
        Material pantsMat = NeonSmoothMeshFactory.CreatePbrMaterial(new Color(0.16f, 0.19f, 0.24f), 0.05f, 0.28f);
        Material skinMat = NeonSmoothMeshFactory.CreatePbrMaterial(new Color(0.78f, 0.60f, 0.48f), 0.02f, 0.30f);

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

        // CRITICAL: AddComponent immediately auto-plays ParticleSystem! Stop & clear immediately!
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = !oneShot;
        main.duration = oneShot ? 0.55f : 1.6f;
        main.startLifetime = oneShot ? 0.42f : 0.75f;
        main.startSpeed = oneShot ? 5.5f : 1.4f;
        main.startSize = Mathf.Min(startSize, 0.55f);
        main.maxParticles = 28;
        main.startColor = color;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.14f;

        var colLife = ps.colorOverLifetime;
        colLife.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(color, 0f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(color.a, 0f), new GradientAlphaKey(0f, 1f) }
        );
        colLife.color = new ParticleSystem.MinMaxGradient(g);

        var em = ps.emission;
        em.enabled = false;
        em.rateOverTime = oneShot ? 0f : Mathf.Min(rate, 22f);
        if (oneShot) em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Min(Mathf.RoundToInt(rate), 18)) });

        var rend = go.GetComponent<ParticleSystemRenderer>();
        rend.sharedMaterial = NeonSmoothMeshFactory.CreateSoftParticleMaterial(Color.white);
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        return ps;
    }
}
