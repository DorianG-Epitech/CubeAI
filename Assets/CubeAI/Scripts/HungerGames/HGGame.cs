using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

public class HGCrate { public Vector3 pos; public GameObject go; public bool open; public bool sponsor; }
public class HGTrap { public Vector3 pos; public HGTribute owner; public GameObject go; }

/// Partie Hunger Games : arène aléatoire, 24 tributs, zone qui rétrécit, alliances, trahisons, HUD français.
public class HGGame : MonoBehaviour
{
    public static HGBiome? ForcedBiome;
    public HGBiomeDef biome;
    public List<HGTribute> tributes = new List<HGTribute>();
    public List<HGAlliance> alliances = new List<HGAlliance>();
    public List<HGCrate> crates = new List<HGCrate>();
    public List<HGTrap> trapsList = new List<HGTrap>();
    List<Vector3> water = new List<Vector3>(), forage = new List<Vector3>(), cover = new List<Vector3>();
    public Vector3 cornucopia = Vector3.zero, zoneCenter;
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
    bool smoke; float smokeT; int shots; string shotDir = "/workspace/cubeai/smoke/hg/v031/";
    float nextAllyCheck, nextSponsor = 25;

    void Start()
    {
        var args = System.Environment.GetCommandLineArgs();
        smoke = args.Contains("-hgSmoke");
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-hgArena" && System.Enum.TryParse<HGBiome>(args[i + 1], true, out var b)) ForcedBiome = b;
        HGResult.Smoke = smoke;
        if (smoke) { System.IO.Directory.CreateDirectory(shotDir); HGSmoke.Hook(); Screen.SetResolution(1600, 900, false); HGTribute.OnHitReaction = OnHitSmoke; }
        Application.targetFrameRate = 60;
        NewMatch(ForcedBiome);
    }

