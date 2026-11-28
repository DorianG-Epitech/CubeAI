using System.Collections.Generic;
using UnityEngine;

public static class Layers
{
    public const int Ground = 6, Obstacle = 7, Player = 8, Npc = 9, Item = 10;
    public const int GroundMask = 1 << Ground, ObstacleMask = 1 << Obstacle;
    public const int SightMask = (1 << Ground) | (1 << Obstacle);
}

public static class Mats
{
    static Material baseMat, unlit;
    static readonly Dictionary<Color, Material> cache = new Dictionary<Color, Material>();
    public static Material Get(Color c)
    {
        if (cache.TryGetValue(c, out var m)) return m;
        if (!baseMat) baseMat = Resources.Load<Material>("M_Toon");
        m = new Material(baseMat) { color = c };
        cache[c] = m;
        return m;
    }
    public static Material Emissive(Color c, Color e)
    {
        var m = new Material(Get(c)); m.SetColor("_Emission", e); return m;
    }
    public static Material Lines
    {
        get
        {
            if (!unlit)
            {
                unlit = new Material(Shader.Find("Hidden/Internal-Colored")) { hideFlags = HideFlags.HideAndDontSave };
                unlit.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                unlit.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                unlit.SetInt("_Cull", 0); unlit.SetInt("_ZWrite", 0);
                unlit.SetInt("_ZTest", (int)UnityEngine.Rendering.CompareFunction.Always);
            }
            return unlit;
        }
    }
}

public static class Shape
{
    public static GameObject Box(Transform parent, Vector3 localPos, Vector3 size, Color c, bool collider = false, int layer = 0, string name = "box")
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        if (!collider) Object.Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = Mats.Get(c);
        go.layer = layer;
        return go;
    }
    public static GameObject Prim(PrimitiveType t, Transform parent, Vector3 localPos, Vector3 size, Color c, bool collider = false, int layer = 0)
    {
        var go = GameObject.CreatePrimitive(t);
        if (!collider) Object.Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = size;
        go.GetComponent<MeshRenderer>().sharedMaterial = Mats.Get(c);
        go.layer = layer;
        return go;
    }
}

public static class GameLog
{
    public static readonly List<(float t, string msg)> Lines = new List<(float, string)>();
    public static void Add(string m)
    {
        Lines.Add((Time.time, m));
        if (Lines.Count > 60) Lines.RemoveAt(0);
        Debug.Log("[CubeAI] " + m);
    }
}

/// Bruits perceptibles (perception auditive).
public static class Noise
{
    public static void Emit(Vector3 pos, float radius, object source, string what)
    {
        foreach (var n in Npc.All) if (n && !n.dead) n.Hear(pos, radius, source, what);
    }
}

/// Lignes de debug (cônes de perception, chemins) dessinées en GL.
public static class DebugDraw
{
    public struct L { public Vector3 a, b; public Color c; }
    public static readonly List<L> lines = new List<L>();
    public static void Line(Vector3 a, Vector3 b, Color c) { lines.Add(new L { a = a, b = b, c = c }); }
    public static void Circle(Vector3 c, float r, Color col, int seg = 24)
    {
        for (int i = 0; i < seg; i++)
        {
            float a0 = i * Mathf.PI * 2 / seg, a1 = (i + 1) * Mathf.PI * 2 / seg;
            Line(c + new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)) * r, c + new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)) * r, col);
        }
    }
}

public class DebugLinesRenderer : MonoBehaviour
{
    void OnPostRender()
    {
        if (DebugDraw.lines.Count == 0) return;
        Mats.Lines.SetPass(0);
        GL.PushMatrix();
        GL.Begin(GL.LINES);
        foreach (var l in DebugDraw.lines) { GL.Color(l.c); GL.Vertex(l.a); GL.Vertex(l.b); }
        GL.End();
        GL.PopMatrix();
    }
    void LateUpdate() { }
    void OnPreCull() { }
}
