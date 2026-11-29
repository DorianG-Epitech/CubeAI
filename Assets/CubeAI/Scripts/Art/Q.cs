using System.Collections.Generic;
using UnityEngine;

/// Accès aux modèles Quaternius (CC0) importés dans Resources/Q.
/// Q.UseModels = false (option -cubes ou touche K pour les PNJ) => tout redevient des cubes.
public static class Q
{
    public static bool UseModels = true;
    static readonly Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();
    static readonly Dictionary<string, Material> matCache = new Dictionary<string, Material>();

    public static GameObject Load(string path)
    {
        if (cache.TryGetValue(path, out var g)) return g;
        g = Resources.Load<GameObject>("Q/" + path);
        if (!g) Debug.LogWarning("[CubeAI] modèle introuvable : " + path);
        cache[path] = g;
        return g;
    }

    /// Instancie un modèle sans collider (la physique reste portée par les boîtes de l'objet logique).
    public static GameObject Spawn(string path, Transform parent, Vector3 localPos, float yaw = 0, float scale = 1)
    {
        if (!UseModels) return null;
        var src = Load(path);
        if (!src) return null;
        var go = Object.Instantiate(src, parent);
        go.name = "modèle " + path;
        go.transform.localPosition = localPos;
        // les FBX exportés de Blender portent souvent une racine (-90° X, ×100) : on la conserve
        go.transform.localRotation = Quaternion.Euler(0, yaw, 0) * src.transform.localRotation;
        go.transform.localScale = src.transform.localScale * scale;
        foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
        go.AddComponent<QModel>();
        Fix(go);
        return go;
    }

