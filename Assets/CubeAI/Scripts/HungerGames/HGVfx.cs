using System.Collections.Generic;
using UnityEngine;

/// Effets visuels Hunger Games v0.7.0 : étincelles d'impact, dégâts flottants, faisceau de canon,
/// vrai parachute argenté qui descend du ciel, anneaux spectateurs et couronne du meilleur tueur.
public class HGVfx : MonoBehaviour
{
    public static HGVfx Instance;
    public class FloatText { public Vector3 pos; public string text; public Color col; public float t, dur; }
    public readonly List<FloatText> texts = new List<FloatText>();
    readonly List<(Transform tr, Vector3 vel, float t, float dur, bool scaleUp)> particles = new List<(Transform, Vector3, float, float, bool)>();
    GUIStyle floatStyle;

    public static HGVfx Ensure()
    {
        if (Instance) return Instance;
        var go = new GameObject("HGVfx");
        Instance = go.AddComponent<HGVfx>();
        return Instance;
    }

    public void Clear()
    {
        texts.Clear();
        for (int i = 0; i < particles.Count; i++) if (particles[i].tr) Destroy(particles[i].tr.gameObject);
        particles.Clear();
    }

    public void HitBurst(Vector3 pos, float dmg, bool crit)
    {
        texts.Add(new FloatText { pos = pos + Vector3.up * 1.8f, text = crit ? $"-{dmg:0} !" : $"-{dmg:0}", col = crit ? new Color(1f, 0.9f, 0.2f) : new Color(1f, 0.35f, 0.25f), t = 0, dur = 1.0f });
        int n = crit ? 7 : 4;
        var mat = Mats.Get(crit ? new Color(1f, 0.85f, 0.2f) : new Color(0.95f, 0.2f, 0.15f));
        for (int i = 0; i < n; i++)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(transform, true);
            g.transform.position = pos + Vector3.up * 1.1f;
            float sz = crit ? 0.16f : 0.11f;
            g.transform.localScale = Vector3.one * sz;
            g.GetComponent<Renderer>().sharedMaterial = mat;
            var v = new Vector3(Random.Range(-2.5f, 2.5f), Random.Range(1.5f, 4.2f), Random.Range(-2.5f, 2.5f));
            particles.Add((g.transform, v, 0, 0.45f, false));
        }
    }

    public void CannonBeam(Vector3 pos)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(g.GetComponent<Collider>());
        g.name = "Faisceau canon";
        g.transform.SetParent(transform, true);
        g.transform.position = pos + Vector3.up * 18f;
        g.transform.localScale = new Vector3(0.75f, 18f, 0.75f);
        g.GetComponent<Renderer>().sharedMaterial = Mats.Get(new Color(1f, 0.35f, 0.2f));
        particles.Add((g.transform, Vector3.up * 1.5f, 0, 2.2f, true));
    }

    /// Parachute argenté qui descend doucement du ciel jusqu'à la caisse posée au sol.
    public GameObject SpawnParachuteVisual(Transform parent, Vector3 landPos, int tier)
    {
        var root = new GameObject("ParachuteSponsor");
        root.transform.SetParent(parent, true);
        root.transform.position = landPos;

        Color boxCol = tier >= 3 ? new Color(1f, 0.82f, 0.15f) : tier == 2 ? new Color(0.35f, 0.75f, 1f) : new Color(0.88f, 0.9f, 0.95f);
        var crate = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(crate.GetComponent<Collider>());
        crate.transform.SetParent(root.transform, false);
        crate.transform.localPosition = Vector3.up * 0.28f;
        crate.transform.localScale = new Vector3(0.55f, 0.45f, 0.55f);
        crate.GetComponent<Renderer>().sharedMaterial = Mats.Get(boxCol);

        // voilure argentée en dôme + suspentes
        var canopy = new GameObject("Voilure");
        canopy.transform.SetParent(root.transform, false);
        canopy.transform.localPosition = Vector3.up * 14f;
        var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(dome.GetComponent<Collider>());
        dome.transform.SetParent(canopy.transform, false);
        dome.transform.localScale = new Vector3(2.2f, 0.9f, 2.2f);
        dome.GetComponent<Renderer>().sharedMaterial = Mats.Get(tier >= 3 ? new Color(1f, 0.92f, 0.55f) : new Color(0.92f, 0.95f, 1f));
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.PI * 0.5f + 0.4f;
            var line = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(line.GetComponent<Collider>());
            line.transform.SetParent(canopy.transform, false);
            line.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.45f, -0.95f, Mathf.Sin(a) * 0.45f);
            line.transform.localScale = new Vector3(0.03f, 1.9f, 0.03f);
            line.GetComponent<Renderer>().sharedMaterial = Mats.Get(new Color(0.75f, 0.78f, 0.85f));
        }
        var lt = root.AddComponent<Light>(); lt.type = LightType.Point; lt.color = boxCol; lt.range = 8f; lt.intensity = 2.2f;
        StartCoroutine(DescendParachute(canopy.transform, crate.transform));
        return root;
    }

    System.Collections.IEnumerator DescendParachute(Transform canopy, Transform crate)
    {
        float dur = 2.4f, t = 0;
        while (t < dur && canopy && crate)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / dur);
            float h = Mathf.Lerp(14f, 0.28f, k);
            crate.localPosition = Vector3.up * h;
            canopy.localPosition = Vector3.up * (h + 1.9f) + new Vector3(Mathf.Sin(t * 3.5f) * 0.35f * (1f - k), 0, 0);
            yield return null;
        }
        if (crate) crate.localPosition = Vector3.up * 0.28f;
        if (canopy) Destroy(canopy.gameObject);
    }

    /// Anneau lumineux sous un tribut spectateur TikTok pour le repérer instantanément.
    public static GameObject AttachRing(Transform tribute, Color col)
    {
        var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Destroy(ring.GetComponent<Collider>());
        ring.name = "AnneauSpectateur";
        ring.transform.SetParent(tribute, false);
        ring.transform.localPosition = new Vector3(0, 0.04f, 0);
        ring.transform.localScale = new Vector3(1.15f, 0.02f, 1.15f);
        ring.GetComponent<Renderer>().sharedMaterial = Mats.Get(col);
        return ring;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        for (int i = texts.Count - 1; i >= 0; i--)
        {
            var ft = texts[i]; ft.t += Time.unscaledDeltaTime; ft.pos += Vector3.up * Time.unscaledDeltaTime * 1.1f;
            if (ft.t >= ft.dur) texts.RemoveAt(i);
        }
        for (int i = particles.Count - 1; i >= 0; i--)
        {
            var p = particles[i]; p.t += dt;
            if (!p.tr || p.t >= p.dur) { if (p.tr) Destroy(p.tr.gameObject); particles.RemoveAt(i); continue; }
            if (p.scaleUp)
            {
                float k = 1f - p.t / p.dur;
                p.tr.localScale = new Vector3(0.75f * k, 18f, 0.75f * k);
            }
            else
            {
                p.vel.y -= 9.8f * dt;
                p.tr.position += p.vel * dt;
                p.tr.localScale *= Mathf.Max(0.85f, 1f - dt * 2f);
            }
            particles[i] = p;
        }
    }

    void OnGUI()
    {
        var cam = Camera.main; if (!cam || texts.Count == 0) return;
        if (floatStyle == null) floatStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 18 };
        var old = GUI.color;
        foreach (var ft in texts)
        {
            var sp = cam.WorldToScreenPoint(ft.pos);
            if (sp.z < 0.5f || sp.z > 45f) continue;
            float a = Mathf.Clamp01(1f - ft.t / ft.dur);
            floatStyle.fontSize = Mathf.RoundToInt(Mathf.Clamp(220f / sp.z, 13f, 26f));
            GUI.color = new Color(0, 0, 0, a * 0.8f);
            GUI.Label(new Rect(sp.x - 49, Screen.height - sp.y - 13, 100, 28), ft.text, floatStyle);
            GUI.color = new Color(ft.col.r, ft.col.g, ft.col.b, a);
            GUI.Label(new Rect(sp.x - 50, Screen.height - sp.y - 14, 100, 28), ft.text, floatStyle);
        }
        GUI.color = old;
    }
}
