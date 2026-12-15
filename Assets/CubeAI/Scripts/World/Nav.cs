using System.Collections.Generic;
using UnityEngine;

/// Pathfinding A* sur grille (délais d'exécution des actions dus au pathfinding : slide 72).
public static class Nav
{
    public const float Cell = 0.5f;
    public static int W = 260, H = 260;
    public static Vector3 Origin = new Vector3(-65, 0, -65);
    static bool[] walk; static float[] height;
    public static bool Ready; public static float MinNormalY; // pente max praticable (0 = pas de filtre)

    public static void Build()
    {
        walk = new bool[W * H]; height = new float[W * H];
        int n = 0; Physics.SyncTransforms();
        var why = new Dictionary<string, int>(); int miss = 0;
        for (int z = 0; z < H; z++)
            for (int x = 0; x < W; x++)
            {
                var c = CellCenter(x, z);
                int i = z * W + x;
                if (Physics.Raycast(new Vector3(c.x, 30, c.z), Vector3.down, out var hit, 40, Layers.GroundMask | Layers.ObstacleMask))
                {
                    height[i] = hit.point.y;
                    bool ground = hit.collider.gameObject.layer == Layers.Ground && hit.normal.y >= MinNormalY;
                    walk[i] = ground && !Physics.CheckBox(new Vector3(c.x, hit.point.y + 1.0f, c.z), new Vector3(0.24f, 0.75f, 0.24f), Quaternion.identity, Layers.ObstacleMask);
                    if (walk[i]) n++;
                    else if ((x + z) % 7 == 0)
                    {
                        string k = ground ? "boîte: " + (Physics.OverlapBox(new Vector3(c.x, hit.point.y + 1.0f, c.z), new Vector3(0.24f, 0.75f, 0.24f), Quaternion.identity, Layers.ObstacleMask) is var cs && cs.Length > 0 ? Path(cs[0].transform) : "?") : "rayon: " + Path(hit.collider.transform);
                        why.TryGetValue(k, out var q); why[k] = q + 1;
                    }
                }
                else miss++;
            }
        Ready = true;
        Debug.Log($"[CubeAI] grille de navigation : {n} cellules praticables / {W * H} (rayons sans sol : {miss})");
        var top = new List<KeyValuePair<string, int>>(why); top.Sort((a, b) => b.Value.CompareTo(a.Value));
        for (int t = 0; t < Mathf.Min(12, top.Count); t++) Debug.Log($"[CubeAI] nav bloquée par {top[t].Key} ×{top[t].Value}");
    }

    public static Vector3 CellCenter(int x, int z) => Origin + new Vector3((x + 0.5f) * Cell, 0, (z + 0.5f) * Cell);
    public static bool ToCell(Vector3 p, out int x, out int z)
    {
        x = Mathf.FloorToInt((p.x - Origin.x) / Cell); z = Mathf.FloorToInt((p.z - Origin.z) / Cell);
        return x >= 0 && z >= 0 && x < W && z < H;
    }
    public static float HeightAt(Vector3 p) { if (!Ready || !ToCell(p, out var x, out var z)) return 0; return height[z * W + x]; }
    public static bool Walkable(int x, int z) => x >= 0 && z >= 0 && x < W && z < H && walk[z * W + x];

