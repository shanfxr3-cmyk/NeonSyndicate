using System.Collections.Generic;
using UnityEngine;

public static class NeonSmoothMeshFactory
{
    private static Material _litTemplate;
    private static Material _unlitTemplate;
    private static Material _emergencyDefaultTemplate;

    private static Material GetSafeLitTemplate()
    {
        if (_litTemplate != null) return _litTemplate;
        _litTemplate = Resources.Load<Material>("NeonMaterials/URP_Lit_Base");
        if (_litTemplate != null) return _litTemplate;

        Shader s = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                ?? Shader.Find("Standard")
                ?? Shader.Find("Sprites/Default");
        if (s != null)
        {
            _litTemplate = new Material(s);
            return _litTemplate;
        }
        return GetEmergencyDefaultTemplate();
    }

    private static Material GetSafeUnlitTemplate()
    {
        if (_unlitTemplate != null) return _unlitTemplate;
        _unlitTemplate = Resources.Load<Material>("NeonMaterials/URP_Unlit_Base");
        if (_unlitTemplate != null) return _unlitTemplate;

        Shader s = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Unlit/Color")
                ?? Shader.Find("Sprites/Default");
        if (s != null)
        {
            _unlitTemplate = new Material(s);
            return _unlitTemplate;
        }
        return GetSafeLitTemplate();
    }

    private static Material GetEmergencyDefaultTemplate()
    {
        if (_emergencyDefaultTemplate != null) return _emergencyDefaultTemplate;
        GameObject tmp = GameObject.CreatePrimitive(PrimitiveType.Quad);
        _emergencyDefaultTemplate = new Material(tmp.GetComponent<Renderer>().sharedMaterial);
        Object.Destroy(tmp);
        return _emergencyDefaultTemplate;
    }

    public static Material CreatePbrMaterial(Color baseColor, float metallic, float smoothness, Color? emission = null)
    {
        Material mat = new Material(GetSafeLitTemplate());
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);

