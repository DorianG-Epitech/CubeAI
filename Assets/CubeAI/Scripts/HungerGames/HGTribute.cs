using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// État symbolique pour le planificateur GOAP Hunger Games (bitmask).
public static class HGF
{
    public const int Armed = 1, HasFood = 2, HasWater = 4, Fed = 8, Hydrated = 16, Healthy = 32, InZone = 64, TargetDown = 128, Hidden = 256, TrapSet = 512, HasKit = 1024, Rested = 2048, Warm = 4096;
}

public class HGAction
{
    public string name; public int pre, preNot, add, del; public System.Func<HGTribute, float> cost;
}

/// GOAP A* (même principe que Goap.Solve de CubeAI, étendu aux besoins de survie et au combat).
public static class HGGoap
{
    public static readonly List<HGAction> Actions = new List<HGAction>
    {
        new HGAction { name = "Rejoindre la zone", preNot = HGF.InZone, add = HGF.InZone, cost = t => 1 },
        new HGAction { name = "Piller la Corne d'abondance", preNot = HGF.Armed, add = HGF.Armed | HGF.HasFood | HGF.HasKit, cost = t => 2 + 6 * (1 - t.pers.Bravery) - 3 * t.sk.melee + (t.game.cornucopiaDanger ? 4 * (1 - t.sk.melee) : 0) },
        new HGAction { name = "Fouiller une caisse", preNot = HGF.Armed, add = HGF.Armed, cost = t => 3 + 2 * (1 - t.sk.survival) },
        new HGAction { name = "Fouiller du matériel", preNot = HGF.HasKit, add = HGF.HasKit, cost = t => 3 },
        new HGAction { name = "Cueillir des baies", preNot = HGF.HasFood, add = HGF.HasFood, cost = t => 2 + 3 * (1 - t.sk.survival) },
        new HGAction { name = "Remplir sa gourde", preNot = HGF.HasWater, add = HGF.HasWater, cost = t => (t.game.biome.id == HGBiome.DesertAride || t.game.biome.id == HGBiome.Volcan ? 4 : 2) + 2 * (1 - t.sk.survival) },
        new HGAction { name = "Manger", pre = HGF.HasFood, add = HGF.Fed, del = HGF.HasFood, cost = t => 1 },
        new HGAction { name = "Boire", pre = HGF.HasWater, add = HGF.Hydrated, del = HGF.HasWater, cost = t => 1 },
        new HGAction { name = "Se soigner", pre = HGF.HasKit, add = HGF.Healthy, del = HGF.HasKit, cost = t => 2 - t.sk.survival },
        new HGAction { name = "Se reposer au camp", pre = HGF.InZone, add = HGF.Healthy | HGF.Rested, cost = t => 6 },
        new HGAction { name = "Faire un feu", pre = HGF.InZone, add = HGF.Warm, cost = t => 2 + (1 - t.sk.survival) },
        new HGAction { name = "Se cacher", preNot = HGF.Hidden, add = HGF.Hidden, cost = t => 1 + 3 * (1 - t.sk.stealth) },
        new HGAction { name = "Poser un piège", pre = HGF.HasKit, add = HGF.TrapSet, del = HGF.HasKit, cost = t => 1 + 4 * (1 - t.sk.crafting) },
        new HGAction { name = "Tendre une embuscade", pre = HGF.Hidden | HGF.Armed, add = HGF.TargetDown, cost = t => 2 + 3 * (1 - t.sk.stealth) },
        new HGAction { name = "Attaquer", pre = HGF.Armed, add = HGF.TargetDown, cost = t => 2 + 4 * (1 - t.pers.Aggressiveness) + 3 * (1 - t.sk.melee) },
        new HGAction { name = "Attaquer à mains nues", preNot = HGF.Armed, add = HGF.TargetDown, cost = t => 7 - 3 * t.pers.Aggressiveness },
    };

    public static List<HGAction> Solve(HGTribute t, int start, int goal, out int expanded)
    {
        var open = new SortedSet<(float f, int seq, int s)>();
        var g = new Dictionary<int, float> { [start] = 0 };
        var par = new Dictionary<int, (int, HGAction)>();
        int seq = 0; expanded = 0;
        open.Add((H(start, goal), seq++, start));
        while (open.Count > 0 && expanded < 3000)
        {
            var cur = open.Min; open.Remove(cur);
            if ((cur.s & goal) == goal)
            {
                var plan = new List<HGAction>();
                for (int s = cur.s; par.ContainsKey(s); s = par[s].Item1) plan.Add(par[s].Item2);
                plan.Reverse(); return plan;
            }
            expanded++;
            foreach (var a in Actions)
            {
                if ((cur.s & a.pre) != a.pre || (cur.s & a.preNot) != 0) continue;
                if (a.name == "Piller la Corne d'abondance" && !t.game.cornucopiaOpen) continue;
                int n = (cur.s | a.add) & ~a.del;
                if (n == cur.s) continue;
                float ng = g[cur.s] + Mathf.Max(0.2f, a.cost(t));
                if (g.TryGetValue(n, out var og) && og <= ng) continue;
                g[n] = ng; par[n] = (cur.s, a);
                open.Add((ng + H(n, goal), seq++, n));
            }
        }
        return null;
    }
    static float H(int s, int goal) { int m = goal & ~s; int c = 0; while (m != 0) { c += m & 1; m >>= 1; } return c; }
}

