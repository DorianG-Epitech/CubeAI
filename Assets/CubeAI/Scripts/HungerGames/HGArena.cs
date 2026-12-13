using System.Collections.Generic;
using UnityEngine;

/// Cachette de l'arène : buisson, rocher, bosquet, hautes herbes, tronc, abri rocheux, ruine (dissimulation 0..1).
public class HGCover
{
    public Vector3 pos; public float conc; public string kind; public int cap = 1;
    public readonly List<HGTribute> users = new List<HGTribute>();
    public bool Free(HGTribute t) { users.RemoveAll(u => !u || !u.alive || Vector3.Distance(u.transform.position, pos) > 3.5f); return users.Count < cap || users.Contains(t); }
}

/// Relief de l'arène : carte de hauteur analytique (collines, plateaux en terrasses, ravin avec rivière, mares creusées,
/// volcan, cuvette au bord), maillage + collider sur la couche Ground, texture générée selon pente et altitude.
public static class HGArena
{
    static HGBiome biome; static float sx, sz; static Vector2 volc;
    static readonly List<Vector4> dips = new List<Vector4>();
    public static bool HasRavine;
    public static float Ravine(float x) => 30 + Mathf.Sin(x * 0.11f) * 6;
    public static void Setup(HGBiome b, System.Random r)
    {
        biome = b; sx = (float)r.NextDouble() * 500; sz = (float)r.NextDouble() * 500; dips.Clear();
        HasRavine = b == HGBiome.ForetRiviere || b == HGBiome.RuinesJungle || b == HGBiome.ToundraGelee;
        float a = (float)r.NextDouble() * Mathf.PI * 2; volc = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 38;
    }
    public static void AddDip(Vector3 c, float rad, float floor) => dips.Add(new Vector4(c.x, c.z, rad, floor));
    public static float H(float x, float z)
    {
        float r = Mathf.Sqrt(x * x + z * z);
        float n1 = Mathf.PerlinNoise(sx + x * 0.03f, sz + z * 0.03f), n2 = Mathf.PerlinNoise(sx * 1.3f + 7 + x * 0.085f, sz * 0.7f + 3 + z * 0.085f);
        float amp = biome == HGBiome.DesertAride ? 3f : biome == HGBiome.ToundraGelee ? 6.5f : biome == HGBiome.RuinesJungle ? 5f : biome == HGBiome.Volcan ? 4.5f : 5.5f;
        float h = (n1 - 0.35f) * amp * 1.7f + (n2 - 0.5f) * amp * 0.5f;
        if (biome == HGBiome.DesertAride) h += Mathf.Sin(x * 0.13f + z * 0.05f + sx) * 1.3f * (0.4f + n2);
        if (biome == HGBiome.RuinesJungle || biome == HGBiome.ToundraGelee)
        {
            const float step = 2.2f; float tq = Mathf.Floor(h / step) * step; float fr = (h - tq) / step;
            h = Mathf.Lerp(h, tq + step * Mathf.SmoothStep(0, 1, Mathf.Clamp01((fr - 0.3f) / 0.4f)), 0.8f);
        }
        if (biome == HGBiome.Volcan) { float dv = Vector2.Distance(new Vector2(x, z), volc); h += 11f * Mathf.Exp(-(dv * dv) / (15f * 15f)) - 5f * Mathf.Exp(-(dv * dv) / (4.5f * 4.5f)); }
        h *= Mathf.SmoothStep(0, 1, Mathf.InverseLerp(15, 25, r));
        h += Mathf.SmoothStep(0, 1, Mathf.InverseLerp(54, 66, r)) * 5f;
        if (HasRavine) { float d = Mathf.Abs(z - Ravine(x)); float k = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(2.5f, 11f, d)); h = Mathf.Lerp(h, -2.2f, k * Mathf.InverseLerp(18, 24, r)); }
        foreach (var dp in dips) { float d = Mathf.Sqrt((x - dp.x) * (x - dp.x) + (z - dp.y) * (z - dp.y)); float k = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(dp.z, dp.z + 5f, d)); if (k > 0) h = Mathf.Lerp(h, dp.w, k); }
        return h;
    }
    public static Vector3 Ground(Vector3 p) { p.y = H(p.x, p.z); return p; }
    public static float Slope(float x, float z) { float dx = H(x + 0.5f, z) - H(x - 0.5f, z), dz = H(x, z + 0.5f) - H(x, z - 0.5f); return Mathf.Sqrt(dx * dx + dz * dz); }
    public static bool InRavine(Vector3 p) => HasRavine && Mathf.Abs(p.z - Ravine(p.x)) < 4.5f;

    public static GameObject BuildTerrain(Transform parent, HGBiomeDef b)
    {
        const int N = 141; const float size = 140f; float st = size / (N - 1);
        var v = new Vector3[N * N]; var uv = new Vector2[N * N]; var tri = new int[(N - 1) * (N - 1) * 6];
        for (int z = 0; z < N; z++) for (int x = 0; x < N; x++) { float px = -70 + x * st, pz = -70 + z * st; v[z * N + x] = new Vector3(px, H(px, pz), pz); uv[z * N + x] = new Vector2(x / (N - 1f), z / (N - 1f)); }
        int k = 0;
        for (int z = 0; z < N - 1; z++) for (int x = 0; x < N - 1; x++) { int i = z * N + x; tri[k++] = i; tri[k++] = i + N; tri[k++] = i + 1; tri[k++] = i + 1; tri[k++] = i + N; tri[k++] = i + N + 1; }
        var mesh = new Mesh { name = "Relief" }; mesh.vertices = v; mesh.uv = uv; mesh.triangles = tri; mesh.RecalculateNormals(); mesh.RecalculateBounds();
        var go = new GameObject("Relief"); go.layer = Layers.Ground; go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var tex = new Texture2D(256, 256, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var px2 = new Color[256 * 256];
        Color rock = b.id == HGBiome.Volcan ? new Color(.16f, .13f, .13f) : b.id == HGBiome.DesertAride ? new Color(.7f, .52f, .33f) : new Color(.45f, .45f, .43f);
        for (int z = 0; z < 256; z++) for (int x = 0; x < 256; x++)
        {
            float wx = -70 + x / 255f * size, wz = -70 + z / 255f * size; float h = H(wx, wz), s = Slope(wx, wz);
            Color c = b.ground;
            if (b.id == HGBiome.ForetRiviere || b.id == HGBiome.RuinesJungle) c = Color.Lerp(c, c * new Color(1.15f, 1.1f, 0.7f), Mathf.PerlinNoise(wx * 0.06f + 3, wz * 0.06f) * 0.8f);
            c = Color.Lerp(c, c * 0.75f, Mathf.Clamp01((s - 0.2f) * 2.5f));
            c = Color.Lerp(c, rock, Mathf.Clamp01((s - 0.55f) * 2.2f));
            c *= 1 + Mathf.Clamp(h, -3, 9) * 0.022f;
            if (h < -0.8f) c = Color.Lerp(c, c * new Color(0.62f, 0.62f, 0.66f), Mathf.Clamp01((-0.8f - h) / 1.2f));
            if (b.id == HGBiome.ToundraGelee) c = Color.Lerp(c, new Color(.97f, .98f, 1f), Mathf.Clamp01(1 - s * 1.6f) * 0.85f);
            if (b.id == HGBiome.Volcan && s > 0.5f) c = Color.Lerp(c, new Color(.35f, .12f, .06f), Mathf.PerlinNoise(wx * 0.2f, wz * 0.2f) * 0.35f);
            c *= 0.92f + 0.16f * Mathf.PerlinNoise(wx * 0.45f + 11, wz * 0.45f + 5);
            c.a = 1; px2[z * 256 + x] = c;
        }
        tex.SetPixels(px2); tex.Apply(true);
        var mat = new Material(Mats.Get(Color.white)) { mainTexture = tex, color = Color.white };
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
        return go;
    }
}
