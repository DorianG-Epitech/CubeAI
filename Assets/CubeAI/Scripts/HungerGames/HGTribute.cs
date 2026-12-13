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
    public Animator anim; public Transform handR; GameObject heldWeapon;
    Vector3 dest; List<Vector3> path = new List<Vector3>(); int pathIdx; float replanT, attackCd, actT;
    List<HGAction> plan; int planStep;
    public Vector3 spawnPos;
    string curAnim = "";
    public string CurAnim => curAnim;
    public static readonly HashSet<string> Played = new HashSet<string>();
    public static readonly HashSet<string> ActionsSeen = new HashSet<string>();
    public static int PlansMade;
    public GameObject HeldWeapon => heldWeapon;
    public GameObject body;

    public float Speed => (2.2f + 2.2f * sk.agility) * (stamina > 20 ? 1 : 0.6f) * (game.biome.id == HGBiome.ToundraGelee ? 0.85f : 1);
    public float Threat => (weapon.dmg / 16f) * 0.5f + sk.Power * 0.5f + hp / 400f;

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
        var go = Q.Spawn("UACP/" + modelPath, transform, Vector3.zero, 0, 1);
        body = go;
        if (!go) { var c = GameObject.CreatePrimitive(PrimitiveType.Capsule); c.transform.SetParent(transform, false); c.transform.localPosition = Vector3.up; Destroy(c.GetComponent<Collider>()); return; }
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length > 0)
        {
            var b = rs[0].bounds; foreach (var rr in rs) b.Encapsulate(rr.bounds);
            float k = (1.6f + 0.25f * sk.stamina) / Mathf.Max(0.05f, b.size.y);
            go.transform.localScale *= k;
            b = rs[0].bounds; foreach (var rr in rs) b.Encapsulate(rr.bounds);
            go.transform.position += Vector3.up * (transform.position.y - b.min.y);
        }
        foreach (var sr in go.GetComponentsInChildren<SkinnedMeshRenderer>()) sr.updateWhenOffscreen = true;
        anim = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
        anim.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("Q/Ctrl/UACP/" + modelPath);
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        handR = go.GetComponentsInChildren<Transform>().FirstOrDefault(t => { var n = t.name.ToLower(); return (n.Contains("hand") || n.Contains("fist") || n.Contains("palm")) && (n.EndsWith(".r") || n.EndsWith("_r") || n.Contains("right") || n.EndsWith("r")) && !n.Contains("arm"); });
        var cap = gameObject.AddComponent<CapsuleCollider>(); cap.height = 1.8f; cap.radius = 0.35f; cap.center = Vector3.up * 0.9f; cap.isTrigger = true;
        gameObject.layer = Layers.Npc;
        Play("Idle");
    }

    public bool Play(string st, bool restart = false)
    {
        if (!anim || anim.runtimeAnimatorController == null) return false;
        string[] cands = st switch
        {
            "Attack" => weapon.ranged ? new[] { "Shoot_OneHanded", "Shoot", "Punch", "Sword" } : weapon == HGWeapon.Fists ? new[] { "Punch", "Sword" } : new[] { "Sword", "Sword_Slash", "Punch" },
            "Hit" => new[] { "RecieveHit", "HitReact", "HitRecieve", "HitReceive", "Hit" },
            "Death" => new[] { "Death", "Defeat", "Die" },
            "Victory" => new[] { "Victory", "Yes", "Wave", "Dance", "Jump" },
            "Work" => new[] { "Interact", "PickUp", "Punch", "Idle" },
            "Sit" => new[] { "SitDown", "Sit", "Crouch", "Idle" },
            "Wave" => new[] { "Wave", "Yes", "Idle" },
            "Run" => new[] { "Run", "Walk" },
            _ => new[] { st, "Idle" }
        };
        foreach (var c in cands)
        {
            if (!anim.HasState(0, Animator.StringToHash(c))) continue;
            if (c == curAnim && !restart) return true;
            curAnim = c; anim.CrossFadeInFixedTime(c, 0.15f, 0, 0); Played.Add(c); if (c != "Walk") anim.speed = 1; return true;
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
        if ((ws & HGF.InZone) == 0) return (HGF.InZone, "Survivre à la zone");
        if (hp < 40 || bleeding > 0) { if (enemy && enemy.Threat > Threat * 1.2f) return (HGF.Hidden, "Fuir et se cacher"); return (HGF.Healthy, "Se soigner"); }
        if (thirst > 60) return (HGF.Hydrated, "Boire");
        if (hunger > 65) return (HGF.Fed, "Manger");
        if (exposure > 60) return (HGF.Warm, "Se réchauffer");
        if (enemy)
        {
            float want = pers.Aggressiveness * 0.6f + pers.Bravery * 0.4f + (Threat - enemy.Threat) * 0.8f + (game.alive <= 4 ? 0.4f : 0);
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

    void Update()
    {
        if (!alive || game == null || !game.running) return;
        float dt = Time.deltaTime; float day = dt / game.dayLength;
        // besoins
        float heat = game.biome.id == HGBiome.DesertAride || game.biome.id == HGBiome.Volcan ? 2f : 1f;
        hunger = Mathf.Min(100, hunger + day * 55 * (1.2f - sk.survival * 0.4f));
        thirst = Mathf.Min(100, thirst + day * 75 * heat * (1.2f - sk.survival * 0.4f));
        if (game.biome.id == HGBiome.ToundraGelee) exposure = Mathf.Min(100, exposure + day * 60 * (1.1f - sk.survival * 0.5f));
        if (game.biome.id == HGBiome.Volcan && Random.value < dt * 0.02f) Hurt(3, null, "brûlures (cendres)");
        if (hunger >= 100) Hurt(dt * 1.5f, null, "famine");
        if (thirst >= 100) Hurt(dt * 2.5f, null, "déshydratation");
        if (exposure >= 100) Hurt(dt * 2f, null, "hypothermie");
        if (bleeding > 0) { Hurt(dt * bleeding, null, "hémorragie"); bleeding = Mathf.Max(0, bleeding - dt * 0.05f * (1 + sk.survival)); }
        if (!game.InZone(transform.position, 0)) Hurt(dt * game.zoneDps, null, "champ de force");
        stamina = Mathf.Clamp(stamina - (path.Count > 0 ? dt * 4 * (1.3f - sk.stamina) : -dt * 6), 0, 100);
        morale = Mathf.Clamp(morale + (alliance != null ? dt * 0.3f : -dt * 0.15f * pers.N), 0, 100);
        if (!alive) return;
        attackCd -= dt;
        replanT -= dt;
        if (replanT <= 0 || plan == null) { replanT = 1.2f + Random.value; Replan(); }
        if (plan != null && planStep < plan.Count) Execute(plan[planStep], dt);
        Move(dt);
        game.CheckTraps(this);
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
                GoTo(game.cornucopia + (transform.position - game.cornucopia).normalized * 2.2f, true);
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
            case "Se reposer au camp": Play("Sit"); actT += dt; hp = Mathf.Min(100, hp + dt * 1.5f); stamina = Mathf.Min(100, stamina + dt * 10); if (actT > 6) StepDone(); break;
            case "Faire un feu": Work(2.5f, () => { exposure = Mathf.Max(0, exposure - 70); game.SpawnFire(transform.position + transform.forward); }); break;
            case "Se cacher":
                { var hpos = game.NearestCover(transform.position); GoTo(hpos); if (Arrived(1.5f)) { hidden = true; Play("Sit"); actT += dt; if (actT > 3) StepDone(); } }
                break;
            case "Poser un piège": Work(2f, () => { kits--; traps++; game.PlaceTrap(this, transform.position + transform.forward * 1.2f); }); break;
            case "Tendre une embuscade":
            case "Attaquer":
            case "Attaquer à mains nues":
                if (target == null || !target.alive) { target = game.NearestEnemy(this, 30); if (target == null) { StepDone(); break; } }
                Fight(target, dt, a.name == "Tendre une embuscade");
                if (target == null || !target.alive) StepDone();
                break;
            default: StepDone(); break;
        }
    }

    void Work(float dur, System.Action done)
    {
        path.Clear(); Play("Work");
        actT += Time.deltaTime;
        if (actT >= dur) { done(); StepDone(); }
    }

    bool Arrived(float r) => (new Vector3(dest.x, 0, dest.z) - new Vector3(transform.position.x, 0, transform.position.z)).magnitude <= r;

    public void GoTo(Vector3 p, bool run = false)
    {
        p.y = 0;
        if (path.Count > 0 && (p - dest).sqrMagnitude < 1f) return;
        dest = p; pathIdx = 0;
        path = Nav.Ready ? Nav.FindPath(transform.position, p) : new List<Vector3> { p };
    }

    void Move(float dt)
    {
        if (path.Count == 0 || pathIdx >= path.Count) { if (actionName != "Se reposer au camp" && !hidden && curAnim != "Death" && attackCd < 0.2f && actT <= 0) Play("Idle"); return; }
        var to = path[pathIdx]; to.y = transform.position.y;
        var d = to - transform.position;
        if (d.magnitude < 0.3f) { pathIdx++; return; }
        float sp = Speed * (stamina > 30 && (goalName.StartsWith("Fuir") || goalName.StartsWith("Éliminer") || actionName.StartsWith("Piller")) ? 1.35f : 1f);
        transform.position += d.normalized * Mathf.Min(d.magnitude, sp * dt);
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(new Vector3(d.x, 0, d.z)), dt * 8);
        Play(sp > 3.2f ? "Run" : "Walk");
        if (anim && curAnim == "Walk") anim.speed = Mathf.Clamp(sp / 2.4f, 0.8f, 2.4f);
    }

    void Fight(HGTribute t, float dt, bool ambush)
    {
        float dist = Vector3.Distance(transform.position, t.transform.position);
        float range = weapon.range;
        if (dist > range) { GoTo(t.transform.position, true); return; }
        path.Clear();
        var look = t.transform.position - transform.position; look.y = 0;
        if (look.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(look);
        if (attackCd > 0) return;
        attackCd = 1.4f - 0.6f * sk.agility;
        Play("Attack", true);
        if (alliance != null && alliance == t.alliance) { game.Betray(this, t, "trahison en plein combat"); }
        float acc = weapon.ranged ? 0.3f + 0.6f * sk.ranged - 0.25f * t.sk.agility : 0.55f + 0.35f * sk.melee - 0.3f * t.sk.agility;
        if (ambush && hidden) acc += 0.35f;
        hidden = false;
        if (weapon.ranged) game.Arrow(this, t);
        if (Random.value < acc)
        {
            float dmg = weapon.dmg * (0.6f + (weapon.ranged ? sk.ranged : sk.melee)) * (ambush ? 1.5f : 1);
            if (Random.value < 0.25f * sk.melee && !weapon.ranged) t.bleeding += 0.6f;
            t.Hurt(dmg, this, weapon == HGWeapon.Fists ? "roué de coups" : "tué à l'arme (" + weapon.name + ")");
            if (t.alive) { t.target = this; t.replanT = Mathf.Min(t.replanT, 0.2f); }
        }
    }

    public void Hurt(float dmg, HGTribute by, string cause)
    {
        if (!alive) return;
        hp -= dmg;
        if (by != null && dmg > 2) Play("Hit", true);
        if (hp <= 0) Die(by, cause);
    }

    void Die(HGTribute by, string cause)
    {
        alive = false; hp = 0; deathTime = game.time; deathCause = cause; killedBy = by ? by.tName : "";
        path.Clear(); Play("Death");
        if (by) by.kills++;
        if (heldWeapon) Destroy(heldWeapon);
        game.OnDeath(this, by);
    }
}

public class HGAlliance
{
    public List<HGTribute> members = new List<HGTribute>();
    public string Name => string.Join(" & ", members.Where(m => m.alive).Select(m => m.tName.Split(' ')[0]));
}