/// Un tribut : modèle Ultimate Animated Character Pack, personnalité OCEAN/MBTI, compétences, besoins, GOAP.
/// v0.3.1 : locomotion humaine (accélération, virages progressifs, cadence de pas calée sur la vitesse réelle, course et stamina),
/// réactions aux coups (recul, sonné, chute, riposte / fuite / appel aux alliés / supplication), coups appliqués à l'impact.
public class HGTribute : MonoBehaviour
{
    public HGGame game;
    public string tName, model; public int district, kills, betrayals, index;
    public HGArchetype arch; public HGSkills sk; public Personality pers;
    public float hp = 100, hunger = 0, thirst = 0, stamina = 100, exposure = 0, bleeding = 0, morale = 70;
    public bool alive = true, hidden; public float deathTime; public string deathCause = "", killedBy = "";
    public HGWeapon weapon = HGWeapon.Fists; public int food, water, kits, traps;
    public HGTribute ally => alliance != null ? alliance.members.FirstOrDefault(m => m != this && m.alive) : null;
    public HGAlliance alliance;
    public string goalName = "-", actionName = "-", planText = "";
    public HGTribute target;
    public Animator anim; public Transform handR, head; GameObject heldWeapon;
    Vector3 dest; List<Vector3> path = new List<Vector3>(); int pathIdx; float replanT, attackCd, actT;
    List<HGAction> plan; int planStep;
    public Vector3 spawnPos;
    string curAnim = "";
    public string CurAnim => curAnim;
    public static readonly HashSet<string> Played = new HashSet<string>();
    public static readonly HashSet<string> ActionsSeen = new HashSet<string>();
    public static int PlansMade, RunObserved, HitReactions, Knockdowns, Misses, Whiffs, Hits, Begs, Spares, AllyCalls, Flees, RegenObserved;
    public static float MinStaminaRunning = 100;
    public static readonly Dictionary<string, float> MaxHitDist = new Dictionary<string, float>();
    public static readonly List<string> BadHits = new List<string>();
    public static System.Action<HGTribute, HGTribute> OnHitReaction;
    public GameObject HeldWeapon => heldWeapon;
    public GameObject body; public Transform pivot;
    // locomotion
    public float vel; public bool running, exhausted; float scaleK = 0.53f, idleMul = 1, lean, bob, minStam = 100; bool ranOnce, regenCounted;
    // réactions
    public float stunT, knockT, fleeT, spareUntil; public HGTribute fleeFrom, spared, lastAttacker; Vector3 knockVel; float fallT = -1, lookW;
    HGTribute pendTarget; float pendT = -1; bool pendAmbush; float sideStepT; Vector3 sideStepV;
    float lastCallT = -99;

    const float NatWalk = 1.74f; // vitesse naturelle du clip Walk (unités du modèle / s), mesurée par HGEditor.Measure
    public float WalkSpeed => (1.15f + 0.35f * sk.agility) * (game != null && game.biome.id == HGBiome.ToundraGelee ? 0.9f : 1) * (stamina < 25 ? 0.8f : 1);
    public float RunSpeed => (2.6f + 1.2f * sk.agility + 0.4f * sk.stamina) * (game != null && game.biome.id == HGBiome.ToundraGelee ? 0.88f : 1);
    public float Speed => running ? RunSpeed : WalkSpeed;
    public float Threat => (weapon.dmg / 16f) * 0.5f + sk.Power * 0.5f + hp / 400f;
    public bool Tired => stamina < 25 || exhausted;
    public bool Down => knockT > 0;

    public void Init(HGGame g, int i, System.Random r)
    {
        game = g; index = i;
        district = i / 2 + 1;
        arch = district <= 2 || district == 4 ? (r.NextDouble() < .7 ? HGArchetype.Carriere : (HGArchetype)r.Next(6)) : (HGArchetype)(1 + r.Next(5));
        sk = HGSkills.Roll(arch, r);
        pers = Personality.Random(r);
        if (arch == HGArchetype.Carriere) pers.A *= 0.6f;
        if (arch == HGArchetype.Soigneur) pers.A = Mathf.Max(pers.A, 0.6f);
        tName = HGNames.First[r.Next(HGNames.First.Length)] + " " + HGNames.Last[r.Next(HGNames.Last.Length)];
    }

