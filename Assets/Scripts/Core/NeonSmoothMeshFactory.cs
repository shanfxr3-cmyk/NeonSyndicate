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

    public static Texture2D CreateWetAsphaltTexture(int size = 512)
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

                float grain = Mathf.PerlinNoise(u * 48f, v * 48f) * 0.08f;
                float puddle = Mathf.PerlinNoise(u * 5.5f + 1.3f, v * 5.5f + 7.1f);
                float wetFactor = Mathf.SmoothStep(0.46f, 0.72f, puddle);

                float baseVal = Mathf.Lerp(0.11f, 0.055f, wetFactor) + grain;

                // Crisp double-yellow center line and dashed white lane dividers
                Color c = new Color(baseVal, baseVal * 1.04f, baseVal * 1.12f, Mathf.Lerp(0.45f, 0.96f, wetFactor));
                bool centerYellow = (Mathf.Abs(u - 0.485f) < 0.008f || Mathf.Abs(u - 0.515f) < 0.008f);
                bool laneDash = (Mathf.Abs(u - 0.25f) < 0.007f || Mathf.Abs(u - 0.75f) < 0.007f) && ((v * 6f) % 1f < 0.48f);
                bool edgeLine = (u < 0.025f || u > 0.975f);

                if (centerYellow) c = new Color(0.86f, 0.65f, 0.14f, 0.78f);
                else if (laneDash || edgeLine) c = new Color(0.82f, 0.86f, 0.92f, 0.75f);

                pixels[y * size + x] = c;
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(true);
        return tex;
    }

    public static Texture2D CreateBuildingFacadeTexture(Color accentNeon, int size = 512)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.anisoLevel = 4;

        Color32[] pixels = new Color32[size * size];
        int cols = 8;
        int rows = 16;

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

                float concrete = 0.08f + Mathf.PerlinNoise(u * 20f, v * 20f) * 0.045f;
                Color c = new Color(concrete, concrete * 1.05f, concrete * 1.15f, 0.35f);

                if (cellU > 0.16f && cellU < 0.84f && cellV > 0.22f && cellV < 0.78f)
                {
                    float seed = Mathf.Sin(ci * 12.9898f + ri * 78.233f) * 43758.5453f;
                    float frac = seed - Mathf.Floor(seed);
                    if (frac > 0.52f)
                    {
                        c = Color.Lerp(new Color(0.95f, 0.82f, 0.62f, 0.92f), accentNeon, frac > 0.82f ? 0.85f : 0.2f);
                    }
                    else
                    {
                        c = new Color(0.04f, 0.06f, 0.11f, 0.94f);
                    }
                }
                pixels[y * size + x] = c;
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(true);
        return tex;
    }

    /// <summary>
    /// Builds a smooth, contoured lofted sports/interceptor car body mesh (curved hood, sloped windshield, fastback roof, tapered fenders).
    /// </summary>
    public static Mesh BuildSculptedVehicleBodyMesh(float length, float width, float height, bool isHeavyTruck)
    {
        // Longitudinal station profile (zNorm, lowerY, upperY, halfWidthTop, halfWidthMid)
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
                new[] { -0.50f, 0.36f, 0.78f, 0.38f, 0.46f }, // Rear diffuser / tail
                new[] { -0.44f, 0.28f, 0.94f, 0.41f, 0.50f }, // Rear deck
                new[] { -0.22f, 0.25f, 1.24f, 0.35f, 0.50f }, // Fastback slope
                new[] { -0.02f, 0.25f, 1.28f, 0.34f, 0.50f }, // Roof crown
                new[] {  0.16f, 0.26f, 0.92f, 0.40f, 0.49f }, // Base of windshield
                new[] {  0.40f, 0.27f, 0.78f, 0.40f, 0.48f }, // Sculpted hood
                new[] {  0.50f, 0.32f, 0.56f, 0.34f, 0.43f }  // Aerodynamic nose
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

        // Stitch rings smoothly
        for (int s = 0; s < stations.Length - 1; s++)
        {
            int rowA = s * ringPts;
            int rowB = (s + 1) * ringPts;
            for (int r = 0; r < ringPts; r++)
            {
                int rn = (r + 1) % ringPts;
                tris.Add(rowA + r);
                tris.Add(rowB + r);
                tris.Add(rowB + rn);

                tris.Add(rowA + r);
                tris.Add(rowB + rn);
                tris.Add(rowA + rn);
            }
        }

        // Cap rear & front centers
        int rearCenterIdx = verts.Count;
        verts.Add(new Vector3(0f, (stations[0][1] + stations[0][2]) * 0.5f * height, stations[0][0] * length));
        uvs.Add(new Vector2(0.5f, 0f));
        for (int r = 0; r < ringPts; r++)
        {
            int rn = (r + 1) % ringPts;
            tris.Add(rearCenterIdx);
            tris.Add(rn);
            tris.Add(r);
        }

        int frontStart = (stations.Length - 1) * ringPts;
        int frontCenterIdx = verts.Count;
        verts.Add(new Vector3(0f, (stations[^1][1] + stations[^1][2]) * 0.5f * height, stations[^1][0] * length));
        uvs.Add(new Vector2(0.5f, 1f));
        for (int r = 0; r < ringPts; r++)
        {
            int rn = (r + 1) % ringPts;
            tris.Add(frontCenterIdx);
            tris.Add(frontStart + r);
            tris.Add(frontStart + rn);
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

    /// <summary>
    /// Builds a smooth, rounded radial tire + recessed alloy rim mesh oriented along the X axle.
    /// </summary>
    public static Mesh BuildSculptedWheelMesh(float radius, float width, int radialSegments = 24)
    {
        float hw = width * 0.5f;
        float rInner = radius * 0.62f;
        float rShoulder = radius * 0.94f;

        // Profile cross-section (xOffset, radialRadius)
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
                tris.Add(a + p);
                tris.Add(a + p + 1);
                tris.Add(b + p + 1);

                tris.Add(a + p);
                tris.Add(b + p + 1);
                tris.Add(b + p);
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

    /// <summary>
    /// Builds a smooth, tapered anatomical capsule/limb mesh for non-blocky articulated fallback characters.
    /// </summary>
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

                tris.Add(i0);
                tris.Add(i2);
                tris.Add(i3);

                tris.Add(i0);
                tris.Add(i3);
                tris.Add(i1);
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