    public void NewMatch(HGBiome? b)
    {
        if (world) { Destroy(world.gameObject); }
        occluders.Clear(); hiddenOcc.Clear(); tributes.Clear(); alliances.Clear(); crates.Clear(); trapsList.Clear(); water.Clear(); forage.Clear(); cover.Clear(); feed.Clear(); placements.Clear(); highlights.Clear();
        rng = new System.Random();
        biome = HGBiomeDef.Get(b ?? (HGBiome)rng.Next(5));
        time = 0; zoneRadius = 58; zoneCenter = new Vector3((float)rng.NextDouble() * 16 - 8, 0, (float)rng.NextDouble() * 16 - 8); cornucopiaOpen = true; cornucopiaLoot = 14; allianceCount = betrayalCount = 0; nextSponsor = 25;
        world = new GameObject("Arène " + biome.nom).transform;
        BuildArena();
        Nav.Build();
        SpawnTributes();
        Feed($"Bienvenue dans l'arène : {biome.nom} ({biome.hazard}). Que la chance vous soit favorable !");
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

    GameObject Prop(string path, Vector3 pos, float h, bool obstacle, float radius = 0.5f)
    {
        var holder = new GameObject(path).transform; holder.SetParent(world, false); holder.position = pos;
        var m = Q.Fit(path, holder, new Vector3(0, h / 2, 0), new Vector3(h * 2, h, h * 2), true, true, (float)rng.NextDouble() * 360, false);
        if (m && biome.tint != Color.white)
            foreach (var r in m.GetComponentsInChildren<Renderer>()) { var ms = r.materials; foreach (var mm in ms) mm.color = mm.color * biome.tint * 1.15f; r.materials = ms; }
        if (h > 1.5f) occluders.Add(holder.gameObject);
        if (obstacle) { var c = Box("collision", pos + Vector3.up, new Vector3(radius * 2, 2, radius * 2), Color.gray, Layers.Obstacle, holder); c.GetComponent<Renderer>().enabled = false; }
        return holder.gameObject;
    }

    void BuildArena()
    {
        var cam = Camera.main;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = biome.sky;
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = biome.fog; RenderSettings.fogStartDistance = 40; RenderSettings.fogEndDistance = biome.id == HGBiome.RuinesJungle || biome.id == HGBiome.ToundraGelee ? 110 : 160;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = Color.Lerp(biome.sky, Color.gray, 0.5f) * 0.9f;
        var sun = RenderSettings.sun ? RenderSettings.sun : FindFirstObjectByType<Light>();
        if (sun) { sun.color = biome.sun; sun.intensity = biome.sunInt; }
        // sol
        Box("Sol", new Vector3(0, -0.5f, 0), new Vector3(140, 1, 140), biome.ground, Layers.Ground);
        // mur d'enceinte (dôme) visuel
        for (int i = 0; i < 48; i++) { float a = i / 48f * Mathf.PI * 2; Box("Enceinte", new Vector3(Mathf.Cos(a) * 64, 3, Mathf.Sin(a) * 64), new Vector3(8.6f, 6, 1), Color.Lerp(biome.ground, Color.black, 0.35f), Layers.Obstacle).transform.rotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg + 90, 0); }
        // Corne d'abondance (structure dorée) + caisses
        var corn = new GameObject("Corne d'abondance").transform; corn.SetParent(world, false);
        for (int i = 0; i < 6; i++) { var seg = Box("corne", new Vector3(0, 0.6f + i * 0.35f, -i * 0.6f), new Vector3(3.2f - i * 0.45f, 1.4f - i * 0.15f, 1.2f), new Color(.85f, .68f, .2f), Layers.Obstacle, corn); seg.transform.rotation = Quaternion.Euler(-12 * i, 0, 0); }
        Box("socle", new Vector3(0, 0.05f, 0), new Vector3(9, 0.1f, 9), new Color(.55f, .5f, .45f), Layers.Ground, corn);
        foreach (var w in new[] { "Props/FBX/WeaponStand", "Props/FBX/Barrel_Apples", "Props/FBX/FarmCrate_Carrot", "Props/FBX/Bag", "Props/FBX/Pouch_Large" }) { var p = Prop(w, new Vector3((float)rng.NextDouble() * 6 - 3, 0, (float)rng.NextDouble() * 4 + 1.5f), 1.0f, false); }
        for (int i = 0; i < 6; i++) { float a = i / 6f * Mathf.PI * 2; Prop(HGWeapon.All[i].model, new Vector3(Mathf.Cos(a) * 3.2f, 0, Mathf.Sin(a) * 3.2f), 0.9f, false); }
        // eau
        if (biome.id == HGBiome.ForetRiviere)
        {
            for (int i = -14; i <= 14; i++) { var p = new Vector3(i * 4.5f, 0, 30 + Mathf.Sin(i * 0.5f) * 6); Box("Rivière", p + Vector3.up * 0.02f, new Vector3(5f, 0.05f, 5), new Color(.25f, .5f, .8f), 0); water.Add(p); }
        }
        int pools = biome.id == HGBiome.DesertAride || biome.id == HGBiome.Volcan ? 3 : 6;
        for (int i = 0; i < pools; i++) { var p = RandPos(18, 52); Box(biome.id == HGBiome.ToundraGelee ? "Lac gelé" : biome.id == HGBiome.Volcan ? "Source" : "Mare", p + Vector3.up * 0.02f, new Vector3(5, 0.05f, 4), biome.id == HGBiome.ToundraGelee ? new Color(.7f, .85f, .95f) : new Color(.2f, .45f, .75f), 0); water.Add(p); }
        if (biome.id == HGBiome.Volcan) for (int i = 0; i < 8; i++) Box("Lave", RandPos(20, 55) + Vector3.up * 0.03f, new Vector3(4, 0.05f, 6), new Color(1, .35f, .05f), 0).GetComponent<Renderer>().sharedMaterial = Mats.Get(new Color(1, .4f, .05f));
        // végétation & roches
        int nTrees = biome.id == HGBiome.RuinesJungle ? 120 : biome.id == HGBiome.DesertAride ? 25 : 80;
        for (int i = 0; i < nTrees; i++) { var p = RandPos(14, 60); Prop(biome.trees[rng.Next(biome.trees.Length)], p, 4 + (float)rng.NextDouble() * 4, true, 0.45f); cover.Add(p + new Vector3(1, 0, 1)); }
        for (int i = 0; i < 40; i++) { var p = RandPos(12, 60); Prop(biome.rocks[rng.Next(biome.rocks.Length)], p, 1 + (float)rng.NextDouble() * 1.8f, true, 0.8f); cover.Add(p + new Vector3(1.4f, 0, 0)); }
        for (int i = 0; i < 70; i++) { var p = RandPos(10, 60); Prop(biome.plants[rng.Next(biome.plants.Length)], p, 0.7f + (float)rng.NextDouble(), false); if (i % 2 == 0) forage.Add(p); }
        if (biome.id == HGBiome.RuinesJungle) for (int i = 0; i < 10; i++) { var p = RandPos(16, 50); Prop("Village/Wall_UnevenBrick_Straight", p, 3, true, 1.2f); cover.Add(p + Vector3.right * 1.5f); }
        // caisses de butin dispersées
        for (int i = 0; i < 18; i++) SpawnCrate(RandPos(15, 55), false);
        // zone
        zoneRing = new GameObject("Zone");
        zoneRing.transform.SetParent(world, false);
        for (int i = 0; i < 64; i++) { var g = Box("bord", Vector3.zero, new Vector3(1.2f, 4, 0.15f), new Color(.3f, .7f, 1f), 0, zoneRing.transform); Destroy(g.GetComponent<Collider>()); }
    }