    /// Les matériaux importés sont "Standard" : on coupe le métallique / la brillance (rendu proche du style Quaternius).
    public static void Fix(GameObject go)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var ms = r.sharedMaterials;
            for (int i = 0; i < ms.Length; i++)
            {
                var m = ms[i]; if (!m) continue;
                if (!matCache.TryGetValue(m.name + m.GetInstanceID(), out var nm))
                {
                    nm = new Material(m);
                    if (nm.HasProperty("_Metallic")) nm.SetFloat("_Metallic", 0);
                    if (nm.HasProperty("_Glossiness")) nm.SetFloat("_Glossiness", m.name.Contains("Glass") ? 0.7f : 0.12f);
                    // matériaux sans texture importés en blanc (couleurs Blender perdues) : teintes de repli
                    if (!nm.mainTexture)
                    {
                        var tx = Resources.Load<Texture2D>("Q/Nature/Textures/" + m.name + "_C") ?? Resources.Load<Texture2D>("Q/Nature/Textures/" + m.name);
                        if (tx) nm.mainTexture = tx;
                    }
                    if (!nm.mainTexture && nm.color.r > 0.9f && nm.color.g > 0.9f && nm.color.b > 0.9f)
                    {
                        if (m.name.Contains("Leaves") || m.name.Contains("Leaf")) nm.color = m.name.Contains("Birch") ? new Color(0.55f, 0.72f, 0.3f) : new Color(0.32f, 0.58f, 0.24f);
                        else if (m.name.Contains("Bark")) nm.color = new Color(0.42f, 0.3f, 0.2f);
                    }
                    matCache[m.name + m.GetInstanceID()] = nm;
                }
                ms[i] = nm;
            }
            r.sharedMaterials = ms;
        }
    }

    public static Bounds LocalBounds(GameObject go, Transform space)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        bool first = true; var b = new Bounds();
        foreach (var r in rs)
        {
            Bounds rb = r is SkinnedMeshRenderer sk && sk.sharedMesh ? sk.sharedMesh.bounds : r is MeshRenderer && r.GetComponent<MeshFilter>() && r.GetComponent<MeshFilter>().sharedMesh ? r.GetComponent<MeshFilter>().sharedMesh.bounds : r.bounds;
            var t = r.transform;
            // 8 coins transformés dans l'espace demandé
            var c = rb.center; var e = rb.extents;
            for (int i = 0; i < 8; i++)
            {
                var p = c + new Vector3((i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                var w = space.InverseTransformPoint(t.TransformPoint(p));
                if (first) { b = new Bounds(w, Vector3.zero); first = false; } else b.Encapsulate(w);
            }
        }
        return b;
    }

    static int Longest(Vector3 v) => v.x >= v.y && v.x >= v.z ? 0 : v.y >= v.z ? 1 : 2;

    /// Ajuste un modèle dans une boîte : aligne son axe le plus long sur celui de la boîte,
    /// met à l'échelle (uniforme ou par axe), puis le pose au fond (bottom=true) ou au centre de la boîte.
    public static GameObject Fit(string path, Transform parent, Vector3 boxCenter, Vector3 boxSize, bool bottom, bool uniform, float yaw = 0, bool alignLongest = true)
    {
        var go = Spawn(path, parent, Vector3.zero);
        if (!go) return null;
        var holder = new GameObject("ajusté " + path).transform;
        holder.SetParent(parent, false);
        go.transform.SetParent(holder, false);
        go.transform.localRotation = Quaternion.Euler(0, yaw, 0) * Load(path).transform.localRotation;
        var b = LocalBounds(go, holder);
        if (alignLongest)
        {
            int lm = Longest(b.size), lt = Longest(boxSize);
            if (lm != lt)
            {
                Quaternion r = Quaternion.identity;
                if (lm == 1 && lt == 2) r = Quaternion.Euler(90, 0, 0);
                else if (lm == 1 && lt == 0) r = Quaternion.Euler(0, 0, 90);
                else if (lm == 0 && lt == 2) r = Quaternion.Euler(0, 90, 0);
                else if (lm == 2 && lt == 0) r = Quaternion.Euler(0, 90, 0);
                else if (lm == 0 && lt == 1) r = Quaternion.Euler(0, 0, 90);
                else if (lm == 2 && lt == 1) r = Quaternion.Euler(90, 0, 0);
                go.transform.localRotation = r * go.transform.localRotation;
                b = LocalBounds(go, holder);
            }
        }
        Vector3 s;
        if (uniform)
        {
            float k = Mathf.Min(boxSize.x / Mathf.Max(0.001f, b.size.x), boxSize.y / Mathf.Max(0.001f, b.size.y), boxSize.z / Mathf.Max(0.001f, b.size.z));
            s = Vector3.one * k;
        }
        else s = new Vector3(boxSize.x / Mathf.Max(0.001f, b.size.x), boxSize.y / Mathf.Max(0.001f, b.size.y), boxSize.z / Mathf.Max(0.001f, b.size.z));
        holder.localScale = s;
        var sc = Vector3.Scale(b.center, s);
        var bottomY = (b.center.y - b.extents.y) * s.y;
        holder.localPosition = new Vector3(boxCenter.x - sc.x, bottom ? boxCenter.y - boxSize.y / 2 - bottomY : boxCenter.y - sc.y, boxCenter.z - sc.z);
        if (Debug.isDebugBuild || Smoke.Active)
        {
            var wb = new Bounds(); bool f = true;
            foreach (var r in holder.GetComponentsInChildren<Renderer>()) { if (f) { wb = r.bounds; f = false; } else wb.Encapsulate(r.bounds); }
            float want = Vector3.Scale(boxSize, parent.lossyScale).magnitude;
            if (!f && wb.size.magnitude > want * 2.2f + 0.3f) Debug.LogWarning($"[CubeAI] Fit trop grand : {path} sous {parent.name} : {wb.size} au lieu de {Vector3.Scale(boxSize, parent.lossyScale)} (b={b.size}, s={s})");
        }
        return holder.gameObject;
    }

    /// Masque les renderers « cubes » d'un objet (on garde les colliders).
    public static void HideCubes(Transform t)
    {
        if (!UseModels) return;
        foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            if (r.GetComponentInParent<QModel>() == null) r.enabled = false;
    }

    static Material texMat;
    public static Material Textured(string tex, Vector2 tiling, Color tint)
    {
        var key = tex + tiling + tint;
        if (matCache.TryGetValue(key, out var m)) return m;
        m = new Material(Shader.Find("Standard"));
        var t = Resources.Load<Texture2D>("Q/" + tex);
        m.mainTexture = t; m.mainTextureScale = tiling; m.color = tint;
        m.SetFloat("_Glossiness", 0.08f);
        matCache[key] = m;
        return m;
    }
}

/// Marqueur : sous-arbre visuel issu d'un modèle Quaternius.
public class QModel : MonoBehaviour { }
