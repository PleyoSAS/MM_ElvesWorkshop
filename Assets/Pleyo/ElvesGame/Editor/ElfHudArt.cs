using UnityEditor;
using UnityEngine;

/// <summary>
/// Christmas top HUD art, drawn in code (signed distances, antialiased) and saved as transparent PNG sprites:
/// - TimerBoard: wooden sign in a thick gold frame, gold hanging ring, snow caps on the top corners, holly on both
///   sides, round peppermint candies on the bottom corners, soft drop shadow;
/// - GiftTagLeft / GiftTagRight: kraft paper gift tag, red border with a thin gold line, brass eyelet and a string
///   loop (left / right), a touch of snow and holly in the outer corners.
/// Drawn in top-down pixel coordinates (y down). Called by ElvesBuilder.RebuildAssets (only when the file is missing)
/// and by the "Elves Workshop/Redraw HUD Art" menu (always).
/// </summary>
public static class ElfHudArt
{
    public const int TIMER_W = 640, TIMER_H = 360, TAG_W = 512, TAG_H = 256;

    [MenuItem("Elves Workshop/Redraw HUD Art")]
    public static void Redraw()
    {
        string dir = "Assets/Pleyo/ElvesGame/UI/";
        TimerBoard(dir + "TimerBoard.png", true);
        GiftTag(dir + "GiftTagLeft.png", false, true);
        GiftTag(dir + "GiftTagRight.png", true, true);
    }

    public static Sprite TimerBoard(string path, bool force = false) => Make(path, TIMER_W, TIMER_H, DrawTimer, force);
    public static Sprite GiftTag(string path, bool mirror, bool force = false) =>
        Make(path, TAG_W, TAG_H, p => DrawTag(mirror ? new Vector2(TAG_W - p.x, p.y) : p), force);

    static Sprite Make(string path, int w, int h, System.Func<Vector2, Color> draw, bool force)
    {
        if (!force && AssetDatabase.LoadAssetAtPath<Sprite>(path) != null) return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        Color[] px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color c = draw(new Vector2(x + 0.5f, h - y - 0.5f)); // premultiplied
                if (c.a > 0.0001f) { c.r /= c.a; c.g /= c.a; c.b /= c.a; }
                else c = new Color(0f, 0f, 0f, 0f);
                px[y * w + x] = c;
            }
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels(px);
        tex.Apply();
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        TextureImporter imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.alphaIsTransparency = true;
        imp.mipmapEnabled = false;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    #region Shapes and blending
    static float Box(Vector2 p, Vector2 c, Vector2 half, float r)
    {
        Vector2 q = new Vector2(Mathf.Abs(p.x - c.x) - half.x + r, Mathf.Abs(p.y - c.y) - half.y + r);
        return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - r;
    }

    static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

