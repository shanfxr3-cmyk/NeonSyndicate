using UnityEngine;

public static class NeonHudSpriteFactory
{
    private static Sprite _roundedCard;
    private static Sprite _pillBar;
    private static Sprite _radarBezel;
    private static Sprite _starSprite;
    private static Sprite _circleOutline;
    private static Sprite _joystickRing;
    private static Sprite _arcStrip;

    public static Sprite GetRoundedCardSprite()
    {
        if (_roundedCard != null) return _roundedCard;
        const int sz = 128;
        const float r = 24f;
        const float border = 2.4f;
        Texture2D tex = CreateTex(sz, sz);
        Color32[] px = new Color32[sz * sz];

        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float d = SdRoundedBox(new Vector2(x + 0.5f - sz * 0.5f, y + 0.5f - sz * 0.5f), new Vector2(sz * 0.5f - 2f, sz * 0.5f - 2f), r);
                float alpha = SmoothStep(1.2f, -1.2f, d);
                float rim = SmoothStep(border + 1.2f, border - 0.8f, Mathf.Abs(d + border * 0.5f));
                float grad = Mathf.Lerp(0.88f, 1.0f, (float)y / sz);
                float lum = Mathf.Clamp01(grad + rim * 0.25f);
                px[y * sz + x] = new Color(lum, lum, lum, alpha);
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        _roundedCard = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(30, 30, 30, 30));
        return _roundedCard;
    }

    public static Sprite GetPillSprite()
    {
        if (_pillBar != null) return _pillBar;
        const int sz = 64;
        Texture2D tex = CreateTex(sz, sz);
        Color32[] px = new Color32[sz * sz];
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float d = SdRoundedBox(new Vector2(x + 0.5f - sz * 0.5f, y + 0.5f - sz * 0.5f), new Vector2(sz * 0.5f - 2f, sz * 0.5f - 2f), sz * 0.45f);
                float alpha = SmoothStep(1.2f, -1.2f, d);
                px[y * sz + x] = new Color(1f, 1f, 1f, alpha);
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        _pillBar = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(26, 26, 26, 26));
        return _pillBar;
    }

    public static Sprite GetRadarBezelSprite()
    {
        if (_radarBezel != null) return _radarBezel;
        const int sz = 256;
        float c = sz * 0.5f;
        Texture2D tex = CreateTex(sz, sz);
        Color32[] px = new Color32[sz * sz];

        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                Vector2 p = new Vector2(x + 0.5f - c, y + 0.5f - c);
                float dist = p.magnitude;
                float outer = SmoothStep(126.5f, 124.5f, dist);
                float innerHole = SmoothStep(101.5f, 103.5f, dist);
                float ringAlpha = outer * innerHole;

                // Subtle rim highlights
                float outerRim = SmoothStep(2.2f, 0.5f, Mathf.Abs(dist - 125f)) * 0.55f;
                float innerRim = SmoothStep(2.0f, 0.5f, Mathf.Abs(dist - 103f)) * 0.45f;

                // 60 radial compass degree tick marks along inner bezel
                float ang = Mathf.Atan2(p.y, p.x);
                if (ang < 0f) ang += Mathf.PI * 2f;
                float tickStep = (Mathf.PI * 2f) / 60f;
                float frac = Mathf.Abs(((ang % tickStep) / tickStep) - 0.5f) * 2f;
                int tickIdx = Mathf.RoundToInt(ang / tickStep) % 60;
                bool isCardinal = (tickIdx % 15 == 0);
                bool isMajor = (tickIdx % 5 == 0);
                float tickInner = isMajor ? 104.5f : 107f;
                float tickOuter = 112.5f;
                float tickMask = (!isCardinal && dist >= tickInner && dist <= tickOuter) ? SmoothStep(0.76f, 0.92f, frac) : 0f;

                Color col = new Color(0.20f, 0.22f, 0.26f, 0.94f * ringAlpha);
                float bright = outerRim + innerRim + tickMask * 0.48f;
                col.r = Mathf.Clamp01(col.r + bright);
                col.g = Mathf.Clamp01(col.g + bright);
                col.b = Mathf.Clamp01(col.b + bright);
                col.a = Mathf.Clamp01(col.a + (outerRim + innerRim) * outer);
                px[y * sz + x] = col;
            }
        }

        tex.SetPixels32(px);
        tex.Apply();
        _radarBezel = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f));
        return _radarBezel;
    }

    public static Sprite GetFivePointStarSprite()
    {
        if (_starSprite != null) return _starSprite;
        const int sz = 128;
        float c = sz * 0.5f;
        Texture2D tex = CreateTex(sz, sz);
        Color32[] px = new Color32[sz * sz];

        // 5-point star polygon in normalized coordinates
        Vector2[] poly = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float ang = (Mathf.PI * 0.5f) + i * (Mathf.PI / 5f);
            float r = (i % 2 == 0) ? 56f : 23f;
            poly[i] = new Vector2(Mathf.Cos(ang) * r, Mathf.Sin(ang) * r);
        }

        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                Vector2 p = new Vector2(x + 0.5f - c, y + 0.5f - c);
                float d = SdPolygon(p, poly);
                float alpha = SmoothStep(1.4f, -1.4f, d);
                px[y * sz + x] = new Color(1f, 1f, 1f, alpha);
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        _starSprite = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f));
        return _starSprite;
    }

    public static Sprite GetGlassCircleButtonSprite()
    {
        if (_circleOutline != null) return _circleOutline;
        const int sz = 128;
        float c = sz * 0.5f;
        Texture2D tex = CreateTex(sz, sz);
        Color32[] px = new Color32[sz * sz];

        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                Vector2 p = new Vector2(x + 0.5f - c, y + 0.5f - c);
                float dist = p.magnitude;
                float fill = SmoothStep(61.5f, 59.5f, dist);
                float rim = SmoothStep(2.6f, 0.7f, Mathf.Abs(dist - 59.2f));
                float sheen = Mathf.Clamp01(((y / (float)sz) - 0.35f) * 0.35f);
                float lum = Mathf.Clamp01(0.86f + sheen + rim * 0.35f);
                float alpha = Mathf.Clamp01(fill * 0.85f + rim * 0.95f * fill);
                px[y * sz + x] = new Color(lum, lum, lum, alpha);
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        _circleOutline = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f));
        return _circleOutline;
    }

    public static Sprite GetJoystickRingSprite()
    {
        if (_joystickRing != null) return _joystickRing;
        const int sz = 256;
        float c = sz * 0.5f;
        Texture2D tex = CreateTex(sz, sz);
        Color32[] px = new Color32[sz * sz];

        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                Vector2 p = new Vector2(x + 0.5f - c, y + 0.5f - c);
                float dist = p.magnitude;
                float body = SmoothStep(124f, 121f, dist) * 0.24f;
                float outerRim = SmoothStep(2.8f, 0.8f, Mathf.Abs(dist - 121f)) * 0.65f;
                float innerRing = SmoothStep(2.4f, 0.8f, Mathf.Abs(dist - 58f)) * 0.42f;

                // Crisp N / S / E / W directional chevrons
                float chev = 0f;
                chev = Mathf.Max(chev, ChevronAlpha(p - new Vector2(0f, 92f), 0f, 15f));
                chev = Mathf.Max(chev, ChevronAlpha(p - new Vector2(0f, -92f), Mathf.PI, 15f));
                chev = Mathf.Max(chev, ChevronAlpha(p - new Vector2(92f, 0f), Mathf.PI * 0.5f, 15f));
                chev = Mathf.Max(chev, ChevronAlpha(p - new Vector2(-92f, 0f), -Mathf.PI * 0.5f, 15f));

                float a = Mathf.Clamp01(body + outerRim + innerRing + chev * 0.72f);
                px[y * sz + x] = new Color(0.96f, 0.98f, 1f, a);
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        _joystickRing = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f));
        return _joystickRing;
    }

    public static Sprite GetCurvedRpmArcSprite()
    {
        if (_arcStrip != null) return _arcStrip;
        const int w = 256;
        const int h = 48;
        Texture2D tex = CreateTex(w, h);
        Color32[] px = new Color32[w * h];

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                float archY = 10f + Mathf.Sin(u * Mathf.PI) * 24f;
                float d = Mathf.Abs(y - archY);
                float endFade = SmoothStep(0.01f, 0.04f, u) * SmoothStep(0.99f, 0.96f, u);
                float alpha = SmoothStep(5.2f, 3.2f, d) * endFade;
                px[y * w + x] = new Color(1f, 1f, 1f, alpha);
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        _arcStrip = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        return _arcStrip;
    }

    public static Sprite CreateVectorIcon(string iconId)
    {
        const int sz = 128;
        Texture2D tex = CreateTex(sz, sz);
        Color32[] px = new Color32[sz * sz];
        float c = sz * 0.5f;

        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                Vector2 p = new Vector2((x + 0.5f - c) / c, (y + 0.5f - c) / c);
                float a = EvaluateIconSdf(iconId, p);
                px[y * sz + x] = new Color(1f, 1f, 1f, a);
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f));
    }

    private static float EvaluateIconSdf(string id, Vector2 p)
    {
        switch (id)
        {
            case "CarDoor":
            {
                // Sleek car door silhouette with angled front window cutout + door handle
                float lower = SdRoundedBox(p - new Vector2(0f, -0.22f), new Vector2(0.54f, 0.28f), 0.10f);
                float upper = SdRoundedBox(p - new Vector2(0.08f, 0.16f), new Vector2(0.46f, 0.24f), 0.10f);
                float slope = (p.y - (p.x * 1.15f + 0.42f)) * 0.7f;
                float doorShape = Mathf.Min(lower, Mathf.Max(upper, slope));
                float window = SdRoundedBox(p - new Vector2(0.11f, 0.15f), new Vector2(0.30f, 0.14f), 0.05f);
                float handle = SdRoundedBox(p - new Vector2(0.28f, -0.14f), new Vector2(0.11f, 0.035f), 0.02f);
                float d = Mathf.Max(doorShape, -Mathf.Max(window, slope + 0.11f));
                d = Mathf.Max(d, -handle);
                return SmoothStep(0.035f, -0.02f, d);
            }

            case "Sprint":
            {
                // Dynamic running figure silhouette
                float head = (p - new Vector2(0.22f, 0.46f)).magnitude - 0.13f;
                float torso = SdSegment(p, new Vector2(0.14f, 0.26f), new Vector2(-0.08f, -0.08f)) - 0.085f;
                float armF = SdSegment(p, new Vector2(0.08f, 0.22f), new Vector2(0.38f, 0.12f)) - 0.06f;
                float armB = SdSegment(p, new Vector2(0.06f, 0.20f), new Vector2(-0.28f, 0.10f)) - 0.06f;
                float legF = Mathf.Min(SdSegment(p, new Vector2(-0.06f, -0.08f), new Vector2(0.22f, -0.22f)),
                                       SdSegment(p, new Vector2(0.22f, -0.22f), new Vector2(0.12f, -0.54f))) - 0.07f;
                float legB = Mathf.Min(SdSegment(p, new Vector2(-0.08f, -0.08f), new Vector2(-0.34f, -0.34f)),
                                       SdSegment(p, new Vector2(-0.34f, -0.34f), new Vector2(-0.52f, -0.22f))) - 0.07f;
                float d = Mathf.Min(Mathf.Min(head, torso), Mathf.Min(Mathf.Min(armF, armB), Mathf.Min(legF, legB)));
                return SmoothStep(0.03f, -0.02f, d);
            }

            case "Jump":
            {
                // Upward leaping figure silhouette
                float head = (p - new Vector2(0.14f, 0.50f)).magnitude - 0.125f;
                float torso = SdSegment(p, new Vector2(0.08f, 0.30f), new Vector2(-0.05f, -0.05f)) - 0.085f;
                float armUp = SdSegment(p, new Vector2(0.06f, 0.24f), new Vector2(0.34f, 0.50f)) - 0.06f;
                float armBack = SdSegment(p, new Vector2(0.02f, 0.22f), new Vector2(-0.30f, 0.34f)) - 0.06f;
                float legHigh = Mathf.Min(SdSegment(p, new Vector2(-0.04f, -0.05f), new Vector2(0.24f, -0.10f)),
                                          SdSegment(p, new Vector2(0.24f, -0.10f), new Vector2(0.18f, -0.38f))) - 0.07f;
                float legTrail = SdSegment(p, new Vector2(-0.06f, -0.06f), new Vector2(-0.34f, -0.48f)) - 0.07f;
                float d = Mathf.Min(Mathf.Min(head, torso), Mathf.Min(Mathf.Min(armUp, armBack), Mathf.Min(legHigh, legTrail)));
                return SmoothStep(0.03f, -0.02f, d);
            }

            case "Fist":
            {
                // Crisp clenched melee fist + impact sparks
                float palm = SdRoundedBox(p - new Vector2(-0.04f, -0.06f), new Vector2(0.32f, 0.30f), 0.12f);
                float thumb = SdRoundedBox(p - new Vector2(-0.34f, 0.02f), new Vector2(0.12f, 0.20f), 0.08f);
                float d = Mathf.Min(palm, thumb);
                // Knuckle grooves
                float g1 = SdSegment(p, new Vector2(-0.14f, 0.08f), new Vector2(-0.14f, 0.26f)) - 0.025f;
                float g2 = SdSegment(p, new Vector2(0.02f, 0.08f), new Vector2(0.02f, 0.26f)) - 0.025f;
                float g3 = SdSegment(p, new Vector2(0.18f, 0.08f), new Vector2(0.18f, 0.26f)) - 0.025f;
                d = Mathf.Max(d, -Mathf.Min(g1, Mathf.Min(g2, g3)));
                // Impact burst lines on right
                float s1 = SdSegment(p, new Vector2(0.42f, 0.26f), new Vector2(0.62f, 0.42f)) - 0.045f;
                float s2 = SdSegment(p, new Vector2(0.46f, 0.0f), new Vector2(0.68f, 0.0f)) - 0.045f;
                float s3 = SdSegment(p, new Vector2(0.42f, -0.26f), new Vector2(0.62f, -0.42f)) - 0.045f;
                d = Mathf.Min(d, Mathf.Min(s1, Mathf.Min(s2, s3)));
                return SmoothStep(0.03f, -0.02f, d);
            }

            case "GasPedal":
            {
                // Tall grooved accelerator pedal matching 1000003122.png
                float outer = SdRoundedBox(p, new Vector2(0.44f, 0.78f), 0.14f);
                float inner = SdRoundedBox(p, new Vector2(0.34f, 0.68f), 0.09f);
                float frame = Mathf.Max(outer, -inner);
                float g1 = SdSegment(p, new Vector2(-0.18f, -0.52f), new Vector2(-0.18f, 0.52f)) - 0.042f;
                float g2 = SdSegment(p, new Vector2(0.0f, -0.52f), new Vector2(0.0f, 0.52f)) - 0.042f;
                float g3 = SdSegment(p, new Vector2(0.18f, -0.52f), new Vector2(0.18f, 0.52f)) - 0.042f;
                float d = Mathf.Min(frame, Mathf.Min(g1, Mathf.Min(g2, g3)));
                return SmoothStep(0.03f, -0.02f, d);
            }

            case "BrakePedal":
            {
                // Wide grooved brake pedal matching 1000003122.png
                float outer = SdRoundedBox(p, new Vector2(0.66f, 0.46f), 0.14f);
                float inner = SdRoundedBox(p, new Vector2(0.56f, 0.36f), 0.09f);
                float frame = Mathf.Max(outer, -inner);
                float grooves = 10f;
                for (int i = -2; i <= 2; i++)
                {
                    float gx = i * 0.19f;
                    grooves = Mathf.Min(grooves, SdSegment(p, new Vector2(gx - 0.04f, -0.22f), new Vector2(gx + 0.04f, 0.22f)) - 0.038f);
                }
                return SmoothStep(0.03f, -0.02f, Mathf.Min(frame, grooves));
            }

            case "SteerLeft":
                return ChevronAlpha(p * 64f, -Mathf.PI * 0.5f, 34f);

            case "SteerRight":
                return ChevronAlpha(p * 64f, Mathf.PI * 0.5f, 34f);

            case "Drift":
            {
                // Steering wheel / drift wheel with curved skid arc
                float outerRing = Mathf.Abs(p.magnitude - 0.46f) - 0.08f;
                float hub = p.magnitude - 0.14f;
                float sp1 = SdSegment(p, new Vector2(-0.42f, 0.04f), new Vector2(0.42f, 0.04f)) - 0.055f;
                float sp2 = SdSegment(p, new Vector2(0f, 0f), new Vector2(0f, -0.44f)) - 0.055f;
                float d = Mathf.Min(Mathf.Min(outerRing, hub), Mathf.Min(sp1, sp2));
                return SmoothStep(0.03f, -0.02f, d);
            }

            case "Nitro":
            {
                // Tilted NOS bottle + flame tip
                Vector2 q = Rotate(p, -0.55f);
                float tank = SdRoundedBox(q - new Vector2(0f, -0.08f), new Vector2(0.24f, 0.42f), 0.14f);
                float neck = SdRoundedBox(q - new Vector2(0f, 0.42f), new Vector2(0.08f, 0.12f), 0.03f);
                float valve = SdRoundedBox(q - new Vector2(0f, 0.55f), new Vector2(0.16f, 0.04f), 0.02f);
                float d = Mathf.Min(tank, Mathf.Min(neck, valve));
                // Lightning cut inside bottle
                float bolt = SdSegment(q, new Vector2(-0.05f, 0.12f), new Vector2(0.06f, -0.18f)) - 0.045f;
                d = Mathf.Max(d, -bolt);
                return SmoothStep(0.03f, -0.02f, d);
            }

            case "Siren":
            {
                // Emergency roof beacon + light rays
                float dome = Mathf.Max((p - new Vector2(0f, -0.12f)).magnitude - 0.34f, -(p.y + 0.16f));
                float baseBar = SdRoundedBox(p - new Vector2(0f, -0.26f), new Vector2(0.46f, 0.09f), 0.04f);
                float r1 = SdSegment(p, new Vector2(0f, 0.36f), new Vector2(0f, 0.62f)) - 0.045f;
                float r2 = SdSegment(p, new Vector2(-0.34f, 0.24f), new Vector2(-0.56f, 0.44f)) - 0.045f;
                float r3 = SdSegment(p, new Vector2(0.34f, 0.24f), new Vector2(0.56f, 0.44f)) - 0.045f;
                float d = Mathf.Min(Mathf.Min(dome, baseBar), Mathf.Min(r1, Mathf.Min(r2, r3)));
                return SmoothStep(0.03f, -0.02f, d);
            }

            case "Headlight":
            {
                // Headlight dome + 3 forward light beams
                float lamp = Mathf.Max((p - new Vector2(0.14f, 0f)).magnitude - 0.38f, -(p.x - 0.08f));
                float b1 = SdSegment(p, new Vector2(-0.08f, 0.22f), new Vector2(-0.58f, 0.34f)) - 0.045f;
                float b2 = SdSegment(p, new Vector2(-0.08f, 0.0f), new Vector2(-0.62f, 0.0f)) - 0.045f;
                float b3 = SdSegment(p, new Vector2(-0.08f, -0.22f), new Vector2(-0.58f, -0.34f)) - 0.045f;
                return SmoothStep(0.03f, -0.02f, Mathf.Min(lamp, Mathf.Min(b1, Mathf.Min(b2, b3))));
            }

            case "Camera":
            {
                float body = SdRoundedBox(p - new Vector2(0f, -0.06f), new Vector2(0.54f, 0.36f), 0.10f);
                float top = SdRoundedBox(p - new Vector2(0f, 0.32f), new Vector2(0.22f, 0.10f), 0.04f);
                float lensHole = (p - new Vector2(0f, -0.06f)).magnitude - 0.19f;
                float lensDot = (p - new Vector2(0f, -0.06f)).magnitude - 0.08f;
                float d = Mathf.Min(Mathf.Max(Mathf.Min(body, top), -lensHole), lensDot);
                return SmoothStep(0.03f, -0.02f, d);
            }

            case "Expand":
            {
                float diag = SdSegment(p, new Vector2(-0.46f, 0.46f), new Vector2(0.46f, -0.46f)) - 0.06f;
                float a1 = SdSegment(p, new Vector2(-0.48f, 0.48f), new Vector2(-0.14f, 0.48f)) - 0.06f;
                float a2 = SdSegment(p, new Vector2(-0.48f, 0.48f), new Vector2(-0.48f, 0.14f)) - 0.06f;
                float b1 = SdSegment(p, new Vector2(0.48f, -0.48f), new Vector2(0.14f, -0.48f)) - 0.06f;
                float b2 = SdSegment(p, new Vector2(0.48f, -0.48f), new Vector2(0.48f, -0.14f)) - 0.06f;
                return SmoothStep(0.03f, -0.02f, Mathf.Min(diag, Mathf.Min(Mathf.Min(a1, a2), Mathf.Min(b1, b2))));
            }

            case "GarageBlip":
            {
                float wall = SdRoundedBox(p - new Vector2(0f, -0.18f), new Vector2(0.50f, 0.34f), 0.06f);
                float roof = Mathf.Max(p.y - (0.55f - Mathf.Abs(p.x) * 0.85f), -(p.y - 0.08f));
                float bay = SdRoundedBox(p - new Vector2(0f, -0.26f), new Vector2(0.28f, 0.22f), 0.03f);
                float d = Mathf.Max(Mathf.Min(wall, roof), -bay);
                return SmoothStep(0.04f, -0.02f, d);
            }

            case "CarBlip":
            {
                float chassis = SdRoundedBox(p, new Vector2(0.32f, 0.62f), 0.14f);
                float wind = SdRoundedBox(p - new Vector2(0f, 0.10f), new Vector2(0.20f, 0.14f), 0.04f);
                return SmoothStep(0.04f, -0.02f, Mathf.Max(chassis, -wind));
            }

            default:
                return SmoothStep(0.75f, 0.68f, p.magnitude);
        }
    }

    private static float ChevronAlpha(Vector2 p, float rotRad, float size)
    {
        Vector2 q = Rotate(p, rotRad) / size;
        float legL = SdSegment(q, new Vector2(-0.55f, -0.28f), new Vector2(0f, 0.32f)) - 0.14f;
        float legR = SdSegment(q, new Vector2(0.55f, -0.28f), new Vector2(0f, 0.32f)) - 0.14f;
        return SmoothStep(0.08f, -0.04f, Mathf.Min(legL, legR));
    }

    private static Vector2 Rotate(Vector2 v, float rad)
    {
        float cos = Mathf.Cos(rad);
        float sin = Mathf.Sin(rad);
        return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
    }

    private static float SdRoundedBox(Vector2 p, Vector2 b, float r)
    {
        Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - b + new Vector2(r, r);
        return Mathf.Min(Mathf.Max(q.x, q.y), 0f) + new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude - r;
    }

    private static float SdSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 pa = p - a;
        Vector2 ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Mathf.Max(0.0001f, Vector2.Dot(ba, ba)));
        return (pa - ba * h).magnitude;
    }

    private static float SdPolygon(Vector2 p, Vector2[] v)
    {
        float d = Vector2.Dot(p - v[0], p - v[0]);
        float s = 1f;
        for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
        {
            Vector2 e = v[j] - v[i];
            Vector2 w = p - v[i];
            Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
            d = Mathf.Min(d, Vector2.Dot(b, b));

            bool c1 = p.y >= v[i].y;
            bool c2 = p.y < v[j].y;
            bool c3 = e.x * w.y > e.y * w.x;
            if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s *= -1f;
        }
        return s * Mathf.Sqrt(d);
    }

    private static float SmoothStep(float e0, float e1, float x)
    {
        float t = Mathf.Clamp01((x - e0) / (e1 - e0));
        return t * t * (3f - 2f * t);
    }

    private static Texture2D CreateTex(int w, int h)
    {
        return new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
    }
}