    public void SpawnCrate(Vector3 p, bool sponsor)
    {
        var holder = new GameObject(sponsor ? "Parachute sponsor" : "Caisse").transform; holder.SetParent(world, false); holder.position = p;
        var m = Q.Fit("Props/FBX/FarmCrate_Carrot", holder, new Vector3(0, 0.4f, 0), new Vector3(0.9f, 0.8f, 0.9f), true, true);
        if (!m) Box("caisse", p + Vector3.up * 0.4f, Vector3.one * 0.8f, new Color(.5f, .35f, .2f), 0, holder);
        if (sponsor) { var chute = Box("parachute", p + Vector3.up * 2.2f, new Vector3(1.6f, 0.15f, 1.6f), new Color(.9f, .2f, .2f), 0, holder); Destroy(chute.GetComponent<Collider>()); }
        crates.Add(new HGCrate { pos = p, go = holder.gameObject, sponsor = sponsor });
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
        foreach (var t in tributes) t.transform.position = new Vector3(t.transform.position.x, 0, t.transform.position.z);
    }

    // ---------------- requêtes pour les tributs
    public bool InZone(Vector3 p, float margin) => new Vector2(p.x - zoneCenter.x, p.z - zoneCenter.z).magnitude <= zoneRadius - margin;
    public HGTribute NearestEnemy(HGTribute me, float r)
    {
        HGTribute best = null; float bd = r;
        foreach (var t in tributes)
        {
            if (t == me || !t.alive || (me.alliance != null && t.alliance == me.alliance)) continue;
            float d = Vector3.Distance(me.transform.position, t.transform.position);
            if (t.hidden) d /= Mathf.Lerp(1f, 0.25f, t.sk.stealth) * (0.6f + me.sk.tactics * 0.6f); // la discrétion réduit la détection
            if (d < bd) { bd = d; best = t; }
        }
        return best;
    }
    public HGCrate NearestCrate(Vector3 p) => crates.Where(c => !c.open && InZone(c.pos, 0)).OrderBy(c => (c.pos - p).sqrMagnitude).FirstOrDefault();
    public Vector3 NearestWater(Vector3 p) => water.Where(w => InZone(w, 0)).OrderBy(w => (w - p).sqrMagnitude).DefaultIfEmpty(zoneCenter).First();
    public Vector3 NearestForage(Vector3 p) => forage.Where(w => InZone(w, 1)).OrderBy(w => (w - p).sqrMagnitude).DefaultIfEmpty(zoneCenter + Vector3.right * 3).First();
    public Vector3 NearestCover(Vector3 p) => cover.Where(w => InZone(w, 2)).OrderBy(w => (w - p).sqrMagnitude).DefaultIfEmpty(zoneCenter).First();

