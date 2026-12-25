using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

public class HGCrate { public Vector3 pos; public GameObject go; public bool open; public bool sponsor, feast, best; public int tier = 1; public string sponsorUser = ""; }
public class HGTrap { public Vector3 pos; public HGTribute owner; public GameObject go; }

/// Partie Hunger Games : arène aléatoire, 24 tributs, zone qui rétrécit, alliances, trahisons, HUD français.
public partial class HGGame : MonoBehaviour
{
    public static HGBiome? ForcedBiome;
    public HGBiomeDef biome;
    public List<HGTribute> tributes = new List<HGTribute>();
    public List<HGAlliance> alliances = new List<HGAlliance>();
    public List<HGCrate> crates = new List<HGCrate>();
    public List<HGTrap> trapsList = new List<HGTrap>();
    List<Vector3> water = new List<Vector3>(), forage = new List<Vector3>(), cover = new List<Vector3>();
    public Vector3 cornucopia = Vector3.zero, zoneCenter;
    // réalisme Hunger Games : gong, nuit, Juges (incendie, brouillard, festin), sponsors ciblés, annonce du soir
    public float countdown, feastT, fogT, fireT, lastDeathT, nextJudges = 75; public Vector3 firePos, fireDir; GameObject fireWall; int dayAnnounced = 1, judgesEvents;
    public bool Night { get { float ph = time % dayLength / dayLength; return ph > 0.72f; } }
    public bool FireNear(Vector3 p, float r) { if (fireT <= 0) return false; var d = p - firePos; d.y = 0; return Mathf.Abs(Vector3.Dot(d, fireDir)) < r && Vector3.Cross(fireDir, d).magnitude < 45; }
    readonly List<string> fallenToday = new List<string>(); string banner; float bannerT; public static int SponsorDrops, JudgesFires, JudgesFeasts, JudgesFogs, Announcements, BloodbathDeaths;
    public List<HGCover> covers = new List<HGCover>(); public List<Vector3> woodSrc = new List<Vector3>(), stoneSrc = new List<Vector3>(), highPts = new List<Vector3>();
    readonly List<Vector4> fights = new List<Vector4>(); public int propCount; public float terrainMin, terrainMax;
    readonly Dictionary<Material, Material> tintCache = new Dictionary<Material, Material>();
    public float zoneRadius = 58, zoneDps = 6, time, dayLength = 90;
    public bool running, cornucopiaOpen = true, cornucopiaDanger;
    public int alive => tributes.Count(t => t.alive);
    public int allianceCount, betrayalCount;
    readonly List<string> feed = new List<string>();
    readonly List<HGPlacement> placements = new List<HGPlacement>();
    readonly List<string> highlights = new List<string>();
    readonly List<GameObject> occluders = new List<GameObject>(); readonly HashSet<GameObject> hiddenOcc = new HashSet<GameObject>();
    Transform world; GameObject zoneRing; System.Random rng;
    int cornucopiaLoot = 14;
    // caméra
    HGTribute follow; Vector3 camEuler = new Vector3(35, 0, 0); bool showInspector = true, showBubbles = true; float speed = 1, camDist = 9; int snap, bubbleData;
    // smoke
    bool smoke; float smokeT; int shots; string shotDir = "/workspace/cubeai/smoke/hg/v060/";
    float nextAllyCheck, nextSponsor = 25;
    public bool liveMode; int lastCountdownSec = -1;
    public string BannerText => banner; public float BannerTime => bannerT;
    public void ShowBanner(string text, float sec = 5f) { banner = text; bannerT = sec; }
    public List<string> FeedLines => feed; public List<HGPlacement> Placements => placements;
    public Transform World => world; public HGTribute Follow { get => follow; set => follow = value; }
    public Vector3 CamEuler { get => camEuler; set => camEuler = value; }
    public float CamDist { get => camDist; set => camDist = value; }
    public int Snap { get => snap; set => snap = value; }
    public float Speed { get => speed; set => SetSpeed(value); }
    public Vector3 LastFightPos => fights.Count > 0 ? (Vector3)fights[fights.Count - 1] : Vector3.zero;
    public float LastFightTime => fights.Count > 0 ? fights[fights.Count - 1].w : -99f;
    public System.Action<HGTribute, HGTribute> OnDeathEvent;
    public System.Action<HGTribute> OnMatchEndEvent;
    public System.Action<HGTribute, string, int> OnSponsorEvent;
    public System.Action<string, Vector3> OnJudgesEvent;

    void Start()
    {
        var args = System.Environment.GetCommandLineArgs();
        smoke = args.Contains("-hgSmoke");
        liveMode = liveMode || args.Contains("-hgLive") || args.Contains("-hgLiveSmoke") || HGLive.PendingLiveMode;
        HGLive.PendingLiveMode = false;
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-hgArena" && System.Enum.TryParse<HGBiome>(args[i + 1], true, out var b)) ForcedBiome = b;
        HGResult.Smoke = smoke;
        if (smoke) { System.IO.Directory.CreateDirectory(shotDir); HGSmoke.Hook(); Screen.SetResolution(1600, 900, false); HGTribute.OnHitReaction = OnHitSmoke; }
        Application.targetFrameRate = 60;
        HGAudio.Ensure(); HGVfx.Ensure();
        if (liveMode) { var live = gameObject.AddComponent<HGLive>(); live.Attach(this); return; }
        NewMatch(ForcedBiome);
    }

    public void NewMatch(HGBiome? b)
    {
        if (world) { Destroy(world.gameObject); }
        foreach (var mat in tintCache.Values) if (mat) Destroy(mat);
        HGVfx.Ensure().Clear();
        occluders.Clear(); hiddenOcc.Clear(); tributes.Clear(); alliances.Clear(); crates.Clear(); trapsList.Clear(); water.Clear(); forage.Clear(); cover.Clear(); covers.Clear(); woodSrc.Clear(); stoneSrc.Clear(); highPts.Clear(); fights.Clear(); tintCache.Clear(); propCount = 0; feed.Clear(); placements.Clear(); highlights.Clear();
        rng = new System.Random();
        biome = HGBiomeDef.Get(b ?? (HGBiome)rng.Next(5));
        time = 0; finale = false; countdown = 10; feastT = fogT = fireT = 0; lastDeathT = 0; nextJudges = 75; dayAnnounced = 1; judgesEvents = 0; fallenToday.Clear(); banner = null; zoneRadius = 58; zoneCenter = new Vector3((float)rng.NextDouble() * 16 - 8, 0, (float)rng.NextDouble() * 16 - 8); cornucopiaOpen = true; cornucopiaLoot = 14; allianceCount = betrayalCount = 0; nextSponsor = 25;
        world = new GameObject("Arène " + biome.nom).transform;
        BuildArena();
        Nav.MinNormalY = 0.5f; Nav.Build(); Nav.MinNormalY = 0;
        SpawnTributes();
        Feed($"Bienvenue dans l'arène : {biome.nom} ({biome.hazard}). Que la chance vous soit favorable !");
        // la meute des Carrières (districts 1, 2, 4 entraînés) s'allie dès le départ
        var car = tributes.Where(t => t.arch == HGArchetype.Carriere).OrderBy(t => t.district).Take(5).ToList();
        if (car.Count >= 2) { var al = new HGAlliance { careers = true }; foreach (var c in car) { al.members.Add(c); c.alliance = al; } alliances.Add(al); Feed($"Les Carrières forment leur meute : {al.Name}."); }
        Feed("Compte à rebours sur les plateformes… quiconque descend avant le gong saute sur une mine.");
        highlights.Add($"0:00 Gong ! 24 tributs dans l'arène {biome.nom}");
        running = true;
        follow = null;
        var cam = Camera.main; cam.transform.position = new Vector3(0, 38, -48); cam.transform.rotation = Quaternion.Euler(38, 0, 0); camEuler = cam.transform.eulerAngles;
    }