    public void BuildBody(string modelPath)
    {
        model = modelPath;
        pivot = new GameObject("pivot").transform; pivot.SetParent(transform, false);
        var go = Q.Spawn("UACP/" + modelPath, pivot, Vector3.zero, 0, 1);
        body = go;
        if (!go) { var c = GameObject.CreatePrimitive(PrimitiveType.Capsule); c.transform.SetParent(pivot, false); c.transform.localPosition = Vector3.up; Destroy(c.GetComponent<Collider>()); return; }
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length > 0)
        {
            var b = rs[0].bounds; foreach (var rr in rs) b.Encapsulate(rr.bounds);
            float k = (1.6f + 0.25f * sk.stamina) / Mathf.Max(0.05f, b.size.y);
            go.transform.localScale *= k; scaleK = go.transform.lossyScale.y;
            b = rs[0].bounds; foreach (var rr in rs) b.Encapsulate(rr.bounds);
            go.transform.position += Vector3.up * (transform.position.y - b.min.y);
        }
        foreach (var sr in go.GetComponentsInChildren<SkinnedMeshRenderer>()) sr.updateWhenOffscreen = true;
        anim = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
        anim.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("Q/Ctrl/UACP/" + modelPath);
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        var ts = go.GetComponentsInChildren<Transform>();
        handR = ts.FirstOrDefault(t => t.name == "Fist.R") ?? ts.FirstOrDefault(t => { var n = t.name.ToLower(); return (n.Contains("hand") || n.Contains("fist")) && (n.EndsWith(".r") || n.EndsWith("_r") || n.Contains("right")); });
        head = ts.FirstOrDefault(t => t.name == "Head");
        var cap = gameObject.AddComponent<CapsuleCollider>(); cap.height = 1.8f; cap.radius = 0.35f; cap.center = Vector3.up * 0.9f; cap.isTrigger = true;
        gameObject.layer = Layers.Npc;
        idleMul = Random.Range(0.85f, 1.15f);
        // pas de synchronisation robotique : chaque tribut commence son Idle à un instant différent
        if (anim.HasState(0, Animator.StringToHash("Idle"))) { anim.Play("Idle", 0, Random.value); curAnim = "Idle"; Played.Add("Idle"); anim.speed = idleMul; }
    }

    public bool Play(string st, bool restart = false, float fade = 0.2f)
    {
        if (!anim || anim.runtimeAnimatorController == null) return false;
        string[] cands = st switch
        {
            "Attack" => weapon.ranged ? new[] { "Shoot_OneHanded", "Punch" } : new[] { "Punch" },
            "Hit" => new[] { "RecieveHit" },
            "Death" => new[] { "SitDown", "Defeat" },
            "Victory" => new[] { "Victory", "Idle" },
            "Work" => new[] { "PickUp", "Idle" },
            "Sit" => new[] { "SitDown", "Idle" },
            "Run" => new[] { "Walk" },
            _ => new[] { st, "Idle" }
        };
        foreach (var c in cands)
        {
            if (!anim.HasState(0, Animator.StringToHash(c))) continue;
            if (c == curAnim && !restart) return true;
            curAnim = c; anim.CrossFadeInFixedTime(c, fade, 0, 0); Played.Add(c);
            if (c != "Walk") anim.speed = c == "Idle" ? idleMul * (Tired ? 0.75f : 1) : 1;
            return true;
        }
        return false;
    }

    public void Equip(HGWeapon w)
    {
        weapon = w;
        if (heldWeapon) Destroy(heldWeapon);
        if (w.model == null || !handR) return;
        var holder = new GameObject("arme tenue").transform;
        holder.SetParent(handR, false);
        var ls = handR.lossyScale; float k = (Mathf.Abs(ls.x) + Mathf.Abs(ls.y) + Mathf.Abs(ls.z)) / 3f;
        holder.localScale = Vector3.one / Mathf.Max(0.0001f, k);
        holder.rotation = transform.rotation * Quaternion.Euler(-60, 0, 0);
        float len = w.ranged ? 1.0f : w.name == "Lance" || w.name == "Faux" ? 1.5f : w.name == "Dague" ? 0.35f : 0.8f;
        heldWeapon = Q.Fit(w.model, holder, new Vector3(0, 0, len * 0.35f), new Vector3(0.12f, 0.12f, len), false, true);
    }

    public int WorldState()
    {
        int s = 0;
        if (weapon != HGWeapon.Fists) s |= HGF.Armed;
        if (food > 0) s |= HGF.HasFood; if (water > 0) s |= HGF.HasWater; if (kits > 0) s |= HGF.HasKit;
        if (hunger < 50) s |= HGF.Fed; if (thirst < 50) s |= HGF.Hydrated; if (hp > 60 && bleeding <= 0) s |= HGF.Healthy;
        if (game.InZone(transform.position, 3)) s |= HGF.InZone; if (hidden) s |= HGF.Hidden;
        if (stamina > 35) s |= HGF.Rested; if (exposure < 50) s |= HGF.Warm;
        return s;
    }

    /// Choix du but selon les urgences (besoins) et la personnalité.
    (int goal, string name) PickGoal(int ws)
    {
        var enemy = game.NearestEnemy(this, 18 + 10 * sk.tactics);
        if (enemy && enemy == spared && game.time < spareUntil) enemy = null;
        if (fleeT > 0 && fleeFrom && fleeFrom.alive) return (HGF.Hidden, "Fuir " + fleeFrom.tName);
        if ((ws & HGF.InZone) == 0) return (HGF.InZone, "Survivre à la zone");
        if (lastAttacker && lastAttacker.alive && target == lastAttacker && Vector3.Distance(transform.position, lastAttacker.transform.position) < 8) return (HGF.TargetDown, "Riposter contre " + lastAttacker.tName);
        if (hp < 40 || bleeding > 0) { if (enemy && enemy.Threat > Threat * 1.2f) { fleeFrom = enemy; fleeT = 5; return (HGF.Hidden, "Fuir " + enemy.tName); } return (HGF.Healthy, "Se soigner"); }
        if (thirst > 60) return (HGF.Hydrated, "Boire");
        if (hunger > 65) return (HGF.Fed, "Manger");
        if (exposure > 60) return (HGF.Warm, "Se réchauffer");
        if (enemy)
        {
            float want = pers.Aggressiveness * 0.6f + pers.Bravery * 0.4f + (Threat - enemy.Threat) * 0.8f + (game.alive <= 4 ? 0.4f : 0) - (Tired ? 0.25f : 0);
            if (want > 0.45f) { target = enemy; return (HGF.TargetDown, "Éliminer " + enemy.tName); }
            if (enemy.Threat > Threat) return (HGF.Hidden, "Éviter " + enemy.tName);
        }
        if (weapon == HGWeapon.Fists) return (HGF.Armed, "Trouver une arme");
        if (stamina < 30) return (HGF.Rested, "Récupérer");
        if (kits == 0 && sk.crafting > 0.55f) return (HGF.HasKit, "Trouver du matériel");
        if (kits > 0 && sk.crafting > 0.55f && traps < 2) return (HGF.TrapSet, "Piéger le terrain");
        if (food == 0) return (HGF.HasFood, "Faire des provisions");
        if (water == 0) return (HGF.HasWater, "Faire des réserves d'eau");
        var prey = game.NearestEnemy(this, 60);
        if (prey && prey == spared && game.time < spareUntil) prey = null;
        if (prey && (pers.Aggressiveness > 0.45f || game.alive <= 6)) { target = prey; return (HGF.TargetDown, "Chasser " + prey.tName); }
        return (HGF.Hidden, "Se terrer");
    }

    void Replan()
    {
        int ws = WorldState();
        var (goal, gname) = PickGoal(ws);
        goalName = gname;
        plan = HGGoap.Solve(this, ws, goal, out _);
        if (plan != null && plan.Count > 0) PlansMade++;
        planStep = 0; actT = 0;
        planText = plan == null ? "(aucun plan)" : string.Join(" → ", plan.Select(p => p.name));
        if (plan == null || plan.Count == 0) { actionName = "Observer"; plan = null; }
    }

    /// Doit-il courir ? (fuite, poursuite, ruée sur la Corne, zone qui se referme) — jamais quand il est épuisé.
    bool WantRun()
    {
        if (exhausted) return false;
        if (fleeT > 0) return true;
        if (goalName.StartsWith("Fuir") || goalName.StartsWith("Éliminer") || goalName.StartsWith("Riposter") || goalName.StartsWith("Survivre")) return true;
        if (goalName.StartsWith("Chasser") && target && Vector3.Distance(transform.position, target.transform.position) < 14) return true;
        if (actionName.StartsWith("Piller") && game.time < 40) return true;
        if (!game.InZone(transform.position, 0)) return true;
        return false;
    }

    void Update()
    {
        if (game == null) return;
        if (!alive) { DeathFall(Time.deltaTime); return; }
        if (!game.running) return;
        float dt = Time.deltaTime; float day = dt / game.dayLength;
        // besoins
        float heat = game.biome.id == HGBiome.DesertAride || game.biome.id == HGBiome.Volcan ? 2f : 1f;
        hunger = Mathf.Min(100, hunger + day * 55 * (1.2f - sk.survival * 0.4f) * (running ? 1.15f : 1));
        thirst = Mathf.Min(100, thirst + day * 75 * heat * (1.2f - sk.survival * 0.4f) * (running ? 1.2f : 1));
        if (game.biome.id == HGBiome.ToundraGelee) exposure = Mathf.Min(100, exposure + day * 60 * (1.1f - sk.survival * 0.5f) * (running ? 0.6f : 1));
        if (game.biome.id == HGBiome.Volcan && Random.value < dt * 0.02f) Hurt(3, null, "brûlures (cendres)");
        if (hunger >= 100) Hurt(dt * 1.5f, null, "famine");
        if (thirst >= 100) Hurt(dt * 2.5f, null, "déshydratation");
        if (exposure >= 100) Hurt(dt * 2f, null, "hypothermie");
        if (bleeding > 0) { Hurt(dt * bleeding, null, "hémorragie"); bleeding = Mathf.Max(0, bleeding - dt * 0.05f * (1 + sk.survival)); }
        if (!game.InZone(transform.position, 0)) Hurt(dt * game.zoneDps, null, "champ de force");
        // stamina : la course et le combat vident, la marche et le repos rechargent (compétences Endurance / Agilité)
        if (running && vel > 0.5f) stamina -= dt * 9f * (1.35f - sk.stamina);
        else if (vel > 0.2f) stamina += dt * 2.5f * (0.5f + sk.stamina);
        else stamina += dt * (actionName == "Se reposer au camp" || hidden ? 12f : 7f) * (0.5f + sk.stamina);
        stamina = Mathf.Clamp(stamina, 0, 100);
        if (stamina < 8) exhausted = true; else if (stamina > 35) exhausted = false;
        if (running && vel > 0.5f) { MinStaminaRunning = Mathf.Min(MinStaminaRunning, stamina); minStam = Mathf.Min(minStam, stamina); }
        if (!regenCounted && minStam < 80 && stamina > minStam + 15) { regenCounted = true; RegenObserved++; }
        morale = Mathf.Clamp(morale + (alliance != null ? dt * 0.3f : -dt * 0.15f * pers.N), 0, 100);
        if (!alive) return;
        attackCd -= dt; fleeT -= dt;
        // impact du coup en cours
        if (pendT >= 0) { pendT -= dt; if (pendT < 0) Impact(); }
        // sonné / au sol : pas d'action
        if (knockT > 0)
        {
            knockT -= dt; vel = 0;
            if (knockT < 0.75f && curAnim == "SitDown") Play("StandUp", true, 0.15f);
            if (knockT <= 0) Play("Idle");
            Recoil(dt); return;
        }
        if (stunT > 0)
        {
            stunT -= dt; vel = Mathf.MoveTowards(vel, 0, dt * 8);
            if (lastAttacker) Face(lastAttacker.transform.position, dt, 540);
            Recoil(dt); return;
        }
        Recoil(dt);
        replanT -= dt;
        if (replanT <= 0 || plan == null) { replanT = 1.2f + Random.value; Replan(); }
        running = WantRun();
        if (plan != null && planStep < plan.Count) Execute(plan[planStep], dt);
        Move(dt);
        game.CheckTraps(this);
    }

    void Recoil(float dt)
    {
        if (knockVel.sqrMagnitude > 0.0001f) { transform.position += knockVel * dt; knockVel = Vector3.MoveTowards(knockVel, Vector3.zero, dt * 6); }
        if (sideStepT > 0) { sideStepT -= dt; transform.position += sideStepV * dt; }
    }

    void StepDone() { planStep++; actT = 0; path.Clear(); if (plan != null && planStep >= plan.Count) replanT = 0; }

    void Execute(HGAction a, float dt)
    {
        actionName = a.name; ActionsSeen.Add(a.name);
        hidden = a.name == "Se cacher" || a.name == "Tendre une embuscade" ? hidden : false;
        switch (a.name)
        {
            case "Rejoindre la zone": GoTo(game.zoneCenter + (transform.position - game.zoneCenter).normalized * game.zoneRadius * 0.4f); if (game.InZone(transform.position, 3)) StepDone(); break;
            case "Piller la Corne d'abondance":
                GoTo(game.cornucopia + (transform.position - game.cornucopia).normalized * 2.2f);
                if (Arrived(2.8f)) { Work(1.2f, () => { game.LootCornucopia(this); }); }
                break;
            case "Fouiller une caisse":
            case "Fouiller du matériel":
                { var c = game.NearestCrate(transform.position); if (c == null) { StepDone(); break; } GoTo(c.pos); if (Arrived(1.6f)) Work(1.5f, () => game.OpenCrate(this, c)); }
                break;
            case "Cueillir des baies":
                { var f = game.NearestForage(transform.position); GoTo(f); if (Arrived(1.6f)) Work(2f, () => { food += 1 + (Random.value < sk.survival ? 1 : 0); }); }
                break;
            case "Remplir sa gourde":
                { var w = game.NearestWater(transform.position); GoTo(w); if (Arrived(2.5f)) Work(2f, () => { water += 1 + (Random.value < sk.survival ? 1 : 0); }); }
                break;
            case "Manger": Work(1f, () => { food--; hunger = Mathf.Max(0, hunger - 60); }); break;
            case "Boire": Work(0.8f, () => { water--; thirst = Mathf.Max(0, thirst - 70); }); break;
            case "Se soigner": Work(2f, () => { kits--; hp = Mathf.Min(100, hp + 35 + 25 * sk.survival); bleeding = 0; game.Feed($"{tName} se soigne avec un kit médical."); }); break;
            case "Se reposer au camp": path.Clear(); Play("Sit"); actT += dt; hp = Mathf.Min(100, hp + dt * 1.5f); if (actT > 6) { Play("StandUp", true); StepDone(); } break;
            case "Faire un feu": Work(2.5f, () => { exposure = Mathf.Max(0, exposure - 70); game.SpawnFire(transform.position + transform.forward); }); break;
            case "Se cacher":
                if (fleeT > 0 && fleeFrom && fleeFrom.alive)
                {
                    var away = transform.position - fleeFrom.transform.position; away.y = 0;
                    GoTo(transform.position + away.normalized * 10 + (game.zoneCenter - transform.position).normalized * 3);
                    break;
                }
                { var hpos = game.NearestCover(transform.position); GoTo(hpos); if (Arrived(1.5f)) { hidden = true; path.Clear(); Play("Sit"); actT += dt; if (actT > 3) StepDone(); } }
                break;
            case "Poser un piège": Work(2f, () => { kits--; traps++; game.PlaceTrap(this, transform.position + transform.forward * 1.2f); }); break;
            case "Tendre une embuscade":
            case "Attaquer":
            case "Attaquer à mains nues":
                if (target == null || !target.alive || (target == spared && game.time < spareUntil)) { target = game.NearestEnemy(this, 30); if (target == spared && game.time < spareUntil) target = null; if (target == null) { StepDone(); break; } }
                Fight(target, dt, a.name == "Tendre une embuscade");
                if (target == null || !target.alive) StepDone();
                break;
            default: StepDone(); break;
        }
    }

    void Work(float dur, System.Action done)
    {
        path.Clear(); if (vel < 0.3f) Play("Work");
        actT += Time.deltaTime;
        if (actT >= dur) { done(); StepDone(); }
    }

    bool Arrived(float r) => (new Vector3(dest.x, 0, dest.z) - new Vector3(transform.position.x, 0, transform.position.z)).magnitude <= r;

    public void GoTo(Vector3 p, bool run = false)
    {
        p.y = 0;
        if (path.Count > 0 && (p - dest).sqrMagnitude < 1f) return;
        dest = p; pathIdx = 0;
        path = Nav.Ready && (p - transform.position).sqrMagnitude > 9 ? Nav.FindPath(transform.position, p) : new List<Vector3> { p };
    }

    void Face(Vector3 p, float dt, float degPerSec)
    {
        var d = p - transform.position; d.y = 0; if (d.sqrMagnitude < 0.0001f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), degPerSec * dt);
    }

    /// Locomotion : accélération / freinage, virages progressifs, séparation entre tributs, cadence du clip Walk calée sur la vitesse (pas de glisse).
    void Move(float dt)
    {
        float want = 0; Vector3 dir = transform.forward;
        if (path.Count > 0 && pathIdx < path.Count)
        {
            var to = path[pathIdx]; to.y = transform.position.y;
            var d = to - transform.position; d.y = 0;
            if (d.magnitude < 0.4f) { pathIdx++; }
            else
            {
                dir = d.normalized;
                float remain = d.magnitude; for (int i = pathIdx + 1; i < path.Count; i++) remain += Vector3.Distance(path[i - 1], path[i]);
                want = Speed;
                want = Mathf.Min(want, Mathf.Sqrt(2 * 5f * Mathf.Max(0, remain - 0.3f)) + 0.3f); // freinage à l'arrivée
                float ang = Vector3.Angle(transform.forward, dir);
                if (ang > 50) want *= Mathf.Lerp(1, 0.25f, Mathf.InverseLerp(50, 150, ang)); // on ralentit pour tourner
                Face(to, dt, (running ? 300 : 220) * (0.7f + 0.6f * sk.agility));
            }
        }
        vel = Mathf.MoveTowards(vel, want, dt * (want > vel ? 3.5f + 2 * sk.agility : 7f));
        {
            var step = transform.forward * vel * dt;
            // séparation : ne pas se traverser
            foreach (var o in game.tributes) { if (o == this || !o.alive) continue; var off = transform.position - o.transform.position; off.y = 0; float m = off.magnitude; if (o == target || o.target == this) { if (m < 0.45f && m > 0.001f) step += off / m * (0.45f - m) * Mathf.Min(1, dt * 8); continue; }
                if (m < 0.7f && m > 0.001f) step += off / m * (0.7f - m) * Mathf.Min(1, dt * 8); }
            transform.position += step;
        }
        if (running && vel > RunSpeed * 0.7f && !ranOnce) { ranOnce = true; RunObserved++; }
        // animation
        if (vel < 0.15f)
        {
            if (curAnim == "Walk") Play("Idle", false, 0.25f);
            else if (curAnim == "Idle") anim.speed = idleMul * (Tired ? 0.75f : 1);
            if (actionName != "Se reposer au camp" && !hidden && attackCd < 0.2f && actT <= 0 && curAnim != "Idle" && curAnim != "RecieveHit" && curAnim != "StandUp" && curAnim != "SitDown" && curAnim != "Punch" && curAnim != "Shoot_OneHanded") Play("Idle", false, 0.3f);
        }
        else
        {
            if (curAnim != "Walk") Play("Walk", false, 0.2f);
            // course : foulée plus longue (×1,3) + cadence plus rapide ; marche : cadence = vitesse / vitesse naturelle du clip
            float stride = NatWalk * scaleK * (running && vel > WalkSpeed * 1.2f ? 1.3f : 1f);
            if (anim) anim.speed = Mathf.Clamp(vel / stride, 0.4f, 2.6f);
        }
    }

    void LateUpdate()
    {
        if (!pivot || !alive) return;
        float dt = Time.deltaTime;
        // posture : penché en avant en courant, voûté quand épuisé, petit rebond de foulée
        float wantLean = running && vel > 1.8f ? 11f : Tired ? 7f : vel > 0.2f ? 3f : 0;
        if (stunT > 0) wantLean = -9f;
        lean = Mathf.Lerp(lean, wantLean, dt * 6);
        bob = running && vel > 1.8f ? Mathf.Abs(Mathf.Sin(Time.time * 9f)) * 0.04f : 0;
        if (Tired && vel < 0.2f) bob = Mathf.Sin(Time.time * 4f) * 0.012f; // essoufflé
        pivot.localRotation = Quaternion.Euler(lean, 0, 0);
        pivot.localPosition = new Vector3(0, bob, 0);
        // regard vers la menace / la cible (os Head, angle limité)
        var look = target && target.alive ? target : lastAttacker && lastAttacker.alive ? lastAttacker : null;
        float wl = look && Vector3.Distance(look.transform.position, transform.position) < 15 ? 1 : 0;
        lookW = Mathf.MoveTowards(lookW, wl, dt * 3);
        if (head && look && lookW > 0.01f)
        {
            var d = look.transform.position - transform.position; d.y = 0;
            float yaw = Mathf.Clamp(Vector3.SignedAngle(transform.forward, d, Vector3.up), -55, 55);
            head.rotation = Quaternion.AngleAxis(yaw * lookW, Vector3.up) * head.rotation;
        }
    }

    /// Mêlée réaliste : s'approcher à portée, se tourner face à la cible, armer le coup ; les dégâts tombent à l'impact
    /// (≈ 0,3 s plus tard) seulement si la cible est toujours à portée et devant.
    void Fight(HGTribute t, float dt, bool ambush)
    {
        var to = t.transform.position - transform.position; to.y = 0;
        float dist = to.magnitude;
        float range = weapon.range;
        if (pendT >= 0) { Face(t.transform.position, dt, 400); path.Clear(); return; }
        if (dist > range * 0.8f)
        {
            if (dist < 4f) { dest = t.transform.position; path = new List<Vector3> { t.transform.position + -to.normalized * range * 0.6f }; pathIdx = 0; }
            else GoTo(t.transform.position, true);
            return;
        }
        path.Clear();
        Face(t.transform.position, dt, 540);
        if (attackCd > 0) return;
        if (Vector3.Angle(transform.forward, to) > 25) return; // pas de coup de côté
        // anticipe : ne frappe que si la cible sera encore à portée à l'impact
        var predicted = t.transform.position + t.transform.forward * t.vel * 0.24f - transform.position; predicted.y = 0;
        if (!weapon.ranged && predicted.magnitude > range * 0.95f) { path = new List<Vector3> { t.transform.position + t.transform.forward * t.vel * 0.3f }; pathIdx = 0; return; }
        attackCd = 1.25f - 0.5f * sk.agility + (Tired ? 0.5f : 0);
        stamina = Mathf.Max(0, stamina - 5f * (1.2f - sk.stamina));
        Play("Attack", true, 0.1f);
        if (alliance != null && alliance == t.alliance) { game.Betray(this, t, "trahison en plein combat"); }
        hidden = false;
        if (weapon.ranged) { game.Arrow(this, t); pendT = 0.25f; }
        else pendT = 0.24f; // impact du clip Punch (~40 % de 0,75 s)
        pendTarget = t; pendAmbush = ambush;
    }

    void Impact()
    {
        var t = pendTarget; pendTarget = null; pendT = -1;
        if (!t || !t.alive || !alive) return;
        var to = t.transform.position - transform.position; to.y = 0;
        float dist = to.magnitude, ang = Vector3.Angle(transform.forward, to);
        if (!weapon.ranged && (dist > weapon.range + 0.05f || ang > 50)) { Whiffs++; return; } // coup dans le vide : la cible a bougé
        float acc = weapon.ranged ? 0.3f + 0.6f * sk.ranged - 0.25f * t.sk.agility : 0.68f + 0.3f * sk.melee - 0.25f * t.sk.agility * (t.Tired ? 0.4f : 1);
        if (pendAmbush && hidden) acc += 0.35f;
        if (t.stunT > 0 || t.Down) acc += 0.25f;
        if (Random.value < acc)
        {
            float dmg = weapon.dmg * (weapon.ranged ? 1.3f : 1.7f) * (0.6f + (weapon.ranged ? sk.ranged : sk.melee)) * (pendAmbush ? 1.5f : 1);
            if (Random.value < 0.25f * sk.melee && !weapon.ranged) t.bleeding += 0.6f;
            if (!weapon.ranged)
            {
                Hits++;
                MaxHitDist.TryGetValue(weapon.name, out var md); MaxHitDist[weapon.name] = Mathf.Max(md, dist);
                if (dist > weapon.range + 0.05f || ang > 50) BadHits.Add($"{weapon.name} {dist:0.00} m {ang:0}°");
            }
            t.Hurt(dmg, this, weapon == HGWeapon.Fists ? "roué de coups" : "tué à l'arme (" + weapon.name + ")");
        }
        else if (!weapon.ranged)
        {
            // esquive visible : pas de côté
            Misses++;
            t.sideStepV = Quaternion.Euler(0, Random.value < .5f ? 90 : -90, 0) * to.normalized * 2.2f; t.sideStepT = 0.18f;
            if (t.alive) { t.lastAttacker = this; t.target = this; t.replanT = Mathf.Min(t.replanT, 0.3f); }
        }
    }

    public void Hurt(float dmg, HGTribute by, string cause)
    {
        if (!alive) return;
        hp -= dmg;
        if (hp <= 0) { Die(by, cause); return; }
        if (by != null && dmg > 2) React(by, dmg);
    }

    /// Réaction humaine : encaisse (flinch), recule, se tourne vers l'agresseur, puis riposte / fuit / appelle ses alliés / supplie.
    void React(HGTribute by, float dmg)
    {
        HitReactions++;
        lastAttacker = by; pendT = -1; pendTarget = null; path.Clear();
        var away = transform.position - by.transform.position; away.y = 0; away = away.sqrMagnitude > 0.001f ? away.normalized : -transform.forward;
        knockVel = away * (0.45f + dmg / 30f);
        bool heavy = dmg >= 19 || (hp < 25 && Random.value < 0.3f);
        if (heavy && anim && anim.HasState(0, Animator.StringToHash("SitDown")))
        {
            Knockdowns++; knockT = 1.9f - 0.6f * sk.agility; Play("SitDown", true, 0.08f); anim.speed = 2.2f; knockVel *= 1.2f;
        }
        else { stunT = Mathf.Clamp(0.3f + dmg / 40f, 0.3f, 0.9f) * (1.2f - 0.4f * sk.stamina); Play("Hit", true, 0.05f); }
        OnHitReaction?.Invoke(this, by);
        // réponse selon la personnalité
        bool outmatched = by.Threat > Threat * 1.1f || hp < 30;
        if (hp < 28 && outmatched && pers.A > 0.6f && Random.value < 0.5f)
        {
            Begs++; game.Feed($"{tName} supplie {by.tName} de l'épargner…");
            if (by.pers.A > 0.55f && by.hunger < 80 && game.alive > 3) { Spares++; by.spared = this; by.spareUntil = game.time + 20; by.target = null; by.replanT = 0; game.Feed($"{by.tName} l'épargne et s'éloigne."); }
            fleeFrom = by; fleeT = 6; Flees++; replanT = 0; return;
        }
        if (outmatched && (pers.N > 0.65f || hp < 25))
        {
            fleeFrom = by; fleeT = 4 + 4 * pers.N; Flees++; replanT = 0;
            if (Random.value < 0.3f) game.Feed($"{tName} prend la fuite devant {by.tName} !");
            return;
        }
        if (alliance != null && pers.E > 0.45f && game.time - lastCallT > 8)
        {
            lastCallT = game.time; AllyCalls++;
            foreach (var m in alliance.members) if (m != this && m.alive && Vector3.Distance(m.transform.position, transform.position) < 25) { m.target = by; m.lastAttacker = by; m.replanT = 0; }
            game.Feed($"{tName} appelle ses alliés à l'aide contre {by.tName} !");
        }
        target = by; replanT = Mathf.Min(replanT, 0.2f);
    }

    void Die(HGTribute by, string cause)
    {
        alive = false; hp = 0; deathTime = game.time; deathCause = cause; killedBy = by ? by.tName : "";
        path.Clear(); vel = 0; running = false;
        // chute : s'effondre (SitDown accéléré) puis bascule en arrière jusqu'au sol
        if (by) { var away = transform.position - by.transform.position; away.y = 0; if (away.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(-away); }
        Play("Death", true, 0.08f); if (anim) anim.speed = 1.8f; fallT = 0;
        if (by) by.kills++;
        if (heldWeapon) Destroy(heldWeapon);
        game.OnDeath(this, by);
    }

    public bool Fallen => !alive && fallT > 1.0f && pivot && pivot.localEulerAngles.x > 180 && pivot.localEulerAngles.x < 285;

    void DeathFall(float dt)
    {
        if (fallT < 0 || !pivot) return;
        fallT += dt;
        float k = Mathf.Clamp01((fallT - 0.2f) / 0.55f); k = k * k; // accélère comme une vraie chute
        float bounce = fallT > 0.75f && fallT < 0.95f ? Mathf.Sin((fallT - 0.75f) / 0.2f * Mathf.PI) * 4f : 0;
        pivot.localRotation = Quaternion.Euler(-88f * k + bounce, 0, 0);
        pivot.localPosition = new Vector3(0, 0.12f * k, 0);
        if (fallT > 1.3f && anim && anim.speed > 0) anim.speed = 0;
    }

    /// Mot d'état court pour la bulle au-dessus de la tête.
    public string StateWord()
    {
        if (Down) return "À terre !";
        if (stunT > 0) return "Touché !";
        if (fleeT > 0 && fleeFrom) return "Fuit " + fleeFrom.tName.Split(' ')[0];
        if (exhausted) return "Épuisé";
        switch (actionName)
        {
            case "Attaquer": case "Attaquer à mains nues": case "Tendre une embuscade":
                if (target && Vector3.Distance(target.transform.position, transform.position) < 3) return "Combat " + target.tName.Split(' ')[0];
                return (running ? "Chasse " : "Traque ") + (target ? target.tName.Split(' ')[0] : "");
            case "Boire": return "Boit"; case "Manger": return "Mange"; case "Se soigner": return "Se soigne";
            case "Remplir sa gourde": return "Va à l'eau"; case "Cueillir des baies": return "Cueille";
            case "Piller la Corne d'abondance": return "Pille la Corne"; case "Fouiller une caisse": case "Fouiller du matériel": return "Fouille";
            case "Se cacher": return hidden ? "Caché" : "Se cache"; case "Se reposer au camp": return "Se repose";
            case "Faire un feu": return "Fait un feu"; case "Poser un piège": return "Pose un piège"; case "Rejoindre la zone": return "Rejoint la zone";
        }
        var al = ally; if (al) return "Allié de " + al.tName.Split(' ')[0];
        return running ? "Court" : vel > 0.2f ? "Marche" : "Observe";
    }
}

public class HGAlliance
{
    public List<HGTribute> members = new List<HGTribute>();
    public string Name => string.Join(" & ", members.Where(m => m.alive).Select(m => m.tName.Split(' ')[0]));
}