    public void LootCornucopia(HGTribute t)
    {
        if (cornucopiaLoot <= 0) { cornucopiaOpen = false; return; }
        cornucopiaLoot--;
        var w = HGWeapon.All[rng.Next(HGWeapon.All.Length)];
        if (t.weapon == HGWeapon.Fists || w.dmg > t.weapon.dmg) t.Equip(w);
        t.food += 2; t.water += 1; t.kits += rng.Next(2);
        Feed($"{t.tName} (D{t.district}) s'empare d'une {w.name} à la Corne d'abondance !");
        if (cornucopiaLoot <= 0) { cornucopiaOpen = false; Feed("La Corne d'abondance est vide."); }
    }
    public void OpenCrate(HGTribute t, HGCrate c)
    {
        if (c.open) return; c.open = true; if (c.go) Destroy(c.go);
        int roll = rng.Next(4);
        if (c.sponsor || roll == 0) { var w = HGWeapon.All[rng.Next(HGWeapon.All.Length)]; if (t.weapon == HGWeapon.Fists || w.dmg > t.weapon.dmg) t.Equip(w); }
        if (c.sponsor) { t.kits += 1; t.food += 2; t.water += 2; Feed($"Cadeau des sponsors pour {t.tName} !"); }
        else if (roll == 1) t.kits += 1; else if (roll == 2) t.food += 2; else { t.water += 1; t.kits += 1; }
    }
    public void PlaceTrap(HGTribute t, Vector3 p)
    {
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
        placements.Insert(0, new HGPlacement { rank = alive + 1, model = t.model, name = t.tName, district = t.district, kills = t.kills, cause = t.deathCause, killer = t.killedBy, time = time });
        Feed($"BOUM ! Coup de canon : {t.tName} (D{t.district}) est mort — {t.deathCause}{(by ? " par " + by.tName : "")}. {alive} restants.");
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
                if (alive <= 5) continue; // fin de partie : plus de nouvelles alliances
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
                var needy = ms.FirstOrDefault(o => o != m && o.food == 0 && m.food > 1);
                if (needy && m.pers.A > 0.4f) { m.food--; needy.food++; }
                float desperation = (m.hunger > 80 ? 0.3f : 0) + (m.thirst > 80 ? 0.3f : 0);
                float endgame = alive <= ms.Count + 1 ? 0.7f : alive <= 6 ? 0.25f : 0;
                var victim = ms.Where(o => o != m).OrderBy(o => o.hp).FirstOrDefault();
                if (!victim) continue;
                float weak = victim.hp < 40 || victim.actionName == "Se reposer au camp" ? 0.25f : 0;
                float p = (1 - m.pers.A) * (desperation + endgame + weak) * 0.18f;
                if (Random.value < p) { Betray(m, victim, endgame > 0.5f ? "il ne peut en rester qu'un" : weak > 0 ? "allié blessé ou endormi" : "désespoir"); break; }
            }
        }
        // les membres d'une alliance se suivent
        foreach (var al in alliances)
        {
            var lead = al.members.Where(m => m.alive).OrderByDescending(m => m.sk.tactics).FirstOrDefault();
            if (!lead) continue;
            foreach (var m in al.members) if (m != lead && m.alive && m.actionName == "Se cacher" && Vector3.Distance(m.transform.position, lead.transform.position) > 6) m.GoTo(lead.transform.position + Random.insideUnitSphere * 2);
        }
    }

    void Update()
    {
        Controls();
        if (!running) return;
        time += Time.deltaTime;
        if (time > 30) cornucopiaDanger = true;
        // zone qui rétrécit : de 58 m à 3 m en ~5 jours de jeu
        float shrinkStart = 45, shrinkEnd = dayLength * 5;
        zoneRadius = time < shrinkStart ? 58 : Mathf.Lerp(58, 3, (time - shrinkStart) / (shrinkEnd - shrinkStart));
        zoneDps = 4 + time / 60f;
        for (int i = 0; i < zoneRing.transform.childCount; i++)
        {
            float a = i / (float)zoneRing.transform.childCount * Mathf.PI * 2;
            var c = zoneRing.transform.GetChild(i);
            c.position = zoneCenter + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * zoneRadius + Vector3.up * 1.75f;
            c.rotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
            c.localScale = new Vector3(0.35f, 3.5f, 0.35f);
        }
        if (time > nextAllyCheck) { nextAllyCheck = time + 2; AllianceLogic(); }
        if (time > nextSponsor) { nextSponsor = time + 35 + Random.value * 30; var p = zoneCenter + Random.insideUnitSphere * zoneRadius * 0.6f; p.y = 0; SpawnCrate(p, true); Feed("Un parachute de sponsor descend dans l'arène !"); }
        // filet de sécurité : si tout le monde se cache, la zone finit par forcer le combat
        if (time > dayLength * 6) foreach (var t in tributes) if (t.alive) t.Hurt(Time.deltaTime * 5, null, "champ de force");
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
            float w = 150 * s, h = 50 * s;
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
            GUI.color = old; drawn++;
        }
        bubblesMax = Mathf.Max(bubblesMax, drawn);
    }

    void OnGUI()
    {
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
        GUI.Label(new Rect(x, y, w, 20), "But GOAP : " + t.goalName, small); y += 20;
        GUI.Label(new Rect(x, y, w, 20), "Action : " + t.actionName + (t.hidden ? " (caché)" : ""), small); y += 20;
        GUI.Label(new Rect(x, y, w, 60), "Plan : " + t.planText, small);
    }

    // ---------------- smoke test automatique (-hgSmoke)
    void Shot(string n) { ScreenCapture.CaptureScreenshot(shotDir + n + ".png"); Debug.Log("[HG] capture " + n); }
    static Bounds WB(GameObject g) { var rs = g.GetComponentsInChildren<Renderer>(); var b = rs.Length > 0 ? rs[0].bounds : new Bounds(g.transform.position, Vector3.zero); foreach (var r in rs) b.Encapsulate(r.bounds); return b; }
    float maxHunger, maxThirst; bool midChecked, runShot, hitShot; string pendShot; float pendShotAt, resumeAt = -1; int bubblesMax;
    void SmokeCapture(string n, float delay, float resumeAfter) { pendShot = n; pendShotAt = smokeT + delay; resumeAt = smokeT + delay + resumeAfter; }
    void OnHitSmoke(HGTribute victim, HGTribute by)
    {
        if (!smoke || hitShot || pendShot != null || smokeT < 22 || !victim.alive) return;
        if (Vector3.Distance(victim.transform.position, by.transform.position) > 2f || by.weapon.ranged) return;
        hitShot = true; follow = victim; camDist = 4.6f; snap = 3; camEuler = new Vector3(12, Quaternion.LookRotation(by.transform.position - victim.transform.position).eulerAngles.y + 90, 0);
        SetSpeed(1); SmokeCapture($"v031_03_reaction_coup_{biome.id}", 0.18f, 0.4f);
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
            HGSmoke.Check("pieds au sol (±0,15 m)", hs.All(b => Mathf.Abs(b.min.y) < 0.15f), "");
            var bad = tributes.Where(t => t.body).SelectMany(t => t.body.GetComponentsInChildren<Renderer>()).SelectMany(r => r.sharedMaterials).Where(m => m == null || m.shader == null || m.shader.name.Contains("Error") || !m.shader.isSupported).Count();
            HGSmoke.Check("matériaux valides (pas de rose)", bad == 0, bad + " invalides");
            HGSmoke.Check("os de la main droite et de la tête", tributes.All(t => t.handR && t.head), "");
            HGSmoke.Check("Idle désynchronisés (pas de mouvement robotique en bloc)", tributes.Select(t => t.anim.GetCurrentAnimatorStateInfo(0).normalizedTime % 1f).Select(v => Mathf.Round(v * 20)).Distinct().Count() >= 8, "");
            HGSmoke.Check("grille de navigation", Nav.Ready, "");
            SetSpeed(1);
        }
        else if (shots == 1 && smokeT > 4.2f)
        {
            shots++; follow = null; camEuler = new Vector3(20, 0, 0); cam.transform.position = new Vector3(0, 3.6f, -17.5f); cam.transform.rotation = Quaternion.Euler(camEuler);
            SmokeCapture($"v031_01_bulles_{biome.id}", 0.5f, 99);
        }
        else if (shots == 2 && smokeT > 5f)
        {
            shots++; HGSmoke.Check("bulles d'info au-dessus des tributs vivants", bubblesMax >= 6 && bubbleData == tributes.Count(t => t.alive), $"{bubblesMax} affichées à l'écran, {bubbleData} tributs avec bulle");
            follow = null; camEuler = new Vector3(38, 0, 0); cam.transform.position = new Vector3(0, 38, -48); cam.transform.rotation = Quaternion.Euler(camEuler);
        }
        else if (shots == 3 && smokeT > 6f) { shots++; Shot($"hg_02_arena_{biome.id}"); SetSpeed(4); resumeAt = -1; }
        else if (shots == 4 && smokeT > 13)
        {
            shots++; follow = tributes.Where(t => t.alive).OrderByDescending(t => !t.hidden ? 1 : 0).ThenByDescending(t => t.vel > 0.5f ? 1 : 0).ThenBy(t => t.stamina).First();
            camEuler = new Vector3(26, follow.transform.eulerAngles.y + 150, 0); camDist = 6.5f; snap = 3; SetSpeed(1);
        }
        else if (shots == 5 && smokeT > 14.5f) { shots++; Shot($"v031_04_fiche_stamina_{biome.id}"); SetSpeed(8); camDist = 9; }
        if (!runShot && pendShot == null && smokeT > 18 && resumeAt < 0)
        {
            var r = tributes.Where(t => t.alive && t.running && t.vel > 2.2f && !t.hidden && (t.fleeT > 1 || (t.target && Vector3.Distance(t.target.transform.position, t.transform.position) > 4))).OrderByDescending(t => t.fleeT > 1 ? 1 : 0).FirstOrDefault();
            if (r) { runShot = true; follow = r; camDist = 6; snap = 3; camEuler = new Vector3(14, r.transform.eulerAngles.y + 125, 0); SetSpeed(1); SmokeCapture($"v031_02_course_{biome.id}", 0.35f, 0.3f); }
        }
        if (!hitShot && smokeT > 22 && pendShot == null && resumeAt < 0) SetSpeed(4); // ralentit un peu pour attraper une réaction en gros plan
        if (!midChecked && smokeT > 30)
        {
            midChecked = true;
            var armed = tributes.Where(t => t.alive && t.HeldWeapon).ToList();
            var sizes = armed.Select(t => WB(t.HeldWeapon).size).ToList();
            HGSmoke.Check("armes à l'échelle (0,15 à 1,9 m)", sizes.All(v => Mathf.Max(v.x, v.y, v.z) > 0.15f && Mathf.Max(v.x, v.y, v.z) < 1.9f), string.Join(" ", sizes.Select(v => Mathf.Max(v.x, v.y, v.z).ToString("0.00"))));
            HGSmoke.Check("armes attachées à la main", armed.All(t => t.HeldWeapon.transform.IsChildOf(t.handR)), armed.Count + " armés");
            HGSmoke.Check("plans GOAP calculés", HGTribute.PlansMade > 48 && HGTribute.ActionsSeen.Count >= 6, HGTribute.PlansMade + " plans, " + HGTribute.ActionsSeen.Count + " actions");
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
        HGSmoke.Check("morts au combat", placements.Count(p => !string.IsNullOrEmpty(p.killer)) >= 3, placements.Count(p => !string.IsNullOrEmpty(p.killer)) + " tués par un tribut");
        HGSmoke.Check("course observée", HGTribute.RunObserved >= 5, HGTribute.RunObserved + " tributs ont couru");
        HGSmoke.Check("la stamina baisse en courant", HGTribute.MinStaminaRunning < 85, $"minimum {HGTribute.MinStaminaRunning:0}");
        HGSmoke.Check("la stamina se régénère", HGTribute.RegenObserved >= 3, HGTribute.RegenObserved + " récupérations");
        HGSmoke.Check("réactions aux coups", HGTribute.HitReactions >= 10, $"{HGTribute.HitReactions} réactions, {HGTribute.Knockdowns} chutes, {HGTribute.Flees} fuites, {HGTribute.AllyCalls} appels aux alliés, {HGTribute.Begs} supplications ({HGTribute.Spares} épargnés)");
        HGSmoke.Check("coups de mêlée à portée et de face", HGTribute.Hits > 0 && HGTribute.BadHits.Count == 0, $"{HGTribute.Hits} touches, {HGTribute.Misses} esquives, {HGTribute.Whiffs} coups dans le vide ; max : " + string.Join(", ", HGTribute.MaxHitDist.Select(kv => $"{kv.Key} {kv.Value:0.00} m (portée {(kv.Key == "Poings" ? HGWeapon.Fists : HGWeapon.All.First(w => w.name == kv.Key)).range:0.00})")) + (HGTribute.BadHits.Count > 0 ? " MAUVAIS : " + string.Join(";", HGTribute.BadHits.Take(5)) : ""));
        HGSmoke.Check("esquives visibles possibles", HGTribute.Misses > 0, HGTribute.Misses.ToString());
        HGSmoke.Check("chute au sol à la mort", tributes.Where(t => !t.alive && Time.time - 0 > 0 && game_time_since(t) > 1.5f).All(t => t.Fallen), tributes.Count(t => !t.alive && t.Fallen) + " corps au sol");
        foreach (var a in new[] { "Idle", "Walk", "RecieveHit", "PickUp", "SitDown", "Victory" }) HGSmoke.Check("animation jouée : " + a, HGTribute.Played.Contains(a), "");
        HGSmoke.Check("animation jouée : attaque (Punch/Shoot)", HGTribute.Played.Contains("Punch") || HGTribute.Played.Contains("Shoot_OneHanded"), string.Join(",", HGTribute.Played));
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