        if (emission.HasValue)
        {
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission.Value);
        }
        return mat;
    }

    public static Material CreateUnlitEmissiveMaterial(Color color)
    {
        Material mat = new Material(GetSafeUnlitTemplate());
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", color);
        }
        return mat;
    }

    private static Texture2D _softParticleTex;

    /// <summary>
    /// Creates a soft, alpha-blended circular radial puff material (Sprites/Default) so smoke,
    /// fire, sparks, and exhaust flames are smooth transparent particles — NEVER opaque squares!
    /// </summary>
    public static Material CreateSoftParticleMaterial(Color tint)
    {
        if (_softParticleTex == null)
        {
            const int sz = 64;
            _softParticleTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
            _softParticleTex.wrapMode = TextureWrapMode.Clamp;
            Color32[] px = new Color32[sz * sz];
            float c = sz * 0.5f;
            for (int y = 0; y < sz; y++)
            {
                for (int x = 0; x < sz; x++)
                {
                    float dx = (x + 0.5f - c) / c;
                    float dy = (y + 0.5f - c) / c;
                    float r2 = dx * dx + dy * dy;
                    float alpha = r2 >= 1f ? 0f : Mathf.Pow(1f - r2, 2.2f);
                    px[y * sz + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            _softParticleTex.SetPixels32(px);
            _softParticleTex.Apply();
        }

        Material tmpl = Resources.Load<Material>("NeonMaterials/Sprite_Particle_Base");
        Material mat;
        if (tmpl != null)
        {
            mat = new Material(tmpl);
        }
        else
        {
            Shader s = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
            mat = s != null ? new Material(s) : new Material(GetSafeUnlitTemplate());
        }

        mat.mainTexture = _softParticleTex;
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", _softParticleTex);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
        return mat;
    }

    /// <summary>
    /// Bright sunlit Los Santos / Vice City coastal asphalt with realistic stone aggregate,
    /// double-yellow center divider, and crisp white lane stripes.
    /// </summary>
    public static Texture2D CreateSunlitAsphaltTexture(int size = 512)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.anisoLevel = 8;

        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size;
                float v = (float)y / size;

                float fineGrain = Mathf.PerlinNoise(u * 90f, v * 90f) * 0.06f;
                float wear = Mathf.PerlinNoise(u * 8f + 2.1f, v * 8f + 5.7f) * 0.05f;
                float baseVal = 0.25f + fineGrain + wear;

                Color c = new Color(baseVal, baseVal * 1.01f, baseVal * 1.03f, 0.34f);

                bool centerYellow = (Mathf.Abs(u - 0.486f) < 0.008f || Mathf.Abs(u - 0.514f) < 0.008f);
                bool laneDash = (Mathf.Abs(u - 0.25f) < 0.007f || Mathf.Abs(u - 0.75f) < 0.007f) && ((v * 5f) % 1f < 0.46f);
                bool edgeLine = (u < 0.022f || u > 0.978f);

                if (centerYellow) c = new Color(0.95f, 0.76f, 0.18f, 0.45f);
                else if (laneDash || edgeLine) c = new Color(0.94f, 0.95f, 0.96f, 0.42f);

                pixels[y * size + x] = c;
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(true);
        return tex;
    }

    /// <summary>
    /// Modern sunlit GTA 5 / GTA 6 architectural facade texture (reflective curtain-wall glass OR Miami stucco & balconies).
    /// </summary>
    public static Texture2D CreateModernBuildingTexture(Color wallTint, Color glassTint, bool isGlassTower, int size = 512)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.anisoLevel = 8;

        Color32[] pixels = new Color32[size * size];
        int cols = isGlassTower ? 12 : 8;
        int rows = isGlassTower ? 22 : 12;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size;
                float v = (float)y / size;
                float cellU = (u * cols) % 1f;
                float cellV = (v * rows) % 1f;
                int ci = Mathf.FloorToInt(u * cols);
                int ri = Mathf.FloorToInt(v * rows);

                float stuccoNoise = (Mathf.PerlinNoise(u * 40f, v * 40f) - 0.5f) * 0.045f;
                Color c = new Color(
                    Mathf.Clamp01(wallTint.r + stuccoNoise),
                    Mathf.Clamp01(wallTint.g + stuccoNoise),
                    Mathf.Clamp01(wallTint.b + stuccoNoise),
                    isGlassTower ? 0.65f : 0.22f);

                float marginU = isGlassTower ? 0.08f : 0.16f;
                float marginV = isGlassTower ? 0.16f : 0.24f;

                if (cellU > marginU && cellU < (1f - marginU) && cellV > marginV && cellV < (1f - marginV))
                {
                    // Sky reflection gradient on daytime glass panes
                    float paneGrad = Mathf.Lerp(0.76f, 1.15f, cellV);
                    float variation = Mathf.PerlinNoise(ci * 1.7f + 0.3f, ri * 2.3f + 0.9f) * 0.18f;
                    c = new Color(
                        Mathf.Clamp01(glassTint.r * paneGrad + variation * 0.5f),
                        Mathf.Clamp01(glassTint.g * paneGrad + variation * 0.6f),
                        Mathf.Clamp01(glassTint.b * paneGrad + variation * 0.7f),
                        0.92f);
                }
                else if (!isGlassTower && cellV < 0.14f)
                {
                    // Architectural balcony slab line
                    c = Color.Lerp(wallTint, Color.white, 0.35f);
                }

                pixels[y * size + x] = c;
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(true);
        return tex;
    }

    public static Texture2D CreateSidewalkConcreteTexture(int size = 256)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.anisoLevel = 4;

        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size;
                float v = (float)y / size;
                float grain = Mathf.PerlinNoise(u * 42f, v * 42f) * 0.05f;
                bool seam = ((u * 4f) % 1f < 0.03f) || ((v * 4f) % 1f < 0.03f);
                float val = seam ? 0.52f : (0.76f + grain);
                pixels[y * size + x] = new Color(val, val * 0.98f, val * 0.94f, 0.25f);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(true);
        return tex;
    }

    /// <summary>
    /// Smoothly rounded-corner architectural skyscraper / Art Deco hotel / curb mesh (NO sharp Minecraft cube edges!).
    /// </summary>
    public static Mesh BuildRoundedArchitecturalMesh(float width, float height, float depth, float cornerRadius, float topTaper = 1f, int cornerSegments = 6)
    {
        float rx = Mathf.Min(cornerRadius, width * 0.45f);
        float rz = Mathf.Min(cornerRadius, depth * 0.45f);
        float hw = width * 0.5f - rx;
        float hd = depth * 0.5f - rz;

        // Build smooth rounded-rectangle 2D perimeter
        List<Vector2> ring = new List<Vector2>();
        Vector2[] centers =
        {
            new Vector2( hw,  hd),
            new Vector2(-hw,  hd),
            new Vector2(-hw, -hd),
            new Vector2( hw, -hd)
        };
        float[] startAngles = { 0f, Mathf.PI * 0.5f, Mathf.PI, Mathf.PI * 1.5f };

        for (int c = 0; c < 4; c++)
        {
            for (int s = 0; s <= cornerSegments; s++)
            {
                float ang = startAngles[c] + ((float)s / cornerSegments) * (Mathf.PI * 0.5f);
                ring.Add(new Vector2(centers[c].x + Mathf.Cos(ang) * rx, centers[c].y + Mathf.Sin(ang) * rz));
            }
        }

        int n = ring.Count;
        List<Vector3> verts = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> tris = new List<int>();

        // 4 vertical rings for smooth bottom-to-top chamfer & setback
        float[] yFracs = { 0f, 0.04f, 0.96f, 1f };
        float[] sFracs = { 1.0f, 1.0f, topTaper, topTaper * 0.96f };
        float perimeter = (width + depth) * 2f;

        for (int r = 0; r < yFracs.Length; r++)
        {
            float y = yFracs[r] * height;
            float sc = sFracs[r];
            float distAcc = 0f;
            for (int i = 0; i <= n; i++)
            {
                Vector2 pt = ring[i % n];
                if (i > 0) distAcc += Vector2.Distance(ring[(i - 1) % n], pt);
                verts.Add(new Vector3(pt.x * sc, y, pt.y * sc));
                uvs.Add(new Vector2((distAcc / Mathf.Max(1f, perimeter)) * 4f, (y / 14f)));
            }
        }

        int stride = n + 1;
        for (int r = 0; r < yFracs.Length - 1; r++)
        {
            int rowA = r * stride;
            int rowB = (r + 1) * stride;
            for (int i = 0; i < n; i++)
            {
                tris.Add(rowA + i);
                tris.Add(rowB + i);
                tris.Add(rowB + i + 1);

                tris.Add(rowA + i);
                tris.Add(rowB + i + 1);
                tris.Add(rowA + i + 1);
            }
        }

        // Smooth roof cap
        int roofCenter = verts.Count;
        verts.Add(new Vector3(0f, height, 0f));
        uvs.Add(new Vector2(0.5f, 0.5f));
        int topRow = (yFracs.Length - 1) * stride;
        for (int i = 0; i < n; i++)
        {
            tris.Add(roofCenter);
            tris.Add(topRow + i + 1);
            tris.Add(topRow + i);
        }

        Mesh mesh = new Mesh { name = "RoundedArchitectureMesh" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// Smooth curved California / Vice City palm tree trunk mesh (gently arching tapered spline).
    /// </summary>
    public static Mesh BuildCurvedPalmTrunkMesh(float height, float leanAmount, int rings = 12, int segments = 10)
    {
        List<Vector3> verts = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> tris = new List<int>();

        for (int r = 0; r <= rings; r++)
        {
            float t = (float)r / rings;
            float y = t * height;
            float curveX = Mathf.Sin(t * Mathf.PI * 0.55f) * leanAmount;
            float rad = Mathf.Lerp(0.36f, 0.16f, t) * (1f + 0.06f * Mathf.Sin(t * 42f));

            for (int s = 0; s <= segments; s++)
            {
                float ang = ((float)s / segments) * Mathf.PI * 2f;
                verts.Add(new Vector3(curveX + Mathf.Cos(ang) * rad, y, Mathf.Sin(ang) * rad));
                uvs.Add(new Vector2((float)s / segments, t * 6f));
            }
        }

        int stride = segments + 1;
        for (int r = 0; r < rings; r++)
        {
            for (int s = 0; s < segments; s++)
            {
                int i0 = r * stride + s;
                int i1 = i0 + 1;
                int i2 = (r + 1) * stride + s;
                int i3 = i2 + 1;
                tris.Add(i0); tris.Add(i2); tris.Add(i3);
                tris.Add(i0); tris.Add(i3); tris.Add(i1);
            }
        }

        Mesh mesh = new Mesh { name = "CurvedPalmTrunk" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// Graceful arching palm canopy (9 double-sided curved palm fronds radiating organically from crown).
    /// </summary>
    public static Mesh BuildPalmCanopyMesh(int frondCount = 9, float frondLength = 3.4f)
    {
        List<Vector3> verts = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> tris = new List<int>();

        const int segs = 7;
        for (int f = 0; f < frondCount; f++)
        {
            float yaw = ((float)f / frondCount) * Mathf.PI * 2f + (f % 2) * 0.15f;
            float pitchLift = (f % 2 == 0) ? 0.55f : 0.25f;
            Quaternion rot = Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f);

            int baseIdx = verts.Count;
            for (int s = 0; s <= segs; s++)
            {
                float t = (float)s / segs;
                float z = t * frondLength;
                float y = Mathf.Sin(t * Mathf.PI * 0.72f) * (0.95f + pitchLift) - (t * t * 1.45f);
                float halfW = Mathf.Sin(t * Mathf.PI) * 0.58f;
                float droop = halfW * 0.28f;

                Vector3 left = rot * new Vector3(-halfW, y - droop, z);
                Vector3 mid = rot * new Vector3(0f, y, z);
                Vector3 right = rot * new Vector3(halfW, y - droop, z);

                verts.Add(left); uvs.Add(new Vector2(0f, t));
                verts.Add(mid); uvs.Add(new Vector2(0.5f, t));
                verts.Add(right); uvs.Add(new Vector2(1f, t));
            }

            for (int s = 0; s < segs; s++)
            {
                int r0 = baseIdx + s * 3;
                int r1 = r0 + 3;
                // Top & bottom double-sided triangles so fronds look full from below and above
                tris.Add(r0); tris.Add(r1); tris.Add(r1 + 1);
                tris.Add(r0); tris.Add(r1 + 1); tris.Add(r0 + 1);
                tris.Add(r0 + 1); tris.Add(r1 + 1); tris.Add(r1 + 2);
                tris.Add(r0 + 1); tris.Add(r1 + 2); tris.Add(r0 + 2);

                tris.Add(r0); tris.Add(r1 + 1); tris.Add(r1);
                tris.Add(r0); tris.Add(r0 + 1); tris.Add(r1 + 1);
                tris.Add(r0 + 1); tris.Add(r1 + 2); tris.Add(r1 + 1);
                tris.Add(r0 + 1); tris.Add(r0 + 2); tris.Add(r1 + 2);
            }
        }

        Mesh mesh = new Mesh { name = "OrganicPalmCanopy" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// Smooth daytime California / Vice City sky dome with vertex-colored gradient texture (deep azure zenith -> golden coastal horizon).
    /// </summary>
    public static GameObject CreateDaylightSkyDome(Transform followParent)
    {
        GameObject dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        dome.name = "CoastalDaylightSkyDome";
        Object.Destroy(dome.GetComponent<Collider>());
        dome.layer = 1; // TransparentFX (excluded from MinimapCamera and Physics!)
        dome.transform.position = followParent != null ? followParent.position : Vector3.zero;
        dome.transform.rotation = Quaternion.identity;
        dome.transform.localScale = new Vector3(-360f, 360f, 360f); // Inverted sphere rendered from inside
        SkyDomeFollower follower = dome.AddComponent<SkyDomeFollower>();
        follower.Target = followParent;

        Texture2D skyTex = new Texture2D(16, 256, TextureFormat.RGBA32, false);
        skyTex.wrapMode = TextureWrapMode.Clamp;
        Color32[] px = new Color32[16 * 256];
        for (int y = 0; y < 256; y++)
        {
            float v = (float)y / 255f;
            Color c;
            if (v < 0.5f)
            {
                c = new Color(0.88f, 0.92f, 0.96f);
            }
            else if (v < 0.62f)
            {
                float t = (v - 0.5f) / 0.12f;
                c = Color.Lerp(new Color(0.98f, 0.92f, 0.82f), new Color(0.56f, 0.80f, 0.98f), t);
            }
            else
            {
                float t = (v - 0.62f) / 0.38f;
                c = Color.Lerp(new Color(0.56f, 0.80f, 0.98f), new Color(0.14f, 0.44f, 0.86f), Mathf.Pow(t, 0.85f));
            }
            for (int x = 0; x < 16; x++) px[y * 16 + x] = c;
        }
        skyTex.SetPixels32(px);
        skyTex.Apply();

        Material skyMat = CreateUnlitEmissiveMaterial(Color.white);
        skyMat.mainTexture = skyTex;
        if (skyMat.HasProperty("_BaseMap")) skyMat.SetTexture("_BaseMap", skyTex);
        dome.GetComponent<Renderer>().sharedMaterial = skyMat;
        dome.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        dome.GetComponent<Renderer>().receiveShadows = false;
        return dome;
    }

    public static Mesh BuildSculptedVehicleBodyMesh(float length, float width, float height, bool isHeavyTruck)
    {
        float[][] stations = isHeavyTruck
            ? new float[][]
            {
                new[] { -0.50f, 0.36f, 1.55f, 0.44f, 0.49f },
                new[] { -0.42f, 0.32f, 1.62f, 0.46f, 0.50f },
                new[] {  0.14f, 0.32f, 1.64f, 0.46f, 0.50f },
                new[] {  0.26f, 0.34f, 1.18f, 0.44f, 0.50f },
                new[] {  0.44f, 0.36f, 1.08f, 0.43f, 0.48f },
                new[] {  0.50f, 0.40f, 0.92f, 0.40f, 0.45f }
            }
            : new float[][]
            {
                new[] { -0.50f, 0.36f, 0.78f, 0.38f, 0.46f },
                new[] { -0.44f, 0.28f, 0.94f, 0.41f, 0.50f },
                new[] { -0.22f, 0.25f, 1.24f, 0.35f, 0.50f },
                new[] { -0.02f, 0.25f, 1.28f, 0.34f, 0.50f },
                new[] {  0.16f, 0.26f, 0.92f, 0.40f, 0.49f },
                new[] {  0.40f, 0.27f, 0.78f, 0.40f, 0.48f },
                new[] {  0.50f, 0.32f, 0.56f, 0.34f, 0.43f }
            };

        const int ringPts = 12;
        List<Vector3> verts = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> tris = new List<int>();

        for (int s = 0; s < stations.Length; s++)
        {
            float z = stations[s][0] * length;
            float yBot = stations[s][1] * height;
            float yTop = stations[s][2] * height;
            float yMid = Mathf.Lerp(yBot, yTop, 0.48f);
            float yShoulder = Mathf.Lerp(yBot, yTop, 0.74f);
            float hwTop = stations[s][3] * width;
            float hwMid = stations[s][4] * width;
            float hwBot = hwMid * 0.90f;

            Vector3[] ring = new Vector3[ringPts]
            {
                new Vector3(0f, yBot, z),
                new Vector3(hwBot, yBot + 0.04f, z),
                new Vector3(hwMid, yMid, z),
                new Vector3(hwMid * 0.96f, yShoulder, z),
                new Vector3(hwTop, yTop - 0.04f, z),
                new Vector3(hwTop * 0.55f, yTop, z),
                new Vector3(0f, yTop + 0.015f, z),
                new Vector3(-hwTop * 0.55f, yTop, z),
                new Vector3(-hwTop, yTop - 0.04f, z),
                new Vector3(-hwMid * 0.96f, yShoulder, z),
                new Vector3(-hwMid, yMid, z),
                new Vector3(-hwBot, yBot + 0.04f, z)
            };

            float vCoord = (float)s / (stations.Length - 1);
            for (int r = 0; r < ringPts; r++)
            {
                verts.Add(ring[r]);
                uvs.Add(new Vector2((float)r / ringPts, vCoord));
            }
        }

        for (int s = 0; s < stations.Length - 1; s++)
        {
            int rowA = s * ringPts;
            int rowB = (s + 1) * ringPts;
            for (int r = 0; r < ringPts; r++)
            {
                int rn = (r + 1) % ringPts;
                tris.Add(rowA + r); tris.Add(rowB + r); tris.Add(rowB + rn);
                tris.Add(rowA + r); tris.Add(rowB + rn); tris.Add(rowA + rn);
            }
        }

        int rearCenterIdx = verts.Count;
        verts.Add(new Vector3(0f, (stations[0][1] + stations[0][2]) * 0.5f * height, stations[0][0] * length));
        uvs.Add(new Vector2(0.5f, 0f));
        for (int r = 0; r < ringPts; r++)
        {
            int rn = (r + 1) % ringPts;
            tris.Add(rearCenterIdx); tris.Add(rn); tris.Add(r);
        }

        int frontStart = (stations.Length - 1) * ringPts;
        int frontCenterIdx = verts.Count;
        verts.Add(new Vector3(0f, (stations[^1][1] + stations[^1][2]) * 0.5f * height, stations[^1][0] * length));
        uvs.Add(new Vector2(0.5f, 1f));
        for (int r = 0; r < ringPts; r++)
        {
            int rn = (r + 1) % ringPts;
            tris.Add(frontCenterIdx); tris.Add(frontStart + r); tris.Add(frontStart + rn);
        }

        Mesh mesh = new Mesh { name = "SculptedVehicleChassis" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    public static Mesh BuildSculptedWheelMesh(float radius, float width, int radialSegments = 24)
    {
        float hw = width * 0.5f;
        float rInner = radius * 0.62f;
        float rShoulder = radius * 0.94f;

        Vector2[] profile = new Vector2[]
        {
            new Vector2(-hw * 0.72f, 0.04f),
            new Vector2(-hw * 0.85f, rInner),
            new Vector2(-hw,         rShoulder),
            new Vector2(-hw * 0.78f, radius),
            new Vector2( hw * 0.78f, radius),
            new Vector2( hw,         rShoulder),
            new Vector2( hw * 0.85f, rInner),
            new Vector2( hw * 0.72f, 0.04f)
        };

        int pCount = profile.Length;
        List<Vector3> verts = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> tris = new List<int>();

        for (int s = 0; s <= radialSegments; s++)
        {
            float ang = ((float)s / radialSegments) * Mathf.PI * 2f;
            float cos = Mathf.Cos(ang);
            float sin = Mathf.Sin(ang);
            for (int p = 0; p < pCount; p++)
            {
                verts.Add(new Vector3(profile[p].x, cos * profile[p].y, sin * profile[p].y));
                uvs.Add(new Vector2((float)s / radialSegments, (float)p / (pCount - 1)));
            }
        }

        for (int s = 0; s < radialSegments; s++)
        {
            int a = s * pCount;
            int b = (s + 1) * pCount;
            for (int p = 0; p < pCount - 1; p++)
            {
                tris.Add(a + p); tris.Add(a + p + 1); tris.Add(b + p + 1);
                tris.Add(a + p); tris.Add(b + p + 1); tris.Add(b + p);
            }
        }

        Mesh mesh = new Mesh { name = "SculptedWheel" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    public static Mesh BuildTaperedLimbMesh(float length, float topRadius, float bottomRadius, int segments = 16, int rings = 8)
    {
        List<Vector3> verts = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> tris = new List<int>();

        for (int r = 0; r <= rings; r++)
        {
            float t = (float)r / rings;
            float y = Mathf.Lerp(0f, -length, t);
            float endCap = Mathf.Sin(t * Mathf.PI);
            float rad = Mathf.Lerp(topRadius, bottomRadius, t) * Mathf.Lerp(0.55f, 1f, Mathf.Pow(endCap, 0.35f));

            for (int s = 0; s <= segments; s++)
            {
                float ang = ((float)s / segments) * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(ang) * rad, y, Mathf.Sin(ang) * rad));
                uvs.Add(new Vector2((float)s / segments, t));
            }
        }

        int stride = segments + 1;
        for (int r = 0; r < rings; r++)
        {
            for (int s = 0; s < segments; s++)
            {
                int i0 = r * stride + s;
                int i1 = i0 + 1;
                int i2 = (r + 1) * stride + s;
                int i3 = i2 + 1;
                tris.Add(i0); tris.Add(i2); tris.Add(i3);
                tris.Add(i0); tris.Add(i3); tris.Add(i1);
            }
        }

        Mesh mesh = new Mesh { name = "TaperedLimb" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    public static Sprite CreateCircleSprite(int resolution = 128)
    {
        Texture2D tex = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
        float center = resolution * 0.5f;
        float radius = center - 2f;
        Color32[] pixels = new Color32[resolution * resolution];

        for (int y = 0; y < resolution; y++)
        {
            for (int x = 0; x < resolution; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01((radius - dist) * 0.85f);
                pixels[y * resolution + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, resolution, resolution), new Vector2(0.5f, 0.5f));
    }

    public static Sprite CreateTriangleSprite(int resolution = 64)
    {
        Texture2D tex = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[resolution * resolution];

        for (int y = 0; y < resolution; y++)
        {
            float ny = (float)y / resolution;
            float halfW = (1f - ny) * 0.44f;
            for (int x = 0; x < resolution; x++)
            {
                float nx = ((float)x / resolution) - 0.5f;
                bool inside = ny > 0.1f && ny < 0.94f && Mathf.Abs(nx) <= halfW && !(ny < 0.28f && Mathf.Abs(nx) < 0.14f);
                pixels[y * resolution + x] = inside ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, resolution, resolution), new Vector2(0.5f, 0.5f));
    }
}
