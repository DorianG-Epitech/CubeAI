using UnityEngine;

/// Météo : soleil, nuages, pluie, orage, brouillard, neige (hiver). Change toutes les 2-5 heures de jeu.
/// Influence la lumière, le brouillard, l'humeur, la santé (trempé), et les PNJ s'abritent.
public class Weather : MonoBehaviour
{
    public static Weather I;
    public static string State = "soleil";
    public static float Cloud;      // 0..1 assombrissement
    public static float TempOffset;
    public static bool Raining => State == "pluie" || State == "orage";
    public static bool Snowing => State == "neige";
    public static bool Locked;      // tests : météo figée
    float nextChange = 3;           // en heures de jeu
    float flashUntil, nextThunder;
    ParticleSystem rain, snow;
    Light flash;
    int seasonShown = -1;
    static Material groundMat;

    void Awake() { I = this; }
    void Start()
    {
        rain = MakePS("Pluie", new Color(0.7f, 0.75f, 0.85f, 0.55f), 900, 22, new Vector3(0.02f, 0.5f, 0.02f), 0.9f);
        snow = MakePS("Neige", new Color(1, 1, 1, 0.9f), 300, 1.6f, new Vector3(0.07f, 0.07f, 0.07f), 6f);
        flash = new GameObject("Éclair").AddComponent<Light>(); flash.type = LightType.Directional; flash.intensity = 0; flash.color = new Color(0.8f, 0.85f, 1f);
        flash.transform.rotation = Quaternion.Euler(70, 30, 0); flash.shadows = LightShadows.None;
    }
    ParticleSystem MakePS(string name, Color c, int rate, float speed, Vector3 size, float life)
    {
        var go = new GameObject(name); var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main; main.startSpeed = 0; main.startLifetime = life; main.maxParticles = 4000; main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSize3D = true; main.startSizeX = size.x; main.startSizeY = size.y; main.startSizeZ = size.z; main.startColor = c;
        var em = ps.emission; em.rateOverTime = rate;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(40, 1, 40);
        var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(speed < 5 ? -0.4f : -1f, speed < 5 ? 0.4f : -0.6f); vel.y = new ParticleSystem.MinMaxCurve(-speed, -speed * 0.85f); vel.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.material = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Standard")); r.material.color = c;
        r.renderMode = speed > 5 ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard; r.velocityScale = 0.04f; r.lengthScale = 1;
        return ps;
    }

    public static void Set(string s)
    {
        State = s;
        GameLog.Add($"[MÉTÉO] {Fr(s)}");
    }
    public static string Fr(string s) => s == "soleil" ? "Grand soleil" : s == "nuages" ? "Ciel couvert" : s == "pluie" ? "Il pleut" : s == "orage" ? "Orage !" : s == "brouillard" ? "Brouillard" : "Il neige";

    void Update()
    {
        float h = DayNight.Hour + DayNight.Day * 24;
        if (!Locked && h >= nextChange)
        {
            nextChange = h + Random.Range(2f, 5f);
            int season = Calendar.Season;
            float r = Random.value;
            string s;
            if (season == 3) s = r < 0.35f ? "neige" : r < 0.6f ? "nuages" : r < 0.75f ? "brouillard" : "soleil";
            else if (season == 1) s = r < 0.6f ? "soleil" : r < 0.8f ? "nuages" : r < 0.93f ? "orage" : "pluie";
            else if (season == 2) s = r < 0.3f ? "pluie" : r < 0.55f ? "nuages" : r < 0.72f ? "brouillard" : r < 0.8f ? "orage" : "soleil";
            else s = r < 0.45f ? "soleil" : r < 0.7f ? "nuages" : r < 0.9f ? "pluie" : "brouillard";
            if (s != State) Set(s);
        }
        float targetCloud = State == "soleil" ? 0 : State == "nuages" ? 0.35f : State == "pluie" ? 0.5f : State == "orage" ? 0.7f : State == "brouillard" ? 0.4f : 0.45f;
        Cloud = Mathf.MoveTowards(Cloud, targetCloud, Time.deltaTime * 0.1f);
        TempOffset = State == "neige" ? -3 : Raining ? -3 : State == "soleil" ? 2 : 0;
        var cam = Camera.main;
        if (cam)
        {
            var p = cam.transform.position + cam.transform.forward * 8 + Vector3.up * 14;
            rain.transform.position = p; snow.transform.position = p;
        }
        if (Raining != rain.isEmitting) { if (Raining) rain.Play(); else rain.Stop(); }
        if (Snowing != snow.isEmitting) { if (Snowing) snow.Play(); else snow.Stop(); }
        var em = rain.emission; em.rateOverTime = State == "orage" ? 1800 : 900;
        // orage : éclairs + tonnerre (bruit entendu par les PNJ)
        if (State == "orage" && Time.time > nextThunder)
        {
            nextThunder = Time.time + Random.Range(6f, 16f); flashUntil = Time.time + 0.18f;
            foreach (var n in Npc.All) if (n && !n.dead && Random.value < 0.3f) n.Bark(n.pers.N > 0.6f ? "Seigneur, protège-nous !" : "Quel orage !", 2);
        }
        flash.intensity = Time.time < flashUntil ? 2.2f : 0;
        RenderSettings.fogStartDistance = State == "brouillard" ? 4 : Raining ? 25 : Snowing ? 20 : 60;
        RenderSettings.fogEndDistance = State == "brouillard" ? 45 : Raining ? 95 : Snowing ? 80 : 160;
        if (seasonShown != Calendar.Season) { seasonShown = Calendar.Season; ApplySeason(); }
    }

    /// Couleur du sol / feuillage / cultures selon la saison.
    public static void ApplySeason()
    {
        var g = GameObject.Find("Sol");
        if (g)
        {
            var r = g.GetComponent<Renderer>();
            var c = new[] { new Color(0.42f, 0.62f, 0.33f), new Color(0.52f, 0.62f, 0.3f), new Color(0.58f, 0.5f, 0.28f), new Color(0.86f, 0.88f, 0.92f) }[Calendar.Season];
            if (!groundMat) groundMat = new Material(r.sharedMaterial);
            groundMat.color = c; r.sharedMaterial = groundMat;
        }
        WorldBuilder.ApplySeasonVisuals(Calendar.Season);
    }
}