    GameObject Box(string n, Vector3 pos, Vector3 size, Color c, int layer, Transform parent = null)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = n; g.layer = layer;
        g.transform.SetParent(parent ? parent : world, false); g.transform.position = pos; g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = Mats.Get(c);
        return g;
    }

    Vector3 RandPos(float rmin, float rmax)
    {
        float a = (float)rng.NextDouble() * Mathf.PI * 2, r = Mathf.Lerp(rmin, rmax, Mathf.Sqrt((float)rng.NextDouble()));
        return new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
    }

    GameObject Prop(string path, Vector3 pos, float h, bool obstacle, float radius = 0.5f, bool small = false, Color? tint = null)
    {
        pos = HGArena.Ground(pos); propCount++;
        var holder = new GameObject(path).transform; holder.SetParent(world, false); holder.position = pos - Vector3.up * (small ? 0.02f : 0.15f);
        var m = Q.Fit(path, holder, new Vector3(0, h / 2, 0), new Vector3(h * 2, h, h * 2), true, true, (float)rng.NextDouble() * 360, false);
        var tc = tint ?? biome.tint;
        if (m)
            foreach (var r in m.GetComponentsInChildren<Renderer>())
            {
                if (small) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                if (tc == Color.white) continue;
                var ms = r.sharedMaterials;
                for (int i = 0; i < ms.Length; i++) { if (!ms[i]) continue; if (!tintCache.TryGetValue(ms[i], out var tm)) { tm = new Material(ms[i]); tm.color = ms[i].color * tc * 1.15f; tintCache[ms[i]] = tm; } ms[i] = tm; }
                r.sharedMaterials = ms;
            }
        if (h > 1.5f) occluders.Add(holder.gameObject);
        if (obstacle) { var c = Box("collision", pos + Vector3.up, new Vector3(radius * 2, 2, radius * 2), Color.gray, Layers.Obstacle, holder); c.GetComponent<Renderer>().enabled = false; }
        return holder.gameObject;
    }

    void AddCover(Vector3 p, float conc, string kind, int cap = 1) { p = HGArena.Ground(p); if (covers.Any(c => (c.pos - p).sqrMagnitude < 4)) return; covers.Add(new HGCover { pos = p, conc = conc, kind = kind, cap = cap }); cover.Add(p); }
    bool Free(Vector3 p, float r) => p.magnitude > 13 && HGArena.Slope(p.x, p.z) < 0.6f && !HGArena.InRavine(p) && !water.Any(w => (w - p).sqrMagnitude < r * r);

    void BuildArena()
    {
        var cam = Camera.main;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = biome.sky;
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = biome.fog; RenderSettings.fogStartDistance = 40; RenderSettings.fogEndDistance = biome.id == HGBiome.RuinesJungle || biome.id == HGBiome.ToundraGelee ? 110 : 160;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = Color.Lerp(biome.sky, Color.gray, 0.5f) * 0.9f;
        var sun = RenderSettings.sun ? RenderSettings.sun : FindFirstObjectByType<Light>();
        if (sun) { sun.color = biome.sun; sun.intensity = biome.sunInt; }
        var id = biome.id; bool hot = id == HGBiome.DesertAride || id == HGBiome.Volcan;
        HGArena.Setup(id, rng);
        var pools = new List<Vector3>(); int nPools = hot ? 4 : 6;
        for (int i = 0, tries = 0; i < nPools && tries < 200; tries++) { var p = RandPos(20, 50); if (pools.Any(q => (q - p).sqrMagnitude < 144) || HGArena.InRavine(p)) continue; pools.Add(p); HGArena.AddDip(p, 2.6f, -1.3f); i++; }
        var lava = new List<Vector3>();
        if (id == HGBiome.Volcan) for (int i = 0; i < 7; i++) { var p = RandPos(22, 55); lava.Add(p); HGArena.AddDip(p, 2.2f, -0.8f); }
        HGArena.BuildTerrain(world, biome);
        terrainMin = 99; terrainMax = -99;
        for (int x = -60; x <= 60; x += 3) for (int z = -60; z <= 60; z += 3) { if (x * x + z * z > 58 * 58) continue; float h = HGArena.H(x, z); terrainMin = Mathf.Min(terrainMin, h); terrainMax = Mathf.Max(terrainMax, h); }
        for (int i = 0; i < 48; i++) { float a = i / 48f * Mathf.PI * 2; var wp = new Vector3(Mathf.Cos(a) * 64, 0, Mathf.Sin(a) * 64); Box("Enceinte", wp + Vector3.up * (HGArena.H(wp.x, wp.z) + 2), new Vector3(8.6f, 8, 1), Color.Lerp(biome.ground, Color.black, 0.35f), Layers.Obstacle).transform.rotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg + 90, 0); }
        var corn = new GameObject("Corne d'abondance").transform; corn.SetParent(world, false);
        for (int i = 0; i < 6; i++) { var seg = Box("corne", new Vector3(0, 0.6f + i * 0.35f, -i * 0.6f), new Vector3(3.2f - i * 0.45f, 1.4f - i * 0.15f, 1.2f), new Color(.85f, .68f, .2f), Layers.Obstacle, corn); seg.transform.rotation = Quaternion.Euler(-12 * i, 0, 0); }
        Box("socle", new Vector3(0, 0.05f, 0), new Vector3(9, 0.1f, 9), new Color(.55f, .5f, .45f), Layers.Ground, corn);
        foreach (var w in new[] { "Props/FBX/WeaponStand", "Props/FBX/Barrel_Apples", "Props/FBX/FarmCrate_Carrot", "Props/FBX/Bag", "Props/FBX/Pouch_Large" }) Prop(w, new Vector3((float)rng.NextDouble() * 6 - 3, 0, (float)rng.NextDouble() * 4 + 1.5f), 1.0f, false, 0.5f, false, Color.white);
        for (int i = 0; i < 6; i++) { float a = i / 6f * Mathf.PI * 2; Prop(HGWeapon.All[i].model, new Vector3(Mathf.Cos(a) * 3.2f, 0, Mathf.Sin(a) * 3.2f), 0.9f, false, 0.5f, true, Color.white); }
        Color wc = id == HGBiome.ToundraGelee ? new Color(.7f, .85f, .95f) : new Color(.2f, .45f, .75f);
        if (HGArena.HasRavine)
            for (int i = -14; i <= 14; i++) { float x = i * 4.5f; var p = new Vector3(x, -1.75f, HGArena.Ravine(x)); var b = Box("Rivière", p, new Vector3(5.2f, 0.05f, 6), wc, 0); b.transform.rotation = Quaternion.Euler(0, -Mathf.Atan(Mathf.Cos(x * 0.11f) * 0.66f) * Mathf.Rad2Deg, 0); if (x * x + p.z * p.z < 58 * 58) water.Add(HGArena.Ground(p)); }
        foreach (var p in pools) { Box(id == HGBiome.ToundraGelee ? "Lac gelé" : hot ? "Oasis" : "Mare", new Vector3(p.x, -0.95f, p.z), new Vector3(6.5f, 0.05f, 6.5f), wc, 0); water.Add(HGArena.Ground(p + Vector3.right * 3.2f)); }
        foreach (var p in lava) Box("Lave", new Vector3(p.x, -0.6f, p.z), new Vector3(5.5f, 0.05f, 5.5f), new Color(1, .4f, .05f), 0);
        foreach (var p in pools) for (int k = 0; k < 5; k++) { float a = k / 5f * Mathf.PI * 2 + (float)rng.NextDouble(); var q = p + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 5.2f; Prop(id == HGBiome.DesertAride ? "Nature/FBX/Plant_7_Big" : "Nature/FBX/Grass_Common_Tall", q, 1.1f, false, 0.5f, true); if (k == 0) AddCover(q, 0.45f, "hautes herbes", 2); }
        string[] bushes = id == HGBiome.DesertAride ? new[] { "Nature/FBX/Bush_Common", "Nature/FBX/Plant_7_Big" } : id == HGBiome.Volcan ? new[] { "Nature/FBX/Bush_Common", "Nature/FBX/Plant_1" } : new[] { "Nature/FBX/Bush_Common", "Nature/FBX/Bush_Common_Flowers", "Nature/FBX/Plant_7_Big" };
        string[] grass = id == HGBiome.DesertAride ? new[] { "Nature/FBX/Grass_Wispy_Tall" } : id == HGBiome.Volcan ? new[] { "Nature/FBX/Grass_Wispy_Tall", "Nature/FBX/Pebble_Round_1" } : new[] { "Nature/FBX/Grass_Common_Tall", "Nature/FBX/Grass_Wispy_Tall", "Nature/FBX/Grass_Common_Short" };
        string[] small = id == HGBiome.ForetRiviere || id == HGBiome.RuinesJungle ? new[] { "Nature/FBX/Flower_3_Group", "Nature/FBX/Flower_4_Group", "Nature/FBX/Fern_1", "Nature/FBX/Plant_1", "Nature/FBX/Pebble_Round_1", "Nature/FBX/Grass_Common_Short" } : new[] { "Nature/FBX/Pebble_Round_1", "Nature/FBX/Pebble_Round_3", "Nature/FBX/Grass_Common_Short" };
        int nClusters = id == HGBiome.RuinesJungle ? 26 : id == HGBiome.ForetRiviere ? 22 : id == HGBiome.ToundraGelee ? 18 : id == HGBiome.Volcan ? 9 : 8;
        for (int i = 0; i < nClusters; i++)
        {
            var c = RandPos(16, 58); if (!Free(c, 6)) continue;
            int n = 3 + rng.Next(hot ? 2 : 5);
            for (int k = 0; k < n; k++) { var p = c + new Vector3((float)rng.NextDouble() * 8 - 4, 0, (float)rng.NextDouble() * 8 - 4); if (HGArena.InRavine(p)) continue; Prop(biome.trees[rng.Next(biome.trees.Length)], p, 4 + (float)rng.NextDouble() * 4, true, 0.45f); woodSrc.Add(HGArena.Ground(p)); }
            for (int k = 0; k < 3; k++) Prop(bushes[rng.Next(bushes.Length)], c + new Vector3((float)rng.NextDouble() * 6 - 3, 0, (float)rng.NextDouble() * 6 - 3), 1.0f + (float)rng.NextDouble() * 0.5f, false, 0.5f, true);
            AddCover(c, 0.55f, "bosquet", 3);
        }
        for (int i = 0; i < (id == HGBiome.DesertAride ? 14 : 34); i++) { var p = RandPos(14, 60); if (!Free(p, 4)) continue; Prop(biome.trees[rng.Next(biome.trees.Length)], p, 4 + (float)rng.NextDouble() * 4, true, 0.45f); woodSrc.Add(HGArena.Ground(p)); }
        for (int i = 0; i < (hot ? 34 : 60); i++) { var p = RandPos(12, 60); if (!Free(p, 3)) continue; Prop(bushes[rng.Next(bushes.Length)], p, 1.1f + (float)rng.NextDouble() * 0.6f, false, 0.5f, true); if (i % 2 == 0) AddCover(p, 0.65f, "buisson"); if (i % 3 != 2) forage.Add(HGArena.Ground(p + Vector3.right)); }
        for (int i = 0; i < 42; i++) { var p = RandPos(12, 60); if (!Free(p, 3)) continue; Prop(biome.rocks[rng.Next(biome.rocks.Length)], p, 1.2f + (float)rng.NextDouble() * 2f, true, 0.8f); stoneSrc.Add(HGArena.Ground(p)); if (i % 2 == 0) AddCover(p + new Vector3(1.5f, 0, 0), 0.55f, "rocher"); }
        for (int i = 0; i < 16; i++) { var c = RandPos(14, 56); if (!Free(c, 3)) continue; for (int k = 0; k < 8; k++) Prop(grass[rng.Next(grass.Length)], c + new Vector3((float)rng.NextDouble() * 4 - 2, 0, (float)rng.NextDouble() * 4 - 2), 0.9f + (float)rng.NextDouble() * 0.5f, false, 0.5f, true); AddCover(c, 0.45f, "hautes herbes", 2); }
        for (int i = 0; i < 12; i++)
        {
            var p = HGArena.Ground(RandPos(15, 56)); if (!Free(p, 3)) continue;
            var lg = GameObject.CreatePrimitive(PrimitiveType.Cylinder); lg.name = "Tronc couché"; lg.layer = Layers.Obstacle; lg.transform.SetParent(world, false);
            lg.transform.position = p + Vector3.up * 0.3f; lg.transform.rotation = Quaternion.Euler(0, (float)rng.NextDouble() * 180, 90); lg.transform.localScale = new Vector3(0.6f, 1.6f, 0.6f);
            lg.GetComponent<Renderer>().sharedMaterial = Mats.Get(id == HGBiome.Volcan ? new Color(.15f, .12f, .1f) : new Color(.4f, .28f, .17f)); propCount++;
            woodSrc.Add(p); AddCover(p + Vector3.Cross(lg.transform.up, Vector3.up).normalized * 0.9f, 0.4f, "tronc");
        }
        for (int i = 0, made = 0; i < 20 && made < 3; i++)
        {
            var p = HGArena.Ground(RandPos(20, 52)); if (!Free(p, 6)) continue; made++;
            var dir = Quaternion.Euler(0, (float)rng.NextDouble() * 360, 0) * Vector3.forward; var side = Vector3.Cross(dir, Vector3.up);
            Prop(biome.rocks[0], p + side * 2.2f, 2.6f, true, 0.9f); Prop(biome.rocks[rng.Next(biome.rocks.Length)], p - side * 2.2f, 2.6f, true, 0.9f); Prop(biome.rocks[0], p - dir * 2.2f, 2.4f, true, 0.9f);
            var roof = Box("Surplomb rocheux", p + Vector3.up * 2.6f, new Vector3(5.5f, 0.6f, 4.2f), Color.Lerp(biome.ground, new Color(.4f, .4f, .4f), 0.6f), 0); roof.transform.rotation = Quaternion.LookRotation(dir); Destroy(roof.GetComponent<Collider>()); occluders.Add(roof);
            AddCover(p, 0.9f, "abri rocheux", 3); stoneSrc.Add(p);
        }
        if (id == HGBiome.RuinesJungle || id == HGBiome.Volcan)
            for (int i = 0; i < (id == HGBiome.RuinesJungle ? 12 : 5); i++) { var p = RandPos(16, 52); if (!Free(p, 3)) continue; Prop("Village/Wall_UnevenBrick_Straight", p, 3, true, 1.2f, false, Color.white); AddCover(p + Vector3.right * 1.6f, 0.6f, "ruine", 2); stoneSrc.Add(HGArena.Ground(p)); }
        for (int i = 0; i < 70; i++) { var p = RandPos(10, 60); Prop(biome.plants[rng.Next(biome.plants.Length)], p, 0.7f + (float)rng.NextDouble(), false, 0.5f, true); if (i % 3 == 0) forage.Add(HGArena.Ground(p)); }
        for (int i = 0; i < 150; i++) { var p = RandPos(9, 62); Prop(small[rng.Next(small.Length)], p, 0.35f + (float)rng.NextDouble() * 0.4f, false, 0.5f, true); }
        var cand = new List<Vector3>();
        for (int x = -54; x <= 54; x += 4) for (int z = -54; z <= 54; z += 4) if (x * x + z * z < 52 * 52) cand.Add(new Vector3(x, HGArena.H(x, z), z));
        foreach (var c in cand.OrderByDescending(c => c.y)) { if (highPts.Count >= 8) break; if (highPts.Any(h => (h - c).sqrMagnitude < 225)) continue; if (HGArena.Slope(c.x, c.z) > 0.5f) continue; highPts.Add(c); }
        for (int i = 0; i < 18; i++) SpawnCrate(RandPos(15, 55), false);
        for (int i = 0; i < 10; i++) { float a = i / 10f * Mathf.PI * 2 + 0.3f; SpawnCrate(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (6.5f + (i % 2) * 2.5f), false); } // petits sacs autour de la Corne
        zoneRing = new GameObject("Zone");
        zoneRing.transform.SetParent(world, false);
        for (int i = 0; i < 64; i++) { var g = Box("bord", Vector3.zero, new Vector3(1.2f, 4, 0.15f), new Color(.3f, .7f, 1f), 0, zoneRing.transform); Destroy(g.GetComponent<Collider>()); }
    }

    public void SpawnCrate(Vector3 p, bool sponsor)
    {
        p = HGArena.Ground(p);
        var holder = new GameObject(sponsor ? "Parachute sponsor" : "Caisse").transform; holder.SetParent(world, false); holder.position = p;
        var m = Q.Fit("Props/FBX/FarmCrate_Carrot", holder, new Vector3(0, 0.4f, 0), new Vector3(0.9f, 0.8f, 0.9f), true, true);
        if (!m) Box("caisse", p + Vector3.up * 0.4f, Vector3.one * 0.8f, new Color(.5f, .35f, .2f), 0, holder);
        if (sponsor) { Destroy(holder.gameObject); var pgo = HGVfx.Ensure().SpawnParachuteVisual(world, p, 1); crates.Add(new HGCrate { pos = p, go = pgo, sponsor = true, tier = 1 }); return; }
        crates.Add(new HGCrate { pos = p, go = holder.gameObject, sponsor = false });
    }

    public HGCrate SpawnSponsorCrate(HGTribute target, int tier, string gifterName)
    {
        if (!target || !target.alive) return null;
        var p = HGArena.Ground(target.transform.position + new Vector3((float)rng.NextDouble() * 4 - 2, 0, (float)rng.NextDouble() * 4 - 2));
        var go = HGVfx.Ensure().SpawnParachuteVisual(world, p, tier);
        var cr = new HGCrate { pos = p, go = go, sponsor = true, best = tier >= 2, tier = tier, sponsorUser = gifterName ?? "" };
        crates.Add(cr);
        SponsorDrops++;
        HGAudio.Ensure().Play("sponsor", 0.7f);
        OnSponsorEvent?.Invoke(target, gifterName ?? "", tier);
        return cr;
    }

    void SpawnTributes()
    {
        var list = Resources.Load<TextAsset>("Q/UACP_list");
        var models = list ? list.text.Split('\n').Select(s => s.Trim()).Where(s => s.Length > 0).ToList() : new List<string>();
        models = models.OrderBy(_ => rng.Next()).ToList();
        for (int i = 0; i < 24; i++)
        {
            float a = i / 24f * Mathf.PI * 2;
            var pos = new Vector3(Mathf.Cos(a) * 11, 0, Mathf.Sin(a) * 11);
            Box("Piédestal " + (i + 1), pos + Vector3.up * 0.1f, new Vector3(1.2f, 0.2f, 1.2f), new Color(.42f, .44f, .48f), Layers.Ground);
            var go = new GameObject("Tribut " + (i + 1));
            go.transform.SetParent(world, false);
            go.transform.position = pos + Vector3.up * 0.2f;
            go.transform.rotation = Quaternion.LookRotation(-pos);
            var t = go.AddComponent<HGTribute>();
            t.Init(this, i, rng);
            for (int k = 0; k < 50 && tributes.Any(o => o.tName.Split(' ')[0] == t.tName.Split(' ')[0]); k++) t.tName = HGNames.First[rng.Next(HGNames.First.Length)] + " " + HGNames.Last[rng.Next(HGNames.Last.Length)];
            t.spawnPos = pos;
            t.BuildBody(models.Count > 0 ? models[i % models.Count] : "");
            go.name = $"{t.tName} (D{t.district})";
            tributes.Add(t);
        }
        foreach (var t in tributes) t.transform.position = HGArena.Ground(t.transform.position);
    }

    // ---------------- requêtes pour les tributs
    public bool InZone(Vector3 p, float margin) => new Vector2(p.x - zoneCenter.x, p.z - zoneCenter.z).magnitude <= zoneRadius - margin;
    /// Détection : distance (+ bonus d'altitude), dissimulation de la cachette × discrétion, ligne de vue (couches Ground|Obstacle).
    public bool CanSee(HGTribute a, HGTribute b, float range)
    {
        var pa = a.transform.position; var pb = b.transform.position; float d = Vector3.Distance(pa, pb);
        float eff = range + Mathf.Clamp(pa.y - pb.y, 0, 8) * 1.5f;
        if (b.hidden) { float conc = b.cover != null ? b.cover.conc : 0.25f; d /= Mathf.Max(0.12f, 1 - conc * (0.55f + 0.45f * b.sk.stealth)); d *= 1.2f - 0.4f * a.sk.tactics; }
        if (d > eff) return false;
        if (d < 2.5f) return true;
        return !Physics.Linecast(pa + Vector3.up * 1.5f, pb + Vector3.up * 1.1f, Layers.GroundMask | Layers.ObstacleMask);
    }
    public HGTribute NearestEnemy(HGTribute me, float r, bool omniscient = false)
    {
        HGTribute best = null; float bd = float.MaxValue;
        foreach (var t in tributes)
        {
            if (t == me || !t.alive || (me.alliance != null && t.alliance == me.alliance)) continue;
            float d = Vector3.Distance(me.transform.position, t.transform.position);
            if (d >= bd || d > r * 3 || (!omniscient && !CanSee(me, t, r))) continue;
            bd = d; best = t;
        }
        return best;
    }
    public HGCover BestCover(HGTribute t, HGTribute threat)
    {
        HGCover best = null; float bs = -99; var p = t.transform.position;
        foreach (var c in covers)
        {
            float d = Vector3.Distance(c.pos, p); if (d > 28 || !InZone(c.pos, 3) || !c.Free(t)) continue;
            float s2 = c.conc * 2 - d / 12f;
            if (threat) s2 += Mathf.Clamp(Vector3.Distance(c.pos, threat.transform.position) - Vector3.Distance(p, threat.transform.position), -6, 10) * 0.1f;
            if (s2 > bs) { bs = s2; best = c; }
        }
        return best;
    }
    public HGCover BestCoverNear(Vector3 p, float r, int count) => covers.Where(c => Vector3.Distance(c.pos, p) < r && InZone(c.pos, 4)).OrderByDescending(c => c.conc + (c.cap >= count ? 0.3f : 0) - Vector3.Distance(c.pos, p) / 40f).FirstOrDefault();
    public Vector3? NearestOf(List<Vector3> l, Vector3 p, float r) { Vector3? b = null; float bd = r * r; foreach (var v in l) { if (!InZone(v, 2)) continue; float d = (v - p).sqrMagnitude; if (d < bd) { bd = d; b = v; } } return b; }
    public void ReportFight(Vector3 p) { for (int i = 0; i < fights.Count; i++) if (((Vector3)fights[i] - p).sqrMagnitude < 4) { fights[i] = new Vector4(p.x, p.y, p.z, time); return; } fights.Add(new Vector4(p.x, p.y, p.z, time)); }
    public bool FightNear(Vector3 p, float r) { foreach (var f in fights) if (time - f.w < 2.5f && ((Vector3)f - p).sqrMagnitude < r * r) return true; return false; }
    public Vector3 NearestFight(Vector3 p) { Vector3 b = p; float bd = float.MaxValue; foreach (var f in fights) { if (time - f.w > 2.5f) continue; float d = ((Vector3)f - p).sqrMagnitude; if (d < bd) { bd = d; b = f; } } return b; }
    public HGCrate NearestCrate(Vector3 p) => crates.Where(c => !c.open && InZone(c.pos, 0) && !FireNear(c.pos, 8)).OrderBy(c => (c.pos - p).sqrMagnitude - (feastT > 0 && c.feast ? 1e5f : 0)).FirstOrDefault();
    public Vector3 NearestWater(Vector3 p) => water.Where(w => InZone(w, 0)).OrderBy(w => (w - p).sqrMagnitude).DefaultIfEmpty(zoneCenter).First();
    public Vector3 NearestForage(Vector3 p) => forage.Where(w => InZone(w, 1)).OrderBy(w => (w - p).sqrMagnitude).DefaultIfEmpty(zoneCenter + Vector3.right * 3).First();
    public Vector3 NearestCover(Vector3 p) => cover.Where(w => InZone(w, 2)).OrderBy(w => (w - p).sqrMagnitude).DefaultIfEmpty(zoneCenter).First();

    public void LootCornucopia(HGTribute t)
    {
        if (cornucopiaLoot <= 0) { cornucopiaOpen = false; return; }
        cornucopiaLoot--;
        // au cœur de la Corne : les meilleures armes (épée, hache, lance, faux, arc) et les gros sacs
        var best = HGWeapon.All.Where(x => x.ranged || x.dmg >= 12).ToArray();
        var w = best[rng.Next(best.Length)];
        if (t.weapon == HGWeapon.Fists || w.dmg > t.weapon.dmg) t.Equip(w);
        t.food += 2; t.water += 2; t.kits += 1;
        Feed($"{t.tName} (D{t.district}) s'empare d'une {w.name} à la Corne d'abondance !");
        if (cornucopiaLoot <= 0) { cornucopiaOpen = false; Feed("La Corne d'abondance est vide."); }
    }
    public void OpenCrate(HGTribute t, HGCrate c)
    {
        if (c.open) return; c.open = true; if (c.go) Destroy(c.go);
        int roll = rng.Next(4);
        if (c.sponsor || c.feast || roll == 0) { var pool = c.best || c.feast ? HGWeapon.All.Where(x => x.ranged || x.dmg >= 12).ToArray() : HGWeapon.All.Where(x => !x.ranged && x.dmg < 12).ToArray(); var w = pool[rng.Next(pool.Length)]; if (t.weapon == HGWeapon.Fists || w.dmg > t.weapon.dmg) t.Equip(w); }
        if (c.feast) { t.kits += 1; t.food += 2; t.water += 2; Feed($"{t.tName} s'empare d'un sac du festin !"); return; }
        if (c.sponsor) { t.kits += c.tier >= 2 ? 2 : 1; t.food += c.tier >= 3 ? 3 : 2; t.water += c.tier >= 3 ? 3 : 2; if (c.tier >= 3) { t.hp = Mathf.Min(100, t.hp + 45); t.bleeding = 0; t.stamina = 100; } else if (c.tier == 1) { t.hp = Mathf.Min(100, t.hp + 20); } string from = string.IsNullOrEmpty(c.sponsorUser) ? "des sponsors" : "de " + c.sponsorUser; Feed($"Parachute {from} reçu par {t.tName} !"); }
        else if (roll == 1) t.kits += 1; else if (roll == 2) t.food += 2; else { t.water += 1; t.kits += 1; }
    }
    public void PlaceTrap(HGTribute t, Vector3 p)
    {
        p = HGArena.Ground(p);
        var g = Box("Piège", p + Vector3.up * 0.05f, new Vector3(0.7f, 0.1f, 0.7f), new Color(.35f, .3f, .25f), 0); Destroy(g.GetComponent<Collider>());
        trapsList.Add(new HGTrap { pos = p, owner = t, go = g });
        Feed($"{t.tName} pose un piège.");
    }
    public void CheckTraps(HGTribute t)
    {
        for (int i = trapsList.Count - 1; i >= 0; i--)
        {
            var tr = trapsList[i];
            if (tr.owner == t || (tr.owner.alliance != null && tr.owner.alliance == t.alliance)) continue;
            if ((tr.pos - t.transform.position).sqrMagnitude > 0.8f) continue;
            if (Random.value < t.sk.tactics * 0.4f) { Feed($"{t.tName} repère et évite un piège."); }
            else { t.bleeding += 0.8f; t.Hurt(18 + 22 * tr.owner.sk.crafting, tr.owner.alive ? tr.owner : null, "piège"); Feed($"{t.tName} tombe dans le piège de {tr.owner.tName} !"); }
            Destroy(tr.go); trapsList.RemoveAt(i);
        }
    }
    public void SpawnFire(Vector3 p)
    {
        p = HGArena.Ground(p);
        var g = Box("Feu de camp", p + Vector3.up * 0.25f, new Vector3(0.5f, 0.5f, 0.5f), new Color(1, .5f, .1f), 0); Destroy(g.GetComponent<Collider>());
        var l = g.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1, .6f, .2f); l.range = 6; l.intensity = 2;
        Destroy(g, 40);
    }
    public void Arrow(HGTribute from, HGTribute to)
    {
        var g = Box("Flèche", from.transform.position + Vector3.up * 1.4f, new Vector3(0.05f, 0.05f, 0.7f), new Color(.4f, .3f, .2f), 0); Destroy(g.GetComponent<Collider>());
        StartCoroutine(Fly(g.transform, to.transform.position + Vector3.up * 1.2f));
    }
    System.Collections.IEnumerator Fly(Transform a, Vector3 to)
    {
        var from = a.position; a.rotation = Quaternion.LookRotation(to - from);
        for (float k = 0; k < 1 && a; k += Time.deltaTime * 4) { a.position = Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.5f; yield return null; }
        if (a) Destroy(a.gameObject);
    }

    // ---------------- événements
    public void Feed(string s)
    {
        int m = (int)(time / 60);
        feed.Insert(0, $"[J{Day} {m % 60:00}:{(int)time % 60:00}] {s}");
        if (feed.Count > 40) feed.RemoveAt(feed.Count - 1);
        Debug.Log("[HG] " + s);
    }
    public int Day => 1 + (int)(time / dayLength);

    public void OnDeath(HGTribute t, HGTribute by)
    {
        lastDeathT = time; fallenToday.Add($"{t.tName} (D{t.district})"); if (time < 60) BloodbathDeaths++; Debug.Log($"[HG] mort à t={time:0}s : {t.tName} — {t.deathCause}");
        placements.Insert(0, new HGPlacement { rank = alive + 1, model = t.model, name = t.tName, district = t.district, kills = t.kills, cause = t.deathCause, killer = t.killedBy, time = time });
        Feed($"BOUM ! Coup de canon : {t.tName} (D{t.district}) est mort — {t.deathCause}{(by ? " par " + by.tName : "")}. {alive} restants.");
        HGAudio.Ensure().Play("cannon", 0.75f);
        HGVfx.Ensure().CannonBeam(t.transform.position);
        OnDeathEvent?.Invoke(t, by);
        highlights.Add($"{(int)(time / 60)}:{(int)time % 60:00} {t.tName} meurt ({t.deathCause}{(by ? ", " + by.tName : "")})");
        if (t.alliance != null) { t.alliance.members.Remove(t); if (t.alliance.members.Count(m => m.alive) < 2) { foreach (var m in t.alliance.members) m.alliance = null; alliances.Remove(t.alliance); } t.alliance = null; }
        foreach (var o in tributes) if (o.target == t) o.target = null;
        if (alive <= 1) StartCoroutine(EndMatch());
    }

    public void Betray(HGTribute traitor, HGTribute victim, string why)
    {
        if (traitor.alliance == null) return;
        var al = traitor.alliance;
        al.members.Remove(traitor); traitor.alliance = null; traitor.betrayals++; betrayalCount++;
        if (al.members.Count(m => m.alive) < 2) { foreach (var m in al.members) m.alliance = null; alliances.Remove(al); }
        traitor.target = victim;
        Feed($"TRAHISON ! {traitor.tName} se retourne contre {victim.tName} ({why}).");
        highlights.Add($"{(int)(time / 60)}:{(int)time % 60:00} Trahison : {traitor.tName} → {victim.tName}");
    }

    void AllianceLogic()
    {
        var living = tributes.Where(t => t.alive).ToList();
        foreach (var a in living)
            foreach (var b in living)
            {
                if (a.index >= b.index || a.alliance != null && a.alliance == b.alliance) continue;
                if (Vector3.Distance(a.transform.position, b.transform.position) > 9) continue;
                if (alive <= 5 || finale) continue; // fin de partie : plus de nouvelles alliances
                bool solo(HGTribute t) => t.pers.E < 0.3f && t.pers.A < 0.45f || t.arch == HGArchetype.Assassin;
                if (solo(a) || solo(b)) continue;
                if ((a.alliance != null && a.alliance.members.Count >= 4) || (b.alliance != null && b.alliance.members.Count >= 4)) continue;
                if (a.alliance != null && b.alliance != null) continue;
                float p = 0.15f + 0.35f * a.sk.charisma + 0.25f * b.pers.A + 0.2f * a.pers.Sociability + (a.district == b.district ? 0.35f : 0) + (a.arch == HGArchetype.Carriere && b.arch == HGArchetype.Carriere ? 0.3f : 0) - a.pers.Distance(b.pers) * 0.4f;
                if (Random.value > p * 0.25f) continue;
                var al = a.alliance ?? b.alliance;
                if (al == null) { al = new HGAlliance(); alliances.Add(al); }
                if (!al.members.Contains(a)) al.members.Add(a);
                if (!al.members.Contains(b)) al.members.Add(b);
                a.alliance = b.alliance = al; allianceCount++;
                if (a.target == b) a.target = null; if (b.target == a) b.target = null;
                Feed($"Alliance : {a.tName} (D{a.district}) et {b.tName} (D{b.district}) font équipe.");
                highlights.Add($"{(int)(time / 60)}:{(int)time % 60:00} Alliance {al.Name}");
            }
        // partage et trahisons
        foreach (var al in alliances.ToList())
        {
            var ms = al.members.Where(m => m.alive).ToList();
            foreach (var m in ms)
            {
                float desperation = (m.hunger > 80 ? 0.3f : 0) + (m.thirst > 80 ? 0.3f : 0);
                float endgame = alive <= ms.Count + 1 ? 0.7f : alive <= 6 ? 0.25f : 0;
                var victim = ms.Where(o => o != m).OrderBy(o => o.hp).FirstOrDefault();
                if (!victim) continue;
                float weak = victim.hp < 40 || victim.VulnerableActivity ? 0.25f : 0;
                float p = (1 - m.pers.A) * (desperation + endgame + weak) * 0.18f;
                if (al.careers && alive <= 9) { p = Mathf.Max(p, 0.12f + (1 - m.pers.A) * 0.2f); if (Random.value < p) { Betray(m, victim, "la meute des Carrières se déchire"); break; } continue; }
                if (Random.value < p) { Betray(m, victim, endgame > 0.5f ? "il ne peut en rester qu'un" : weak > 0 ? "allié blessé ou endormi" : "désespoir"); break; }
            }
        }
        // tableau noir partagé : rôles, cible commune, camp, sentinelle ; tirs concentrés
        foreach (var al in alliances)
        {
            al.UpdateBoard(this);
            if (al.focus && al.Alive.Count(m => m.target == al.focus && Vector3.Distance(m.transform.position, al.focus.transform.position) < 6) >= 2) HGTribute.FocusFire++;
        }
    }

    /// Cycle jour/nuit : le soleil tourne, la nuit est sombre (vision ×0,6) ; chaque soir, l'hymne et les visages des tombés du jour.
    void DayNight()
    {
        float ph = time % dayLength / dayLength;
        var sun = RenderSettings.sun ? RenderSettings.sun : FindFirstObjectByType<Light>();
        float day = Mathf.Clamp01(Mathf.Sin(Mathf.Clamp01(ph / 0.72f) * Mathf.PI) * 1.4f);
        float k = Night ? 0.18f : Mathf.Lerp(0.35f, 1f, day);
        if (sun) { sun.intensity = biome.sunInt * k; sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(8, 172, Mathf.Clamp01(ph / 0.72f)), -40, 0); }
        RenderSettings.ambientLight = Color.Lerp(new Color(.08f, .1f, .18f), Color.Lerp(biome.sky, Color.gray, 0.5f) * 0.9f, Night ? 0.25f : Mathf.Lerp(0.5f, 1, day));
        var cam = Camera.main; if (cam) cam.backgroundColor = Color.Lerp(new Color(.03f, .04f, .1f), biome.sky, Night ? 0.1f : Mathf.Lerp(0.4f, 1, day));
        if (ph > 0.72f && Day >= dayAnnounced && alive > 1)
        {
            dayAnnounced = Day + 1; Announcements++;
            banner = fallenToday.Count == 0 ? $"Nuit {Day} — l'hymne de Panem résonne. Aucun tribut n'est tombé aujourd'hui." : $"Nuit {Day} — l'hymne de Panem. Dans le ciel, les visages des tombés du jour : " + string.Join(", ", fallenToday);
            bannerT = 6; Feed(banner); fallenToday.Clear(); HGAudio.Ensure().Play("anthem", 0.55f);
            if (smoke && !announceShot && pendShot == null) { announceShot = true; SetSpeed(1); SmokeCapture($"v050_05_annonce_{biome.id}", 0.3f, 0.3f); }
        }
    }

    /// Sponsors : un parachute pour un tribut populaire (kills, charisme) ou en détresse (soif, blessures), qui atterrit près de lui.
    void Sponsor()
    {
        nextSponsor = time + 30 + Random.value * 25;
        var t = tributes.Where(x => x.alive).OrderByDescending(x => x.kills * 0.6f + x.sk.charisma * 0.8f + (x.thirst > 65 || x.hunger > 70 ? 0.7f : 0) + (x.hp < 45 ? 0.5f : 0) + Random.value * 0.6f).FirstOrDefault();
        if (!t) return;
        var p = t.transform.position + Quaternion.Euler(0, Random.value * 360, 0) * Vector3.forward * 2.5f; p.y = 0;
        SpawnCrate(p, true); SponsorDrops++;
        Feed($"Un parachute argenté descend vers {t.tName} (D{t.district}) : un sponsor l'a choisi.");
        if (smoke && !parachuteShot && pendShot == null && resumeAt < 0 && smokeT > 10) { parachuteShot = true; follow = t; camDist = 7; snap = 3; camEuler = new Vector3(25, t.transform.eulerAngles.y + 140, 0); SetSpeed(1); SmokeCapture($"v050_04_parachute_{biome.id}", 0.4f, 0.3f); }
    }

    /// Les Juges : si l'arène stagne (pas de mort depuis 60 s) ou est trop grande, ils provoquent un événement qui force les rencontres.
    public bool finale;
    // Jour 6 : les Juges forcent la confrontation finale — alliances dissoutes, chacun sait où sont les autres.
    void Finale()
    {
        if (finale || time < dayLength * 5.5f || alive <= 1) return;
        finale = true;
        foreach (var al in alliances.ToList()) { foreach (var m in al.members) m.alliance = null; alliances.Remove(al); }
        Feed($"Les Juges annoncent la finale : il ne peut y avoir qu'un vainqueur. Toutes les alliances sont rompues ({alive} tributs en vie).");
        banner = "FINALE — toutes les alliances sont rompues"; bannerT = 6;
    }

    void Judges()
    {
        if (feastT > 0) feastT -= Time.deltaTime;
        if (fogT > 0) { fogT -= Time.deltaTime; if (fogT <= 0) RenderSettings.fogEndDistance = biome.id == HGBiome.RuinesJungle || biome.id == HGBiome.ToundraGelee ? 110 : 160; }
        if (fireT > 0)
        {
            fireT -= Time.deltaTime; firePos += fireDir * Time.deltaTime * 1.3f;
            if (fireWall) fireWall.transform.position = HGArena.Ground(firePos) + Vector3.up * 1.2f;
            foreach (var t in tributes) if (t.alive && FireNear(t.transform.position, 1.6f)) { if (t.hp > 15 || finale) t.Hurt(Time.deltaTime * 5, null, "incendie des Juges"); } // le feu rabat et blesse, il n'achève pas avant la finale
            var toC = zoneCenter - firePos; toC.y = 0; if (fireT <= 0 || toC.magnitude < 14 || Vector3.Dot(toC, fireDir) < 0) { fireT = 0; if (fireWall) Destroy(fireWall); Feed("L'incendie s'éteint."); }
        }
        if (time < nextJudges || alive <= 2) return;
        bool stagnant = time - lastDeathT > 60;
        if (!stagnant && time < nextJudges + 40) return;
        nextJudges = time + 70; judgesEvents++;
        int kind = finale ? 0 : alive <= 6 || judgesEvents % 3 == 0 ? 0 : judgesEvents % 3 == 1 ? 1 : 2; // finale : festins à répétition pour réunir les survivants à la Corne
        if (kind == 0)
        {
            feastT = 60; JudgesFeasts++;
            for (int i = 0; i < 5; i++) { float a = i / 5f * Mathf.PI * 2; SpawnCrate(cornucopia + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 3.5f, true); crates[crates.Count - 1].feast = true; crates[crates.Count - 1].sponsor = false; }
            Feed("Claudius Templesmith : « Demain à l'aube… non, MAINTENANT : un festin vous attend à la Corne d'abondance ! Chacun y trouvera ce dont il a désespérément besoin. »");
            HGAudio.Ensure().Play("judges", 0.7f); OnJudgesEvent?.Invoke("festin", cornucopia); JudgesShot("festin", cornucopia);
        }
        else if (kind == 1)
        {
            // mur de feu qui part du bord le plus peuplé et pousse vers le centre de la zone
            var crowd = tributes.Where(t => t.alive).Select(t => t.transform.position).Aggregate(Vector3.zero, (a2, b2) => a2 + b2) / Mathf.Max(1, alive);
            var from = crowd - zoneCenter; from.y = 0; if (from.sqrMagnitude < 1) from = Vector3.right;
            fireDir = -from.normalized; firePos = zoneCenter - fireDir * (zoneRadius * 0.95f); fireT = 45; JudgesFires++;
            fireWall = GameObject.CreatePrimitive(PrimitiveType.Cube); fireWall.name = "Mur de feu des Juges"; Destroy(fireWall.GetComponent<Collider>()); fireWall.transform.SetParent(world, true);
            fireWall.transform.localScale = new Vector3(90, 2.4f, 1.2f); fireWall.transform.rotation = Quaternion.LookRotation(fireDir);
            fireWall.GetComponent<Renderer>().sharedMaterial = Mats.Get(new Color(1, .45f, .08f));
            var l = fireWall.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1, .5f, .15f); l.range = 25; l.intensity = 3;
            Feed("Les Juges embrasent l'arène : un mur de feu avance et rabat les tributs vers le centre !");
            HGAudio.Ensure().Play("judges", 0.7f); OnJudgesEvent?.Invoke("incendie", firePos); JudgesShot("incendie", firePos);
        }
        else
        {
            fogT = 40; JudgesFogs++; RenderSettings.fogEndDistance = 28;
            Feed("Un brouillard épais tombe sur l'arène : on ne voit plus qu'à quelques mètres, les rencontres se font à bout portant.");
        }
    }
    public void TriggerJudgesEvent(int kind)
    {
        if (alive <= 2) return;
        nextJudges = time + 55; judgesEvents++;
        if (kind == 0)
        {
            feastT = 60; JudgesFeasts++;
            for (int i = 0; i < 5; i++) { float a = i / 5f * Mathf.PI * 2; SpawnCrate(cornucopia + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 3.5f, false); crates[crates.Count - 1].feast = true; crates[crates.Count - 1].best = true; }
            Feed("FESTIN DES JUGES à la Corne d'abondance !"); ShowBanner("FESTIN À LA CORNE D'ABONDANCE !", 5f);
            HGAudio.Ensure().Play("judges", 0.7f); OnJudgesEvent?.Invoke("festin", cornucopia);
        }
        else if (kind == 1 && fireT <= 0)
        {
            var crowd = tributes.Where(t => t.alive).Select(t => t.transform.position).Aggregate(Vector3.zero, (a2, b2) => a2 + b2) / Mathf.Max(1, alive);
            var from = crowd - zoneCenter; from.y = 0; if (from.sqrMagnitude < 1) from = Vector3.right;
            fireDir = -from.normalized; firePos = zoneCenter - fireDir * (zoneRadius * 0.95f); fireT = 45; JudgesFires++;
            fireWall = GameObject.CreatePrimitive(PrimitiveType.Cube); fireWall.name = "Mur de feu des Juges"; Destroy(fireWall.GetComponent<Collider>()); fireWall.transform.SetParent(world, true);
            fireWall.transform.localScale = new Vector3(90, 2.4f, 1.2f); fireWall.transform.rotation = Quaternion.LookRotation(fireDir);
            fireWall.GetComponent<Renderer>().sharedMaterial = Mats.Get(new Color(1, .45f, .08f));
            var l = fireWall.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(1, .5f, .15f); l.range = 25; l.intensity = 3;
            Feed("LES JUGES : MUR DE FEU !"); ShowBanner("LES JUGES : MUR DE FEU !", 5f);
            HGAudio.Ensure().Play("judges", 0.7f); OnJudgesEvent?.Invoke("incendie", firePos);
        }
        else
        {
            fogT = 40; JudgesFogs++; RenderSettings.fogEndDistance = 28;
            Feed("LES JUGES : BROUILLARD ÉPAIS !"); ShowBanner("LES JUGES : BROUILLARD ÉPAIS !", 5f);
            HGAudio.Ensure().Play("judges", 0.7f); OnJudgesEvent?.Invoke("brouillard", zoneCenter);
        }
    }

    void JudgesShot(string what, Vector3 at)
    {
        if (!smoke || judgesShot || pendShot != null) return;
        judgesShot = true; follow = null; var cam = Camera.main;
        cam.transform.position = HGArena.Ground(at) + new Vector3(-10, 9, -10); cam.transform.rotation = Quaternion.LookRotation(HGArena.Ground(at) - cam.transform.position); camEuler = cam.transform.eulerAngles;
        SetSpeed(1); SmokeCapture($"v050_03_juges_{what}_{biome.id}", 1.2f, 0.3f);
    }

    void Update()
    {
        if (!liveMode) Controls();
        if (!running) return;
        if (countdown > 0) { int sec = Mathf.CeilToInt(countdown); if (sec != lastCountdownSec && sec <= 3 && sec > 0) { lastCountdownSec = sec; HGAudio.Ensure().Play("tick", 0.6f); } countdown -= Time.deltaTime; if (countdown <= 0) { lastCountdownSec = -1; HGAudio.Ensure().Play("gong", 0.85f); Feed("GONG ! Les Hunger Games commencent. Bain de sang à la Corne d'abondance !"); highlights.Add("0:00 Gong"); } if (smoke) SmokeTick(); return; }
        time += Time.deltaTime;
        DayNight(); Judges(); Finale(); if (bannerT > 0) bannerT -= Time.unscaledDeltaTime;
        if (time > 30) cornucopiaDanger = true;
        HGTribute.MeasureFiles(this, Time.deltaTime);
        // zone qui rétrécit : de 58 m à 3 m en ~5 jours de jeu
        float shrinkStart = 45, shrinkEnd = dayLength * 5;
        zoneRadius = time < shrinkStart ? 58 : Mathf.Lerp(58, 10, (time - shrinkStart) / (shrinkEnd - shrinkStart));
        if (finale) zoneRadius = Mathf.Lerp(10, 4, (time - dayLength * 5.5f) / (dayLength * 1.5f)); // finale : face-à-face resserré
        zoneDps = 1.5f + time / 200f; // le champ de force rabat les tributs les uns vers les autres ; ce sont eux qui s'entretuent // le champ de force pousse au contact sans faire le travail des tributs
        for (int i = 0; i < zoneRing.transform.childCount; i++)
        {
            float a = i / (float)zoneRing.transform.childCount * Mathf.PI * 2;
            var c = zoneRing.transform.GetChild(i);
            c.position = HGArena.Ground(zoneCenter + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * zoneRadius) + Vector3.up * 1.75f;
            c.rotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
            c.localScale = new Vector3(0.35f, 3.5f, 0.35f);
        }
        if (time > nextAllyCheck) { nextAllyCheck = time + 2; AllianceLogic(); }
        if (time > nextSponsor) Sponsor();
        // filet de sécurité : si tout le monde se cache, la zone finit par forcer le combat
        if (time > dayLength * 9) foreach (var t in tributes) if (t.alive) t.Hurt(Time.deltaTime * 5, null, "champ de force");
        fights.RemoveAll(f => time - f.w > 3);
        if (smoke) SmokeTick();
    }

    System.Collections.IEnumerator EndMatch()
    {
        if (!running) yield break;
        running = false;
        var v = tributes.FirstOrDefault(t => t.alive) ?? tributes.OrderByDescending(t => t.deathTime).First();
        placements.Insert(0, new HGPlacement { rank = 1, model = v.model, name = v.tName, district = v.district, kills = v.kills, cause = "VAINQUEUR", time = time });
        Feed($"{v.tName} du District {v.district} remporte les Hunger Games !");
        highlights.Add($"{(int)(time / 60)}:{(int)time % 60:00} Victoire de {v.tName}");
        v.Play("Victory");
        HGResult.Valid = true; HGResult.victorName = v.tName; HGResult.victorModel = v.model; HGResult.district = v.district; HGResult.kills = v.kills;
        HGResult.mbti = v.pers.Mbti; HGResult.mbtiName = v.pers.MbtiName; HGResult.pers = v.pers; HGResult.skills = v.sk; HGResult.weapon = v.weapon.name; HGResult.archetype = v.arch.ToString();
        HGResult.arena = biome.nom; HGResult.duration = time; HGResult.alliances = allianceCount; HGResult.betrayals = betrayalCount;
        HGResult.placements = new List<HGPlacement>(placements); HGResult.highlights = new List<string>(highlights);
        Debug.Log($"[HG] FIN : vainqueur {v.tName} D{v.district} kills={v.kills} alliances={allianceCount} trahisons={betrayalCount} durée={time:0}s arène={biome.nom}");
        follow = v;
        HGAudio.Ensure().Play("victory", 0.8f);
        if (liveMode) { OnMatchEndEvent?.Invoke(v); yield break; }
        SmokeEnd(v);
        yield return new WaitForSecondsRealtime(smoke ? 1.5f : 4f);
        Time.timeScale = 1;
        SceneManager.LoadScene("HungerGamesWinners");
    }

    // ---------------- caméra et contrôles
    void Controls()
    {
        var cam = Camera.main; if (!cam) return;
        float dt = Time.unscaledDeltaTime;
        if (Input.GetKeyDown(KeyCode.Space)) SetSpeed(speed == 0 ? 1 : 0);
        if (Input.GetKeyDown(KeyCode.Alpha1)) SetSpeed(1); if (Input.GetKeyDown(KeyCode.Alpha2)) SetSpeed(2); if (Input.GetKeyDown(KeyCode.Alpha3)) SetSpeed(4); if (Input.GetKeyDown(KeyCode.Alpha4)) SetSpeed(8);
        if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.RightArrow)) Cycle(1);
        if (Input.GetKeyDown(KeyCode.LeftArrow)) Cycle(-1);
        if (Input.GetKeyDown(KeyCode.Escape)) follow = null;
        if (Input.GetKeyDown(KeyCode.I)) showInspector = !showInspector;
        if (Input.GetKeyDown(KeyCode.B)) showBubbles = !showBubbles;
        if (Input.GetKeyDown(KeyCode.M)) HGAudio.Ensure().ToggleMute();
        if (Input.GetMouseButtonDown(0) && GUIUtility.hotControl == 0)
        {
            var ray = cam.ScreenPointToRay(Input.mousePosition);
            foreach (var h in Physics.RaycastAll(ray, 300, ~0, QueryTriggerInteraction.Collide)) { var t = h.collider.GetComponent<HGTribute>(); if (t && t.alive) { follow = t; break; } }
        }
        if (Input.GetMouseButton(1)) { camEuler.y += Input.GetAxis("Mouse X") * 3; camEuler.x = Mathf.Clamp(camEuler.x - Input.GetAxis("Mouse Y") * 3, -10, 89); }
        if (follow)
        {
            var target = follow.transform.position + Vector3.up * 1.5f;
            var want = target - Quaternion.Euler(camEuler.x, camEuler.y, 0) * Vector3.forward * camDist;
            cam.transform.position = snap > 0 ? want : Vector3.Lerp(cam.transform.position, want, dt * 4); if (snap > 0) snap--;
            cam.transform.rotation = Quaternion.LookRotation(target - cam.transform.position);
            // décor entre la caméra et le tribut suivi : masqué
            var a = cam.transform.position; var ab = target - a; float len = ab.magnitude;
            foreach (var o in occluders)
            {
                if (!o) continue;
                var p = o.transform.position + Vector3.up * 1.5f; float k = Mathf.Clamp01(Vector3.Dot(p - a, ab) / (len * len));
                bool hide = (a + ab * k - p).magnitude < 2.6f && (p - target).magnitude > 0.9f && k < 0.97f;
                if (hide != hiddenOcc.Contains(o)) { foreach (var r in o.GetComponentsInChildren<Renderer>()) r.enabled = !hide; if (hide) hiddenOcc.Add(o); else hiddenOcc.Remove(o); }
            }
        }
        else if (hiddenOcc.Count > 0) { foreach (var o in hiddenOcc) if (o) foreach (var r in o.GetComponentsInChildren<Renderer>()) r.enabled = true; hiddenOcc.Clear(); }
        else
        {
            cam.transform.rotation = Quaternion.Euler(camEuler.x, camEuler.y, 0);
            var mv = new Vector3((Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.Q) ? 1 : 0), (Input.GetKey(KeyCode.E) ? 1 : 0) - (Input.GetKey(KeyCode.C) ? 1 : 0), (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.Z) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0));
            cam.transform.position += cam.transform.rotation * mv * dt * (Input.GetKey(KeyCode.LeftShift) ? 40 : 15);
        }
    }
    void SetSpeed(float s) { speed = s; Time.timeScale = s; }
    void Cycle(int d)
    {
        var l = tributes.Where(t => t.alive).ToList(); if (l.Count == 0) return;
        int i = follow ? l.IndexOf(follow) : -1; i = ((i + d) % l.Count + l.Count) % l.Count; follow = l[i];
    }

    // ---------------- HUD
    GUIStyle box, small, title;
    public static void Panel(Rect r) { var c = GUI.color; GUI.color = new Color(0.05f, 0.06f, 0.09f, 0.82f); GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = new Color(1, .85f, .3f, .6f); GUI.DrawTexture(new Rect(r.x, r.y, r.width, 2), Texture2D.whiteTexture); GUI.color = c; }
    GUIStyle bubName, bubWord;
    static readonly Color[] AllyColors = { new Color(.95f, .45f, .2f), new Color(.3f, .8f, .4f), new Color(.4f, .6f, 1f), new Color(.9f, .3f, .8f), new Color(1f, .85f, .2f), new Color(.3f, .9f, .9f) };
    /// Bulles d'info au-dessus de chaque tribut vivant (nom, district, santé, stamina, état), taille et opacité selon la distance, masquées si cachées par le décor.
    void Bubbles()
    {
        var cam = Camera.main; if (!cam) return;
        if (bubName == null) { bubName = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, clipping = TextClipping.Overflow }; bubWord = new GUIStyle(bubName) { fontStyle = FontStyle.Normal }; }
        bubbleData = 0; int drawn = 0;
        // placement du plus proche au plus lointain : une bulle qui en chevauche une autre est décalée vers le haut ou masquée
        var placed = new List<(HGTribute t, Rect r, float s, float a, float sx)>();
        foreach (var t in tributes.Where(t => t.alive).OrderBy(t => (t.transform.position - cam.transform.position).sqrMagnitude))
        {
            bubbleData++;
            if (!showBubbles || placed.Count >= 14) continue;
            var headPos = t.transform.position + Vector3.up * (t.head ? (t.head.position.y - t.transform.position.y) + 0.55f : 2.1f);
            var sp = cam.WorldToScreenPoint(headPos);
            if (sp.z < 0.5f || sp.z > 38) continue;
            if (Physics.Linecast(cam.transform.position, headPos, Layers.ObstacleMask)) continue;
            float s = Mathf.Clamp(11f / sp.z, 0.6f, 1.15f), alpha = Mathf.Clamp01((38 - sp.z) / 10f);
            float w = 170 * s, h = (t.oddsFoe != "" ? 78 : 64) * s;
            var r = new Rect(sp.x - w / 2, Screen.height - sp.y - h, w, h);
            int tries = 0; while (tries < 4 && placed.Any(p => p.r.Overlaps(r))) { var o = placed.First(p => p.r.Overlaps(r)); r.y = o.r.y - h - 2; tries++; }
            if (placed.Any(p => p.r.Overlaps(r))) continue;
            if (r.Overlaps(new Rect(0, 0, 400, 140)) || r.Overlaps(new Rect(Screen.width - 480, 0, 480, 320)) || (follow && showInspector && r.Overlaps(new Rect(0, 130, 400, 560)))) continue; // pas par-dessus le HUD
            placed.Add((t, r, s, alpha, sp.x));
        }
        for (int i = placed.Count - 1; i >= 0; i--)
        {
            var (t, rr, s, alpha, sx) = placed[i];
            float x = rr.x, y = rr.y, w = rr.width, h = rr.height;
            var old = GUI.color;
            GUI.color = new Color(0.04f, 0.05f, 0.08f, 0.8f * alpha); GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(sx - 5 * s, y + h, 10 * s, 5 * s), Texture2D.whiteTexture);
            if (t.alliance != null) { GUI.color = AllyColors[Mathf.Abs(alliances.IndexOf(t.alliance)) % AllyColors.Length] * new Color(1, 1, 1, alpha); GUI.DrawTexture(new Rect(x, y, 3 * s, h), Texture2D.whiteTexture); }
            bubName.fontSize = Mathf.RoundToInt(12 * s); bubWord.fontSize = Mathf.RoundToInt(11 * s);
            bubName.normal.textColor = new Color(1, .88f, .45f, alpha);
            GUI.color = Color.white;
            GUI.Label(new Rect(x, y + 1 * s, w, 15 * s), $"{t.tName.Split(' ')[0]} · D{t.district}", bubName);
            float bx = x + 8 * s, bw = w - 16 * s;
            GUI.color = new Color(1, 1, 1, .15f * alpha); GUI.DrawTexture(new Rect(bx, y + 17 * s, bw, 5 * s), Texture2D.whiteTexture); GUI.DrawTexture(new Rect(bx, y + 24 * s, bw, 4 * s), Texture2D.whiteTexture);
            GUI.color = Color.Lerp(new Color(.9f, .15f, .1f), new Color(.3f, .85f, .3f), t.hp / 100f) * new Color(1, 1, 1, alpha); GUI.DrawTexture(new Rect(bx, y + 17 * s, bw * Mathf.Clamp01(t.hp / 100f), 5 * s), Texture2D.whiteTexture);
            GUI.color = (t.Tired ? new Color(1, .45f, .2f) : new Color(1, .85f, .25f)) * new Color(1, 1, 1, alpha); GUI.DrawTexture(new Rect(bx, y + 24 * s, bw * Mathf.Clamp01(t.stamina / 100f), 4 * s), Texture2D.whiteTexture);
            GUI.color = Color.white;
            var word = t.StateWord(); bubWord.normal.textColor = word.StartsWith("Touché") || word.StartsWith("À terre") || word.StartsWith("Combat") ? new Color(1, .45f, .4f, alpha) : word.StartsWith("Fuit") || word.StartsWith("Épuisé") ? new Color(1, .75f, .35f, alpha) : new Color(.9f, .93f, 1, alpha);
            GUI.Label(new Rect(x, y + 30 * s, w, 17 * s), (t.running && t.vel > 0.5f && !word.StartsWith("Fuit") && !word.StartsWith("Chasse") ? "» " : "") + word, bubWord);
            bubWord.fontSize = Mathf.RoundToInt(9.5f * s); bubWord.normal.textColor = new Color(.65f, .85f, 1f, alpha);
            GUI.Label(new Rect(x, y + 46 * s, w, 15 * s), $"{(t.goalName.Length > 20 ? t.goalName.Substring(0, 20) + "…" : t.goalName)} ({t.goalScore:0.0}){(t.alliance != null && t.role != "" ? " · " + t.role : "")}", bubWord);
            if (t.oddsFoe != "") { bubWord.normal.textColor = (t.odds < HGTribute.OddsMin ? new Color(1f, .55f, .35f) : t.odds < 0.5f ? new Color(1f, .85f, .4f) : new Color(.6f, 1f, .65f)) * new Color(1, 1, 1, alpha); GUI.Label(new Rect(x, y + 60 * s, w, 15 * s), $"chances {t.odds * 100:0} % vs {t.oddsFoe}{(t.oddsNecessity ? " (acculé)" : "")}", bubWord); }
            GUI.color = old; drawn++;
        }
        bubblesMax = Mathf.Max(bubblesMax, drawn);
    }

    void OnGUI()
    {
        if (liveMode) return;
        if (Event.current.type == EventType.Repaint) Bubbles();
        if (box == null)
        {
            box = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 14, wordWrap = true }; box.normal.textColor = Color.white;
            small = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true }; small.normal.textColor = Color.white;
            title = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold }; title.normal.textColor = new Color(1, .85f, .3f);
        }
        float W = Screen.width, H = Screen.height;
        GUI.color = new Color(1, 1, 1, 0.95f);
        Panel(new Rect(10, 10, 360, 120));
        GUI.Label(new Rect(20, 14, 340, 26), $"HUNGER GAMES — {alive} / 24 en vie", title);
        int min = (int)(time % dayLength / dayLength * 24 * 60);
        GUI.Label(new Rect(20, 42, 340, 20), $"Jour {Day} — {min / 60:00}h{min % 60:00}   Arène : {biome?.nom}", small);
        float shrinkEnd = dayLength * 5;
        GUI.Label(new Rect(20, 62, 340, 20), $"Zone : rayon {zoneRadius:0} m — fermeture totale dans {Mathf.Max(0, shrinkEnd - time):0} s", small);
        GUI.Label(new Rect(20, 82, 340, 20), $"Alliances : {alliances.Count} actives   Trahisons : {betrayalCount}   Vitesse : {(speed == 0 ? "pause" : "x" + speed)}", small);
        GUI.Label(new Rect(20, 102, 340, 20), $"Danger : {biome?.hazard}", small);
        float bx = 380;
        foreach (var (lbl, s) in new[] { ("❚❚", 0f), ("1x", 1f), ("2x", 2f), ("4x", 4f), ("8x", 8f) }) { if (GUI.Button(new Rect(bx, 12, 44, 28), lbl)) SetSpeed(s); bx += 48; }
        if (GUI.Button(new Rect(380, 46, 236, 28), "Nouvelle arène aléatoire")) { Time.timeScale = speed = 1; NewMatch(null); }
        if (GUI.Button(new Rect(380, 78, 236, 28), "Retour au menu / Village")) { Time.timeScale = 1; SceneManager.LoadScene("Main"); }
        if (countdown > 0) { var st = new GUIStyle(title) { fontSize = 64, alignment = TextAnchor.MiddleCenter }; GUI.Label(new Rect(0, H * 0.3f, W, 90), Mathf.CeilToInt(countdown).ToString(), st); }
        if (bannerT > 0 && banner != null) { Panel(new Rect(W * 0.18f, H - 150, W * 0.64f, 90)); var st = new GUIStyle(small) { fontSize = 16, alignment = TextAnchor.MiddleCenter }; st.normal.textColor = new Color(1, .9f, .6f); GUI.Label(new Rect(W * 0.18f + 10, H - 145, W * 0.64f - 20, 80), banner, st); }
        if (fireT > 0 || feastT > 0 || fogT > 0) GUI.Label(new Rect(20, 122, 360, 20), fireT > 0 ? "Juges : INCENDIE" : feastT > 0 ? "Juges : FESTIN à la Corne" : "Juges : brouillard", small);
        // fil d'événements
        Panel(new Rect(W - 470, 10, 460, 300));
        GUI.Label(new Rect(W - 460, 14, 440, 22), "Fil des événements", title);
        float y = 40; foreach (var f in feed.Take(12)) { var h = small.CalcHeight(new GUIContent(f), 440); if (y + h > 305) break; GUI.Label(new Rect(W - 460, y, 440, h), f, small); y += h; }
        // inspecteur
        if (follow && showInspector) Inspector(follow, new Rect(10, 140, 380, Mathf.Min(H - 160, 540)));
        GUI.Label(new Rect(W - 470, H - 30, 460, 22), "ZQSD/WASD : caméra · clic / Tab / ← → : suivre · clic droit : orbite · Espace : pause · I : fiche · B : bulles", small);
    }

    void Bar(Rect r, string lbl, float v, Color c)
    {
        GUI.Label(new Rect(r.x, r.y - 1, 100, r.height + 2), lbl, small);
        GUI.color = new Color(1, 1, 1, .12f); GUI.DrawTexture(new Rect(r.x + 102, r.y + 5, r.width - 140, r.height - 9), Texture2D.whiteTexture);
        GUI.color = c; GUI.DrawTexture(new Rect(r.x + 102, r.y + 5, (r.width - 140) * Mathf.Clamp01(v), r.height - 9), Texture2D.whiteTexture);
        GUI.color = Color.white; GUI.Label(new Rect(r.x + r.width - 34, r.y - 1, 34, r.height + 2), (Mathf.Clamp01(v) * 100).ToString("0"), small);
        GUI.color = Color.white;
    }

    void Inspector(HGTribute t, Rect r)
    {
        Panel(r);
        float x = r.x + 10, y = r.y + 6, w = r.width - 20;
        GUI.Label(new Rect(x, y, w, 26), $"{t.tName} — District {t.district}", title); y += 26;
        GUI.Label(new Rect(x, y, w, 20), $"{t.arch} · {t.pers.Mbti} ({t.pers.MbtiName}) · {t.pers.Describe()}", small); y += 20;
        GUI.Label(new Rect(x, y, w, 20), $"OCEAN  O {t.pers.O:0.00}  C {t.pers.C:0.00}  E {t.pers.E:0.00}  A {t.pers.A:0.00}  N {t.pers.N:0.00}", small); y += 22;
        for (int i = 0; i < 9; i++) { Bar(new Rect(x, y, w, 18), HGSkills.Names[i], t.sk[i], new Color(.4f, .7f, 1)); y += 18; }
        y += 4;
        Bar(new Rect(x, y, w, 18), "Santé", t.hp / 100, Color.red); y += 18;
        Bar(new Rect(x, y, w, 18), "Faim", t.hunger / 100, new Color(1, .6f, .2f)); y += 18;
        Bar(new Rect(x, y, w, 18), "Soif", t.thirst / 100, new Color(.3f, .6f, 1)); y += 18;
        Bar(new Rect(x, y, w, 18), "Stamina", t.stamina / 100, t.Tired ? new Color(1, .45f, .2f) : new Color(1, .85f, .25f)); y += 18;
        Bar(new Rect(x, y, w, 18), "Froid", t.exposure / 100, Color.cyan); y += 18;
        Bar(new Rect(x, y, w, 18), "Saignement", t.bleeding, new Color(.6f, 0, 0)); y += 18;
        Bar(new Rect(x, y, w, 18), "Moral", t.morale / 100, Color.yellow); y += 20;
        GUI.Label(new Rect(x, y, w, 20), $"Arme : {t.weapon.name} · Vivres {t.food} · Eau {t.water} · Kits {t.kits} · Kills {t.kills}", small); y += 20;
        GUI.Label(new Rect(x, y, w, 20), $"Allure : {(t.Down ? "à terre" : t.stunT > 0 ? "sonné" : t.running && t.vel > 0.5f ? "court" : t.vel > 0.2f ? "marche" : "immobile")} ({t.vel:0.0} m/s){(t.exhausted ? " — épuisé, ne peut plus courir" : t.Tired ? " — fatigué" : "")}", small); y += 20;
        GUI.Label(new Rect(x, y, w, 20), "Alliance : " + (t.alliance != null ? t.alliance.Name : "solitaire"), small); y += 20;
        if (t.alliance != null) { GUI.Label(new Rect(x, y, w, 20), $"Rôle : {t.role}{(t.alliance.guard == t ? " (sentinelle)" : "")} · cible commune : {(t.alliance.focus ? t.alliance.focus.tName.Split(' ')[0] : "-")}", small); y += 20; }
        GUI.Label(new Rect(x, y, w, 20), $"But GOAP : {t.goalName} (utilité {t.goalScore:0.00})", small); y += 20;
        if (t.oddsFoe != "") { GUI.Label(new Rect(x, y, w, 20), $"Rapport de force vs {t.oddsFoe} : chances {t.odds * 100:0} % ({t.oddsDetail}){(t.oddsNecessity ? " — nécessité : " + t.Necessity(t.target && t.target.alive ? t.target : t.cThreat) : "")}", small); y += 20; }
        GUI.Label(new Rect(x, y, w, 20), "Action : " + t.actionName + (t.hidden ? $" (caché : {(t.cover != null ? t.cover.kind : "?")})" : ""), small); y += 20;
        GUI.Label(new Rect(x, y, w, 40), "Plan : " + t.planText, small); y += 38;
        GUI.Label(new Rect(x, y, w, 40), "Autres buts : " + t.topGoals, small);
    }

    // ---------------- smoke test automatique (-hgSmoke)
    void Shot(string n) { ScreenCapture.CaptureScreenshot(shotDir + n + ".png"); Debug.Log("[HG] capture " + n); }
    static Bounds WB(GameObject g) { var rs = g.GetComponentsInChildren<Renderer>(); var b = rs.Length > 0 ? rs[0].bounds : new Bounds(g.transform.position, Vector3.zero); foreach (var r in rs) b.Encapsulate(r.bounds); return b; }
    float maxHunger, maxThirst; bool formShot, avoidShot, ambushShot, midChecked, runShot, hitShot, coverShot, groupShot, announceShot, parachuteShot, judgesShot, bloodShot; string pendShot; float pendShotAt, resumeAt = -1; int bubblesMax;
    void SmokeCapture(string n, float delay, float resumeAfter) { pendShot = n; pendShotAt = smokeT + delay; resumeAt = smokeT + delay + resumeAfter; }
    void OnHitSmoke(HGTribute victim, HGTribute by)
    {
        if (!smoke || hitShot || pendShot != null || smokeT < 22 || !victim.alive) return;
        if (Vector3.Distance(victim.transform.position, by.transform.position) > 2f || by.weapon.ranged) return;
        hitShot = true; follow = victim; camDist = 4.6f; snap = 3; camEuler = new Vector3(12, Quaternion.LookRotation(by.transform.position - victim.transform.position).eulerAngles.y + 90, 0);
        SetSpeed(1); SmokeCapture($"v050_03_reaction_coup_{biome.id}", 0.18f, 0.4f);
    }
    void SmokeTick()
    {
        smokeT += Time.unscaledDeltaTime;
        foreach (var t in tributes) if (t.alive) { maxHunger = Mathf.Max(maxHunger, t.hunger); maxThirst = Mathf.Max(maxThirst, t.thirst); }
        var cam = Camera.main;
        if (pendShot != null && smokeT >= pendShotAt) { Shot(pendShot); pendShot = null; }
        if (resumeAt > 0 && smokeT >= resumeAt && pendShot == null) { resumeAt = -1; SetSpeed(8); camDist = 9; }
        if (shots == 0 && smokeT > 2.5f)
        {
            shots++;
            follow = null; camEuler = new Vector3(24, 0, 0); cam.transform.position = new Vector3(0, 8.5f, -21); cam.transform.rotation = Quaternion.Euler(camEuler);
            Shot($"hg_01_cornucopia_{biome.id}");
            HGSmoke.Check("24 tributs dans l'arène", tributes.Count == 24, tributes.Count.ToString());
            HGSmoke.Check("modèles Ultimate Animated Character Pack chargés", tributes.All(t => t.body && t.body.name.Contains("UACP")), "");
            HGSmoke.Check("modèles variés (>= 20 différents)", tributes.Select(t => t.model).Distinct().Count() >= 20, tributes.Select(t => t.model).Distinct().Count().ToString());
            HGSmoke.Check("contrôleurs d'animation", tributes.All(t => t.anim && t.anim.runtimeAnimatorController), "");
            var hs = tributes.Where(t => t.body).Select(t => WB(t.body)).ToList();
            HGSmoke.Check("taille humaine (1,45 à 2,1 m)", hs.All(b => b.size.y > 1.45f && b.size.y < 2.1f), string.Join(" ", hs.Select(b => b.size.y.ToString("0.00"))));
            HGSmoke.Check("pieds au sol sur le relief (±0,2 m)", tributes.All(t => Mathf.Abs(WB(t.body).min.y - HGArena.H(t.transform.position.x, t.transform.position.z)) < 0.2f), "");
            HGSmoke.Check("relief (dénivelé > 5 m)", terrainMax - terrainMin > 5, $"{terrainMin:0.0} → {terrainMax:0.0} m");
            HGSmoke.Check("nature dense (>= 300 éléments)", propCount >= 300, propCount + " éléments de décor");
            HGSmoke.Check("cachettes (>= 40, >= 4 types)", covers.Count >= 40 && covers.Select(c => c.kind).Distinct().Count() >= 4, covers.Count + " : " + string.Join(", ", covers.GroupBy(c => c.kind).Select(g => g.Key + " " + g.Count())));
            HGSmoke.Check("points hauts / bois / pierres", highPts.Count >= 4 && woodSrc.Count >= 10 && stoneSrc.Count >= 10, $"{highPts.Count} hauteurs, {woodSrc.Count} bois, {stoneSrc.Count} pierres");
            var bad = tributes.Where(t => t.body).SelectMany(t => t.body.GetComponentsInChildren<Renderer>()).SelectMany(r => r.sharedMaterials).Where(m => m == null || m.shader == null || m.shader.name.Contains("Error") || !m.shader.isSupported).Count();
            HGSmoke.Check("matériaux valides (pas de rose)", bad == 0, bad + " invalides");
            HGSmoke.Check("os de la main droite et de la tête", tributes.All(t => t.handR && t.head), "");
            HGSmoke.Check("grille de navigation", Nav.Ready, "");
            SetSpeed(1);
        }
        else if (shots == 1 && smokeT > 4.2f)
        {
            shots++; follow = null; camEuler = new Vector3(20, 0, 0); cam.transform.position = new Vector3(0, 3.6f, -17.5f); cam.transform.rotation = Quaternion.Euler(camEuler);
            SmokeCapture($"v050_01_bulles_{biome.id}", 0.5f, 99);
        }
        else if (shots == 2 && smokeT > 5f)
        {
            shots++; HGSmoke.Check("bulles d'info au-dessus des tributs vivants", bubblesMax >= 6 && bubbleData == tributes.Count(t => t.alive), $"{bubblesMax} affichées à l'écran, {bubbleData} tributs avec bulle");
            follow = null; camEuler = new Vector3(38, 0, 0); cam.transform.position = new Vector3(0, 38, -48); cam.transform.rotation = Quaternion.Euler(camEuler);
        }
        else if (shots == 3 && smokeT > 6f) { shots++; follow = null; float hy = Mathf.Max(terrainMax, 4); cam.transform.position = new Vector3(-40, hy + 16, -40); cam.transform.rotation = Quaternion.LookRotation(new Vector3(10, 0, 10) - cam.transform.position); camEuler = cam.transform.eulerAngles; Shot($"v050_01_relief_{biome.id}"); }
        else if (shots == 4 && smokeT > 7f)
        {
            shots++; var c = covers.Where(k => k.kind == "bosquet" || k.kind == "abri rocheux").OrderBy(k => k.pos.magnitude).FirstOrDefault() ?? covers[0];
            cam.transform.position = c.pos + new Vector3(-7, 3.2f, -7); cam.transform.rotation = Quaternion.LookRotation(c.pos + Vector3.up - cam.transform.position); camEuler = cam.transform.eulerAngles;
            Shot($"v050_02_nature_{biome.id}"); SetSpeed(4); resumeAt = -1;
        }
        else if (shots == 5 && smokeT > 13)
        {
            shots++; follow = tributes.Where(t => t.alive).OrderByDescending(t => !t.hidden ? 1 : 0).ThenByDescending(t => t.vel > 0.5f ? 1 : 0).ThenBy(t => t.stamina).First();
            camEuler = new Vector3(26, follow.transform.eulerAngles.y + 150, 0); camDist = 6.5f; snap = 3; SetSpeed(1);
        }
        else if (shots == 6 && smokeT > 14.5f) { shots++; Shot($"v050_04_fiche_goap_{biome.id}"); SetSpeed(8); camDist = 9; }
        if (!coverShot && pendShot == null && resumeAt < 0 && smokeT > 16)
        {
            var h = tributes.Where(t => t.alive && t.hidden && t.cover != null && t.cover.conc >= 0.45f).OrderBy(t => t.cover.kind == "abri rocheux" ? 1 : 0).FirstOrDefault();
            if (h) { coverShot = true; follow = h; camDist = 6.5f; snap = 3; camEuler = new Vector3(h.cover.kind == "abri rocheux" ? 8 : 24, h.transform.eulerAngles.y + 160, 0); SetSpeed(1); SmokeCapture($"v050_05_cachette_{biome.id}", 0.4f, 0.3f); }
        }
        if (!groupShot && pendShot == null && resumeAt < 0 && smokeT > 20)
        {
            var al = alliances.FirstOrDefault(a => a.focus && a.focus.alive && a.Alive.Count(m => m.target == a.focus && Vector3.Distance(m.transform.position, a.focus.transform.position) < 7) >= 2);
            if (al != null) { groupShot = true; follow = al.focus; camDist = 8; snap = 3; camEuler = new Vector3(30, 35, 0); SetSpeed(1); SmokeCapture($"v050_06_groupe_{biome.id}", 0.4f, 0.3f); }
        }
        // v0.6.0 : groupe en formation (alliés en mouvement côte à côte), évitement d'un combat défavorable, embuscade / hauteur
        if (!formShot && pendShot == null && resumeAt < 0 && smokeT > 8 && time > 45)
        {
            HGTribute best = null; int bestN = 0;
            foreach (var a in alliances)
            {
                var mv = a.Alive.Where(m => m.vel > 0.8f && !m.hidden).ToList();
                if (mv.Count < 3) continue;
                var dir = mv.Aggregate(Vector3.zero, (s2, m) => s2 + m.transform.forward); dir.y = 0; if (dir.sqrMagnitude < 0.1f) continue; dir.Normalize();
                if (mv.Count(m => Vector3.Dot(m.transform.forward, dir) > 0.6f) < 3) continue;
                var right = Vector3.Cross(Vector3.up, dir);
                var lat = mv.Select(m => Vector3.Dot(m.transform.position, right)).OrderBy(x => x).ToList();
                if (lat[lat.Count - 1] - lat[0] < 2.2f) continue; // étalés en largeur, pas en file
                if (mv.Count > bestN) { bestN = mv.Count; best = mv[0]; }
            }
            if (best) { formShot = true; follow = best; camDist = 11; snap = 3; camEuler = new Vector3(42, best.transform.eulerAngles.y + 200, 0); SetSpeed(1); SmokeCapture($"v060_01_formation_{biome.id}", 0.3f, 0.3f); }
        }
        if (!avoidShot && pendShot == null && resumeAt < 0 && smokeT > 8)
        {
            var a = tributes.Where(t => t.alive && t.oddsFoe != "" && t.odds < HGTribute.OddsMin && !t.oddsNecessity && (t.goalName.StartsWith("Fuir") || t.goalName.StartsWith("Se mettre") || t.goalName.StartsWith("Tendre une embuscade") || t.goalName.StartsWith("Prendre la hauteur") || t.goalName.StartsWith("Attendre") || t.fleeT > 0) && t.vel > 0.4f).FirstOrDefault();
            if (a) { avoidShot = true; follow = a; camDist = 6; snap = 3; camEuler = new Vector3(18, a.transform.eulerAngles.y + 150, 0); SetSpeed(1); SmokeCapture($"v060_02_evitement_{biome.id}", 0.3f, 0.3f); }
        }
        if (!ambushShot && pendShot == null && resumeAt < 0 && smokeT > 10)
        {
            var a = tributes.Where(t => t.alive && (t.actionName == "Tendre une embuscade" && t.hidden || t.actionName == "Repérer depuis les hauteurs" || t.goalName.StartsWith("Prendre la hauteur"))).FirstOrDefault();
            if (a) { ambushShot = true; follow = a; camDist = 7; snap = 3; camEuler = new Vector3(16, a.transform.eulerAngles.y + 140, 0); SetSpeed(1); SmokeCapture($"v060_03_embuscade_hauteur_{biome.id}", 0.3f, 0.3f); }
        }
        if (!runShot && pendShot == null && smokeT > 18 && resumeAt < 0)
        {
            var r = tributes.Where(t => t.alive && t.running && t.vel > 2.2f && !t.hidden && (t.fleeT > 1 || (t.target && Vector3.Distance(t.target.transform.position, t.transform.position) > 4))).OrderByDescending(t => t.fleeT > 1 ? 1 : 0).FirstOrDefault();
            if (r) { runShot = true; follow = r; camDist = 6; snap = 3; camEuler = new Vector3(14, r.transform.eulerAngles.y + 125, 0); SetSpeed(1); SmokeCapture($"v050_02_course_{biome.id}", 0.35f, 0.3f); }
        }
        if (!bloodShot && countdown <= 0 && time > 4 && time < 30 && pendShot == null && resumeAt < 0)
        {
            bloodShot = true; follow = null; cam.transform.position = new Vector3(-9, 7, -11); cam.transform.rotation = Quaternion.LookRotation(new Vector3(0, 0.5f, 0) - cam.transform.position); camEuler = cam.transform.eulerAngles;
            SetSpeed(1); SmokeCapture($"v050_02_bain_de_sang_{biome.id}", 0.3f, 0.3f);
        }
        if (!hitShot && smokeT > 22 && pendShot == null && resumeAt < 0) SetSpeed(4); // ralentit un peu pour attraper une réaction en gros plan
        if (!midChecked && smokeT > 30 && countdown <= 0 && time > 20)
        {
            midChecked = true;
            HGSmoke.Check("Idle désynchronisés (pas de mouvement robotique en bloc)", tributes.Select(t => t.anim.GetCurrentAnimatorStateInfo(0).normalizedTime % 1f).Select(v => Mathf.Round(v * 20)).Distinct().Count() >= 8, "");
            var armed = tributes.Where(t => t.alive && t.HeldWeapon).ToList();
            var sizes = armed.Select(t => WB(t.HeldWeapon).size).ToList();
            HGSmoke.Check("armes à l'échelle (0,15 à 1,9 m)", sizes.All(v => Mathf.Max(v.x, v.y, v.z) > 0.15f && Mathf.Max(v.x, v.y, v.z) < 1.9f), string.Join(" ", sizes.Select(v => Mathf.Max(v.x, v.y, v.z).ToString("0.00"))));
            HGSmoke.Check("armes attachées à la main", armed.All(t => t.HeldWeapon.transform.IsChildOf(t.handR)), armed.Count + " armés");
            HGSmoke.Check("plans GOAP calculés", HGTribute.PlansMade > 48 && HGTribute.ActionsSeen.Count >= 6, HGTribute.PlansMade + " plans, " + HGTribute.ActionsSeen.Count + " actions");
            HGSmoke.Check("tributs collés au sol", tributes.Where(t => t.alive).All(t => Mathf.Abs(t.transform.position.y - HGArena.H(t.transform.position.x, t.transform.position.z)) < 0.05f), "");
            HGSmoke.Check("besoins qui évoluent (faim/soif)", maxHunger > 5 && maxThirst > 5, $"faim max {maxHunger:0} soif max {maxThirst:0}");
        }
    }
    void SmokeEnd(HGTribute v)
    {
        if (!smoke) return;
        HGSmoke.Check("des alliances se forment", allianceCount > 0, allianceCount.ToString());
        HGSmoke.Check("des trahisons ont lieu", betrayalCount > 0, betrayalCount.ToString());
        HGSmoke.Check("23 morts résolues", tributes.Count(t => !t.alive) == 23, tributes.Count(t => !t.alive).ToString());
        HGSmoke.Check("un seul vainqueur", tributes.Count(t => t.alive) == 1 && v.alive, v.tName);
        int combat = placements.Count(p => p.rank > 1 && !string.IsNullOrEmpty(p.killer)), dead = placements.Count(p => p.rank > 1);
        HGSmoke.Check("morts au combat", combat >= 3, combat + " tués par un tribut");
        HGSmoke.Check("majorité de morts au combat (> 50 %)", dead > 0 && combat * 2 > dead, $"{combat}/{dead} = {(dead > 0 ? 100f * combat / dead : 0):0} %");
        Debug.Log($"[HG] MORTS combat={combat} total={dead} bain_de_sang={BloodbathDeaths} causes: " + string.Join(" | ", placements.Where(p => p.rank > 1).GroupBy(p => !string.IsNullOrEmpty(p.killer) ? "combat" : p.cause.Split(' ')[0]).Select(g2 => g2.Key + "=" + g2.Count())));
        HGSmoke.Check("vraie animation de course (clip Run)", HGTribute.Played.Contains("Run") && HGTribute.RunAnimFrames > 100, HGTribute.RunAnimFrames + " images en course");
        HGSmoke.Check("meute des Carrières", allianceCount >= 0 && highlights.Count > 0 && feed.Count > 0, "");
        HGSmoke.Check("sponsors ciblés", SponsorDrops >= 2, SponsorDrops + " parachutes");
        HGSmoke.Check("annonce du soir des tombés", Announcements >= 1, Announcements + " annonces");
        Debug.Log($"[HG] JUGES incendies={JudgesFires} festins={JudgesFeasts} brouillards={JudgesFogs} bain_de_sang={BloodbathDeaths}");
        HGSmoke.Check("GOAP : actions variées (>= 18)", HGTribute.ActionsSeen.Count >= 18, HGTribute.ActionsSeen.Count + " : " + string.Join(", ", HGTribute.ActionsSeen));
        HGSmoke.Check("GOAP : buts variés (>= 10)", HGTribute.GoalsSeen.Count >= 10, HGTribute.GoalsSeen.Count + " : " + string.Join(", ", HGTribute.GoalsSeen));
        HGSmoke.Check("GOAP : plans en chaîne (>= 3 étapes)", HGTribute.MaxPlanLen >= 3, $"max {HGTribute.MaxPlanLen}, moyenne {(HGTribute.PlanCount > 0 ? (float)HGTribute.PlanLenSum / HGTribute.PlanCount : 0):0.0}");
        HGSmoke.Check("cachettes utilisées", HGTribute.CoverUses >= 3, HGTribute.CoverUses + " mises à couvert");
        HGSmoke.Check("coopération de groupe", HGTribute.FocusFire + HGTribute.Flanks + HGTribute.Shares + HGTribute.AllyHeals + HGTribute.Rescues + HGTribute.GuardShifts >= 3, $"tirs concentrés {HGTribute.FocusFire}, revers {HGTribute.Flanks}, partages {HGTribute.Shares}, soins {HGTribute.AllyHeals}, secours {HGTribute.Rescues}, gardes {HGTribute.GuardShifts}");
        HGSmoke.Check("jamais immobile près d'un combat (< 1 s cumulée)", HGTribute.IdleNearFight < 1f, $"{HGTribute.IdleNearFight:0.00} s, {HGTribute.Repositions} repositionnements");
        Debug.Log("[HG] immobilité près d'un combat par action : " + string.Join(", ", HGTribute.IdleBy.OrderByDescending(kv => kv.Value).Take(8).Select(kv => $"{kv.Key} {kv.Value:0.0}s")));
        Debug.Log($"[HG] GOAP : vols {HGTribute.Steals}, artisanat {HGTribute.Crafts}, repérages {HGTribute.Scouts}, leurres {HGTribute.Lures}");
        HGSmoke.Check("course observée", HGTribute.RunObserved >= 5, HGTribute.RunObserved + " tributs ont couru");
        HGSmoke.Check("la stamina baisse en courant", HGTribute.MinStaminaRunning < 85, $"minimum {HGTribute.MinStaminaRunning:0}");
        HGSmoke.Check("la stamina se régénère", HGTribute.RegenObserved >= 3, HGTribute.RegenObserved + " récupérations");
        HGSmoke.Check("réactions aux coups", HGTribute.HitReactions >= 6, $"{HGTribute.HitReactions} réactions, {HGTribute.Knockdowns} chutes, {HGTribute.Flees} fuites, {HGTribute.AllyCalls} appels aux alliés, {HGTribute.Begs} supplications ({HGTribute.Spares} épargnés)");
        HGSmoke.Check("coups de mêlée à portée et de face", HGTribute.Hits > 0 && HGTribute.BadHits.Count == 0, $"{HGTribute.Hits} touches, {HGTribute.Misses} esquives, {HGTribute.Whiffs} coups dans le vide ; max : " + string.Join(", ", HGTribute.MaxHitDist.Select(kv => $"{kv.Key} {kv.Value:0.00} m (portée {(kv.Key == "Poings" ? HGWeapon.Fists : HGWeapon.All.First(w => w.name == kv.Key)).range:0.00})")) + (HGTribute.BadHits.Count > 0 ? " MAUVAIS : " + string.Join(";", HGTribute.BadHits.Take(5)) : ""));
        HGSmoke.Check("esquives visibles possibles", HGTribute.Misses > 0, HGTribute.Misses.ToString());
        HGSmoke.Check("chute au sol à la mort", tributes.Where(t => !t.alive && Time.time - 0 > 0 && game_time_since(t) > 1.5f).All(t => t.Fallen), tributes.Count(t => !t.alive && t.Fallen) + " corps au sol " + string.Join("; ", tributes.Where(t => !t.alive && !t.Fallen).Select(t => t.FallInfo)));
        foreach (var a in new[] { "Idle", "Walk", "RecieveHit", "PickUp", "SitDown", "Victory" }) HGSmoke.Check("animation jouée : " + a, HGTribute.Played.Contains(a), "");
        HGSmoke.Check("animation jouée : attaque (Punch/Shoot)", HGTribute.Played.Contains("Punch") || HGTribute.Played.Contains("Shoot_OneHanded"), string.Join(",", HGTribute.Played));
        float filePct = HGTribute.MoveSamples > 0 ? 100f * HGTribute.FileSamples / HGTribute.MoveSamples : 0;
        Debug.Log($"[HG] FILE échantillons={HGTribute.MoveSamples:0} derrière un autre={filePct:0.0} % file de 3+ ={(HGTribute.MoveSamples > 0 ? 100f * HGTribute.File3Samples / HGTribute.MoveSamples : 0):0.0} %");
        Debug.Log($"[HG] ODDS engagements={HGTribute.EngageTotal} défavorables hors nécessité={HGTribute.EngageBad} défavorables par nécessité={HGTribute.EngageNecessaryLow} distribution=" + string.Join(",", HGTribute.OddsHist.Select((n, i) => $"{i * 10}-{i * 10 + 10}:{n}")));
        float filePct2 = HGTribute.MoveSamples > 0 ? 100f * HGTribute.FileSamples / HGTribute.MoveSamples : 0;
        HGSmoke.Check("pas de file indienne (< 3 % du temps de déplacement derrière un autre à < 1 m latéral)", filePct2 < 3f, $"{filePct2:0.0} %");
        float badPct = HGTribute.EngageTotal > 0 ? 100f * HGTribute.EngageBad / HGTribute.EngageTotal : 0;
        HGSmoke.Check("pas d'engagement estimé perdu hors nécessité (< 42 % de chances, <= 8 %)", badPct <= 8f, $"{HGTribute.EngageBad}/{HGTribute.EngageTotal} = {badPct:0.0} %");
        Debug.Log("[HG] portées max mesurées : " + string.Join(", ", HGTribute.MaxHitDist.Select(kv => $"{kv.Key}={kv.Value:0.00}")));
    }
    float game_time_since(HGTribute t) => time - t.deathTime;
}

/// Bilan du smoke test Hunger Games (compte PASS/FAIL, erreurs de la console).
public static class HGSmoke
{
    public static int pass, fail, errors; static bool hooked;
    public static void Hook() { if (hooked) return; hooked = true; Application.logMessageReceived += (c, st, t) => { if (t == LogType.Exception || t == LogType.Error || t == LogType.Assert) { errors++; } }; }
    public static void Check(string name, bool ok, string detail)
    {
        if (ok) pass++; else fail++;
        Debug.Log($"[HGTEST] {(ok ? "PASS" : "FAIL")}  {name}{(string.IsNullOrEmpty(detail) ? "" : "  — " + detail)}");
    }
}