    static bool Nearest(ref int x, ref int z)
    {
        if (Walkable(x, z)) return true;
        for (int r = 1; r < 12; r++)
            for (int dz = -r; dz <= r; dz++)
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Mathf.Abs(dx) != r && Mathf.Abs(dz) != r) continue;
                    if (Walkable(x + dx, z + dz)) { x += dx; z += dz; return true; }
                }
        return false;
    }

    static readonly int[] DX = { 1, -1, 0, 0, 1, 1, -1, -1 }, DZ = { 0, 0, 1, -1, 1, -1, 1, -1 };

    /// Coût personnalisé (HG v0.6.0) : bruit lisse propre à chaque tribut + surcoût des cellules proches des obstacles,
    /// pour que deux tributs allant au même endroit ne suivent pas exactement la même ligne.
    public static float PersonalCost = 0f; public static int PersonalSeed = 0;
    static float[] clearance;
    static void BuildClearance()
    {
        clearance = new float[W * H];
        for (int z = 0; z < H; z++) for (int x = 0; x < W; x++)
        {
            int best = 4;
            for (int r = 1; r <= 3 && best == 4; r++)
                for (int dz = -r; dz <= r && best == 4; dz++) for (int dx = -r; dx <= r; dx++)
                    if ((Mathf.Abs(dx) == r || Mathf.Abs(dz) == r) && !Walkable(x + dx, z + dz)) { best = r; break; }
            clearance[z * W + x] = best;
        }
    }
    static float Hash(int x, int z, int s) { unchecked { int h = x * 374761393 + z * 668265263 + s * 1274126177; h = (h ^ (h >> 13)) * 1103515245; h ^= h >> 16; return (h & 0xffff) / 65535f; } }
    static float Smooth(float x, float z, int s)
    {
        int x0 = Mathf.FloorToInt(x), z0 = Mathf.FloorToInt(z); float fx = x - x0, fz = z - z0;
        fx = fx * fx * (3 - 2 * fx); fz = fz * fz * (3 - 2 * fz);
        float a = Mathf.Lerp(Hash(x0, z0, s), Hash(x0 + 1, z0, s), fx), b = Mathf.Lerp(Hash(x0, z0 + 1, s), Hash(x0 + 1, z0 + 1, s), fx);
        return Mathf.Lerp(a, b, fz);
    }
    static float CellCost(int x, int z)
    {
        if (PersonalCost <= 0) return 1f;
        if (clearance == null || clearance.Length != W * H) BuildClearance();
        float noise = Smooth(x / 9f, z / 9f, PersonalSeed) * 0.7f + Smooth(x / 3.5f, z / 3.5f, PersonalSeed + 101) * 0.3f;
        float edge = clearance[z * W + x] <= 1 ? 0.35f : clearance[z * W + x] <= 2 ? 0.12f : 0f; // longe moins les obstacles
        return 1f + PersonalCost * (noise * 1.6f + edge);
    }

    public static List<Vector3> FindPath(Vector3 from, Vector3 to)
    {
        var res = new List<Vector3>();
        if (!Ready || !ToCell(from, out int sx, out int sz) || !ToCell(to, out int tx, out int tz)) { res.Add(to); return res; }
        if (!Nearest(ref sx, ref sz) || !Nearest(ref tx, ref tz)) { res.Add(to); return res; }
        int N = W * H;
        var g = new Dictionary<int, float>();
        var parent = new Dictionary<int, int>();
        var open = new SortedSet<(float f, int id)>();
        int s = sz * W + sx, t = tz * W + tx;
        g[s] = 0; open.Add((Heur(sx, sz, tx, tz), s));
        var closed = new HashSet<int>();
        int guard = 0;
        bool found = false;
        while (open.Count > 0 && guard++ < 40000)
        {
            var cur = open.Min; open.Remove(cur);
            int id = cur.id;
            if (id == t) { found = true; break; }
            if (!closed.Add(id)) continue;
            int cx = id % W, cz = id / W;
            for (int k = 0; k < 8; k++)
            {
                int nx = cx + DX[k], nz = cz + DZ[k];
                if (!Walkable(nx, nz)) continue;
                if (k >= 4 && (!Walkable(cx + DX[k], cz) || !Walkable(cx, cz + DZ[k]))) continue;
                int nid = nz * W + nx;
                if (Mathf.Abs(height[nid] - height[id]) > 0.45f) continue;
                float ng = g[id] + (k < 4 ? 1f : 1.4142f) * CellCost(nx, nz);
                if (g.TryGetValue(nid, out var og) && og <= ng) continue;
                g[nid] = ng; parent[nid] = id;
                open.Add((ng + Heur(nx, nz, tx, tz), nid));
            }
        }
        if (!found) { res.Add(to); return res; }
        var cells = new List<int>();
        for (int c = t; c != s; c = parent[c]) cells.Add(c);
        cells.Reverse();
        // lissage simple (ligne de vue sur la grille)
        Vector3 last = from; int idx = 0;
        while (idx < cells.Count)
        {
            int far = idx;
            for (int j = cells.Count - 1; j > idx; j--) if (LineWalkable(last, P(cells[j]))) { far = j; break; }
            var p = P(cells[far]);
            res.Add(p); last = p; idx = far + 1;
        }
        if (res.Count > 0) { var end = to; end.y = HeightAt(to); if (LineWalkable(res[res.Count - 1], end)) res[res.Count - 1] = end; }
        return res;
    }
    static Vector3 P(int id) { var c = CellCenter(id % W, id / W); c.y = height[id]; return c; }
    static float Heur(int x, int z, int tx, int tz) { int dx = Mathf.Abs(x - tx), dz = Mathf.Abs(z - tz); return Mathf.Max(dx, dz) + 0.4142f * Mathf.Min(dx, dz); }
    static bool LineWalkable(Vector3 a, Vector3 b)
    {
        float d = Vector3.Distance(new Vector3(a.x, 0, a.z), new Vector3(b.x, 0, b.z));
        int steps = Mathf.CeilToInt(d / (Cell * 0.5f));
        float ph = a.y;
        for (int i = 1; i <= steps; i++)
        {
            var p = Vector3.Lerp(a, b, i / (float)steps);
            if (!ToCell(p, out var x, out var z) || !Walkable(x, z)) return false;
            // pas de saut de hauteur ; on vérifie aussi les voisins pour garder une marge
            float h = height[z * W + x];
            if (Mathf.Abs(h - ph) > 0.45f) return false;
            ph = h;
        }
        return true;
    }
    static string Path(Transform t) { var s = t.name; for (int i = 0; i < 3 && t.parent; i++) { t = t.parent; s = t.name + "/" + s; } return s; }
}