    static float Segment(Vector2 p, Vector2 a, Vector2 b, float r)
    {
        Vector2 pa = p - a, ba = b - a;
        float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / ba.sqrMagnitude);
        return (pa - ba * h).magnitude - r;
    }

    /// <summary>Coverage of a shape from its signed distance (pixels), 1-pixel antialiasing.</summary>
    static float Cover(float d) => Mathf.Clamp01(0.5f - d);

    /// <summary>Paints color over dst (premultiplied) with the given coverage.</summary>
    static void Over(ref Color dst, Color color, float a)
    {
        a *= color.a;
        if (a <= 0f) return;
        dst.r = color.r * a + dst.r * (1f - a);
        dst.g = color.g * a + dst.g * (1f - a);
        dst.b = color.b * a + dst.b * (1f - a);
        dst.a = a + dst.a * (1f - a);
    }

    static float Hash(int x, int y)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0xffff) / 65535f;
        }
    }

    static float Noise(float x, float y)
    {
        int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
        float fx = x - ix, fy = y - iy;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        float a = Mathf.Lerp(Hash(ix, iy), Hash(ix + 1, iy), fx);
        float b = Mathf.Lerp(Hash(ix, iy + 1), Hash(ix + 1, iy + 1), fx);
        return Mathf.Lerp(a, b, fy);
    }

    static float Fbm(float x, float y) => Noise(x, y) * 0.5f + Noise(x * 2.1f, y * 2.1f) * 0.3f + Noise(x * 4.3f, y * 4.3f) * 0.2f;

    static Color Gold(float t) =>
        t < 0.5f ? Color.Lerp(new Color(0.55f, 0.33f, 0.06f), new Color(0.93f, 0.68f, 0.18f), t * 2f)
                 : Color.Lerp(new Color(0.93f, 0.68f, 0.18f), new Color(1f, 0.93f, 0.58f), (t - 0.5f) * 2f);

    static Color Shade(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);
    #endregion

    #region Decorations
    /// <summary>Holly sprig: leaves (spiky edges, midrib) around base, 3 berries on top. angles in degrees (0 = right,
    /// 90 = up on screen).</summary>
    static void Holly(ref Color c, Vector2 p, Vector2 basePos, float[] angles, float length, float width, float berry)
    {
        foreach (float deg in angles) Leaf(ref c, p, basePos, deg, length, width);
        Vector2[] berries = { new Vector2(-0.55f, 0.25f), new Vector2(0.55f, 0.3f), new Vector2(0f, -0.55f) };
        foreach (Vector2 o in berries)
        {
            Vector2 bc = basePos + o * berry * 1.25f;
            float d = Circle(p, bc, berry);
            Over(ref c, new Color(0.42f, 0.02f, 0.04f), Cover(d));
            Vector2 n = (p - bc) / berry;
            Color red = Color.Lerp(new Color(0.95f, 0.16f, 0.14f), new Color(0.62f, 0.03f, 0.06f), Mathf.Clamp01(0.5f + 0.5f * (n.x * 0.4f + n.y * 0.7f)));
            Over(ref c, red, Cover(d + 1.6f));
            Over(ref c, new Color(1f, 0.85f, 0.85f), Cover(Circle(p, bc + new Vector2(-0.35f, -0.38f) * berry, berry * 0.26f)) * 0.9f);
        }
    }

    static void Leaf(ref Color c, Vector2 p, Vector2 basePos, float deg, float length, float width)
    {
        float a = deg * Mathf.Deg2Rad;
        Vector2 dir = new Vector2(Mathf.Cos(a), -Mathf.Sin(a)); // y down
        Vector2 nrm = new Vector2(-dir.y, dir.x);
        Vector2 q = p - basePos;
        float u = Vector2.Dot(q, dir), v = Vector2.Dot(q, nrm);
        float t = u / length;
        if (t <= 0f || t >= 1f) return;
        // Pointed oval with three spiky bumps on each edge.
        float half = width * 0.5f * Mathf.Sqrt(Mathf.Sin(t * Mathf.PI)) * (1f - 0.28f * Mathf.Pow(Mathf.Abs(Mathf.Sin(t * Mathf.PI * 3.5f)), 3f));
        float d = Mathf.Abs(v) - half;
        if (d > 2f) return;
        Over(ref c, new Color(0.03f, 0.22f, 0.08f), Cover(d));
        Color green = Color.Lerp(new Color(0.26f, 0.66f, 0.24f), new Color(0.08f, 0.40f, 0.14f), Mathf.Clamp01(0.5f + v / Mathf.Max(1f, width)));
        Over(ref c, green, Cover(d + 1.8f));
        Over(ref c, new Color(0.06f, 0.30f, 0.1f), Cover(Mathf.Abs(v) - 1.1f) * (t > 0.05f && t < 0.9f ? 0.8f : 0f)); // midrib
    }

    static void Candy(ref Color c, Vector2 p, Vector2 center, float r)
    {
        float d = Circle(p, center, r);
        if (d > 2f) return;
        Over(ref c, new Color(0.45f, 0.04f, 0.06f), Cover(d));
        Vector2 q = p - center;
        float ang = Mathf.Atan2(q.y, q.x) / (2f * Mathf.PI);
        float s = Mathf.Repeat(ang * 6f + q.magnitude / r * 0.7f, 1f);
        Color stripe = s < 0.5f ? new Color(0.9f, 0.1f, 0.12f) : new Color(0.99f, 0.97f, 0.95f);
        float shade = 1f - 0.18f * Mathf.Clamp01((q.x + q.y) / (2f * r) + 0.3f);
        Over(ref c, Shade(stripe, shade), Cover(d + 2f));
        Over(ref c, Color.white, Cover(Circle(p, center + new Vector2(-0.4f, -0.42f) * r, r * 0.2f)) * 0.75f);
    }

    /// <summary>Thick rounded snow cap: blobs along a top edge (x from x0 to x1, at y), shaded blue underneath.</summary>
    static void Snow(ref Color c, Vector2 p, float x0, float x1, float y, float size)
    {
        int n = Mathf.Max(2, Mathf.RoundToInt((x1 - x0) / (size * 1.1f)));
        float d = Segment(p, new Vector2(x0, y - size * 0.2f), new Vector2(x1, y - size * 0.2f), size * 0.4f);
        float[] drop = { 0.35f, 0.6f, 0.25f, 0.7f, 0.4f, 0.55f, 0.2f, 0.5f };
        float[] rad = { 0.9f, 1f, 0.8f, 0.95f, 0.75f, 0.9f, 0.7f, 0.85f };
        for (int i = 0; i <= n; i++)
        {
            float x = Mathf.Lerp(x0, x1, i / (float)n);
            d = Mathf.Min(d, Circle(p, new Vector2(x, y + drop[i % drop.Length] * size * 0.75f), size * rad[i % rad.Length] * 0.6f));
        }
        if (d > 2f) return;
        Over(ref c, new Color(0.62f, 0.74f, 0.88f), Cover(d));
        float under = Mathf.Clamp01((p.y - y) / (size * 0.9f) + 0.35f);
        Over(ref c, Color.Lerp(Color.white, new Color(0.8f, 0.88f, 0.97f), under), Cover(d + 1.5f));
    }
    #endregion

    #region Timer board
    static Color DrawTimer(Vector2 p)
    {
        Color c = new Color(0f, 0f, 0f, 0f);
        Vector2 centre = new Vector2(TIMER_W * 0.5f, 200f);
        Vector2 outer = new Vector2(258f, 118f), wood = new Vector2(238f, 98f);

        // Soft drop shadow.
        float sd = Box(p - new Vector2(0f, 12f), centre, outer, 46f);
        Over(ref c, Color.black, 0.38f * (1f - Mathf.SmoothStep(-10f, 22f, sd)));

        // Hanging ring and its bracket.
        Vector2 ring = new Vector2(TIMER_W * 0.5f, 38f);
        float rd = Mathf.Abs((p - ring).magnitude - 24f) - 9f;
        Over(ref c, new Color(0.4f, 0.24f, 0.04f), Cover(rd));
        float tube = Mathf.Clamp01(1f - Mathf.Abs((p - ring).magnitude - 24f) / 9f);
        Over(ref c, Gold(0.25f + 0.6f * tube + 0.15f * Mathf.Clamp01((ring.y - p.y) / 30f)), Cover(rd + 1.6f));
        float bd = Box(p, new Vector2(ring.x, 74f), new Vector2(30f, 15f), 7f);
        Over(ref c, new Color(0.4f, 0.24f, 0.04f), Cover(bd));
        Over(ref c, Gold(0.3f + 0.6f * Mathf.Clamp01((82f - p.y) / 16f)), Cover(bd + 1.6f));

        // Gold frame: lit from the top, bevelled edges.
        float fd = Box(p, centre, outer, 44f);
        Over(ref c, new Color(0.36f, 0.2f, 0.03f), Cover(fd));
        float topLight = 1f - (p.y - (centre.y - outer.y)) / (2f * outer.y);
        float bevel = Mathf.Clamp01(-fd / 6f);
        Over(ref c, Gold(0.2f + 0.55f * topLight * bevel + 0.25f * bevel), Cover(fd + 1.6f));
        Over(ref c, new Color(1f, 0.95f, 0.7f), Cover(Mathf.Abs(fd + 7f) - 1.2f) * 0.55f * topLight); // shine line

        // Wood: dark rim, then lighter planks with grain.
        float wd = Box(p, centre, wood, 30f);
        Over(ref c, new Color(0.3f, 0.15f, 0.05f), Cover(wd));
        float grain = Fbm(p.x * 0.012f, p.y * 0.09f);
        float stripe = 0.5f + 0.5f * Mathf.Sin((p.y + grain * 60f) * 0.32f);
        Color woodCol = Color.Lerp(new Color(0.58f, 0.33f, 0.14f), new Color(0.78f, 0.5f, 0.24f), 0.35f + 0.4f * grain + 0.25f * stripe);
        float rim = Mathf.Clamp01(-wd / 14f);
        woodCol = Color.Lerp(new Color(0.42f, 0.22f, 0.09f), woodCol, rim);
        float glow = 1f - 0.22f * Mathf.Clamp01(((p - centre) / new Vector2(wood.x, wood.y * 1.4f)).magnitude);
        woodCol = Shade(woodCol, glow);
        Over(ref c, woodCol, Cover(wd + 1.5f));
        float inner = Mathf.Clamp01(1f - (-wd) / 12f) * Mathf.Clamp01(((centre.y - p.y) / wood.y) + 0.6f); // inner shadow, top
        Over(ref c, new Color(0.16f, 0.07f, 0.02f), Cover(wd) * inner * 0.45f);

        // Holly on both sides, candies on the bottom corners, snow on the top corners.
        float left = centre.x - outer.x, right = centre.x + outer.x;
        Holly(ref c, p, new Vector2(left + 4f, centre.y + 14f), new[] { 115f, 175f, 225f }, 56f, 28f, 10f);
        Holly(ref c, p, new Vector2(right - 4f, centre.y + 14f), new[] { 65f, 5f, -45f }, 56f, 28f, 10f);
        Candy(ref c, p, new Vector2(left + 26f, centre.y + outer.y - 18f), 24f);
        Candy(ref c, p, new Vector2(right - 26f, centre.y + outer.y - 18f), 24f);
        float top = centre.y - outer.y + 4f;
        Snow(ref c, p, left + 14f, left + 170f, top, 34f);
        Snow(ref c, p, right - 170f, right - 14f, top, 34f);
        return c;
    }
    #endregion

    #region Gift tag
    static Color DrawTag(Vector2 p)
    {
        Color c = new Color(0f, 0f, 0f, 0f);
        float x0 = 104f, x1 = 486f, cy = TAG_H * 0.5f, hh = 86f, cham = 56f;
        Vector2 centre = new Vector2((x0 + x1) * 0.5f, cy), half = new Vector2((x1 - x0) * 0.5f, hh);
        float Shape(Vector2 q)
        {
            float box = Box(q, centre, half, 22f);
            float cut = ((Mathf.Abs(q.y - cy) - (hh - cham)) - (q.x - x0)) / 1.41421f;
            return Mathf.Max(box, cut);
        }

        // Soft shadow.
        Over(ref c, Color.black, 0.32f * (1f - Mathf.SmoothStep(-8f, 16f, Shape(p - new Vector2(0f, 8f)))));

        // Red border (dark outline), thin gold line, kraft paper with fibres.
        float d = Shape(p);
        Over(ref c, new Color(0.32f, 0.04f, 0.05f), Cover(d));
        Over(ref c, Color.Lerp(new Color(0.9f, 0.18f, 0.16f), new Color(0.62f, 0.07f, 0.08f), (p.y - (cy - hh)) / (2f * hh)), Cover(d + 2f));
        Over(ref c, Gold(0.75f), Cover(d + 11f));
        float fibre = Fbm(p.x * 0.05f, p.y * 0.05f) * 0.6f + Noise(p.x * 0.9f, p.y * 0.15f) * 0.4f;
        Color kraft = Color.Lerp(new Color(0.8f, 0.63f, 0.41f), new Color(0.93f, 0.8f, 0.59f), 0.3f + 0.6f * fibre);
        kraft = Shade(kraft, 1f - 0.12f * Mathf.Clamp01(1f + d / 30f)); // darker near the border
        Over(ref c, kraft, Cover(d + 15f));

        // Brass eyelet.
        Vector2 eye = new Vector2(x0 + 38f, cy);
        float ed = Circle(p, eye, 17f);
        Over(ref c, new Color(0.38f, 0.22f, 0.04f), Cover(ed));
        Over(ref c, Gold(0.35f + 0.5f * Mathf.Clamp01((eye.y - p.y) / 17f + 0.5f)), Cover(ed + 1.6f));
        Over(ref c, new Color(0.24f, 0.14f, 0.06f), Cover(Circle(p, eye, 9f)));

        // String: a loop out of the eyelet.
        Vector2 lc = new Vector2(eye.x - 46f, cy + 4f);
        Vector2 lq = (p - lc) / new Vector2(48f, 30f);
        float loop = (lq.magnitude - 1f) * 30f;
        float sdStr = Mathf.Abs(loop) - 3.2f;
        if (p.x > eye.x) sdStr = 99f;
        float sAll = sdStr; // the loop only (no loose end)
        Over(ref c, new Color(0.42f, 0.28f, 0.14f), Cover(sAll - 1f));
        float twist = 0.5f + 0.5f * Mathf.Sin((p.x * 0.7f + p.y * 0.7f) * 0.9f);
        Over(ref c, Color.Lerp(new Color(0.66f, 0.48f, 0.28f), new Color(0.9f, 0.76f, 0.55f), twist), Cover(sAll + 0.6f));

        // Snow on the top outer corner, holly on both outer corners.
        Snow(ref c, p, x1 - 150f, x1 - 10f, cy - hh + 2f, 26f);
        Holly(ref c, p, new Vector2(x1 - 14f, cy - hh + 22f), new[] { 160f, 215f, 260f }, 44f, 21f, 7f);
        Holly(ref c, p, new Vector2(x1 - 16f, cy + hh - 16f), new[] { 100f, 150f, 195f }, 40f, 19f, 6.5f);
        return c;
    }
    #endregion
}
