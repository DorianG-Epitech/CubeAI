using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// État symbolique pour le planificateur GOAP Hunger Games (bitmask).

/// Un tribut : modèle Ultimate Animated Character Pack, besoins, compétences, personnalité OCEAN et planificateur GOAP (voir HGPlan.cs).
public partial class HGTribute : MonoBehaviour
{
    public HGGame game;
    public string tName, model; public int district, kills, betrayals, index; public bool isViewer; public string viewerHandle = "";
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
    public float lastCallT = -99; int strafeDir = 1;

    const float NatRun = 2.97f; // clip Run (UACP 2019) : foulée 1,31 / 0,88 s, calibrée sur la marche (HGEditor.Measure → uacp_measure_2019.txt)
    public static int RunAnimFrames;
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
            float k = (1.68f + 0.22f * sk.stamina) / Mathf.Max(0.05f, b.size.y);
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
            "Attack" => weapon.ranged ? new[] { "Shoot_OneHanded", "Punch" } : weapon == HGWeapon.Fists ? new[] { "Punch" } : new[] { "SwordSlash", "Punch" },
            "Hit" => new[] { "RecieveHit" },
            "Death" => new[] { "Death", "SitDown", "Defeat" },
            "Victory" => new[] { "Victory", "Idle" },
            "Work" => new[] { "PickUp", "Idle" },
            "Sit" => new[] { "SitDown", "Idle" },
            "Run" => new[] { "Run", "Walk" },
            _ => new[] { st, "Idle" }
        };
        foreach (var c in cands)
        {
            if (!anim.HasState(0, Animator.StringToHash(c))) continue;
            if (c == curAnim && !restart) return true;
            curAnim = c; anim.CrossFadeInFixedTime(c, fade, 0, c == "Walk" || c == "Idle" || c == "Run" ? Random.value * 0.8f : 0f); Played.Add(c);
            if (c != "Walk" && c != "Run") anim.speed = c == "Idle" ? idleMul * (Tired ? 0.75f : 1) : c == "SwordSlash" ? 1.6f : 1;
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
        if (weapon.ranged) s |= HGF.HasBow;
        if (weapon.ranged || weapon.dmg >= 12) s |= HGF.WellArmed;
        if (food > 0) s |= HGF.HasFood; if (water > 0) s |= HGF.HasWater; if (kits > 0) s |= HGF.HasKit;
        if (wood > 0) s |= HGF.HasWood; if (stone > 0) s |= HGF.HasStone;
        if (hunger < 50) s |= HGF.Fed; if (thirst < 50) s |= HGF.Hydrated; if (hp > 60 && bleeding <= 0) s |= HGF.Healthy;
        if (game.InZone(transform.position, Mathf.Min(3, game.zoneRadius * 0.4f)) && !game.FireNear(transform.position, 8)) s |= HGF.InZone; if (hidden && cover != null) s |= HGF.Hidden;
        if (cover != null && Dist(cover.pos) < 1.6f) s |= HGF.AtCover;
        if (stamina > 35) s |= HGF.Rested; if (exposure < 50) s |= HGF.Warm;
        if (game.time < scoutedUntil) s |= HGF.Scouted; if (game.time < luredUntil) s |= HGF.TargetLured; if (game.time < flankedUntil) s |= HGF.Flanked;
        if (MyTrap() != null) s |= HGF.TrapSet;
        if (cThreat == null || !cThreat.alive || Dist(cThreat.transform.position) > 18 || (hidden && cover != null && !game.CanSee(cThreat, this, cThreat.VisionRange))) s |= HGF.Safe;
        if (alliance != null && Vector3.Distance(alliance.camp, transform.position) < 6) s |= HGF.WithGroup;
        return s;
    }

    // ---------------- GOAP : contexte, buts à utilité, planification
    Vector3 pos => transform.position;
    public float Dist(Vector3 p) { var d = p - pos; d.y = 0; return d.magnitude; }
    /// Coût d'un trajet (≈ 1 par 8 m, pénalité de montée et d'agilité).
    public float Travel(Vector3 p) => Dist(p) / 8f * (1.25f - 0.35f * sk.agility) + Mathf.Max(0, HGArena.H(p.x, p.z) - pos.y) * 0.15f;
    // contexte évalué à chaque planification (utilisé par les coûts et préconditions des actions)
    public Vector3 cZone, cForage, cWater, cTrapSpot; public Vector3? cCrate, cWood, cStone, cHigh;
    public HGCover cCover; public HGTribute cTarget, cThreat, cAlly, cVictim, cCorpse; public bool cEnemyNear; public float cCornDanger;
    public int wood, stone; public HGCover cover; public float scoutedUntil, flankedUntil, luredUntil, ambushWait; public HGTribute knownEnemy; public string role = "";
    public float goalScore; public string topGoals = ""; float goalSince; public bool looted; float idleT; HGAction curAction;
    public static int CoverUses, Flanks, FocusFire, Shares, AllyHeals, Rescues, GuardShifts, Steals, Crafts, Scouts, Lures, Repositions, PlanLenSum, PlanCount, MaxPlanLen;
    public static float IdleNearFight; public static int IdleLogs, Footwork; float lastIdleLog = -99; public static readonly Dictionary<string, float> IdleBy = new Dictionary<string, float>();
    public static readonly HashSet<string> GoalsSeen = new HashSet<string>();
    public bool VulnerableActivity => actionName == "Se reposer à l'abri" || actionName == "Manger" || actionName == "Boire" || actionName == "Se soigner" || actionName == "Panser ses plaies";
    public float VisionRange => (22 + 14 * sk.tactics + (game.time < scoutedUntil ? 10 : 0)) * (game.Night ? 0.6f : 1) * (game.fogT > 0 ? 0.5f : 1);
    public HGTrap MyTrap() => game.trapsList.FirstOrDefault(tr => tr.owner == this);
    public HGTribute FlankPartner() => alliance == null || cTarget == null ? null : alliance.Alive.FirstOrDefault(m => m != this && m.target == cTarget && Vector3.Distance(m.transform.position, cTarget.transform.position) < 4);
    static string F(HGTribute t) => t ? t.tName.Split(' ')[0] : "?";

    void BuildContext()
    {
        cZone = game.zoneCenter + (pos - game.zoneCenter).normalized * game.zoneRadius * 0.4f;
        if (game.FireNear(pos, 12)) { var away = pos - game.firePos; away.y = 0; cZone = pos + Vector3.ProjectOnPlane(game.fireDir, Vector3.up).normalized * 14 + away.normalized * 2; }
        var en = game.NearestEnemy(this, VisionRange);
        // bain de sang : dans la mêlée autour de la Corne, on repère l'adversaire le plus proche même derrière la structure
        if (!en && game.time < 60 && Vector3.Distance(pos, game.cornucopia) < 25) en = game.NearestEnemy(this, 12, true);
        if (en && en == spared && game.time < spareUntil) en = null;
        cThreat = lastAttacker && lastAttacker.alive && Dist(lastAttacker.transform.position) < 14 ? lastAttacker : en;
        cEnemyNear = cThreat != null && Dist(cThreat.transform.position) < 15;
        cCover = game.BestCover(this, cThreat);
        cWater = game.NearestWater(pos); cForage = game.NearestForage(pos);
        var cr = game.NearestCrate(pos); cCrate = cr != null ? cr.pos : (Vector3?)null;
        cWood = game.NearestOf(game.woodSrc, pos, 45); cStone = game.NearestOf(game.stoneSrc, pos, 45); cHigh = game.NearestOf(game.highPts, pos, 45);
        cTrapSpot = cWater + (pos - cWater).normalized * 3.5f;
        cCornDanger = game.tributes.Count(o => o != this && o.alive && (alliance == null || o.alliance != alliance) && Vector3.Distance(o.transform.position, game.cornucopia) < 10);
        cCorpse = game.tributes.Where(o => !o.alive && !o.looted && Dist(o.transform.position) < 30 && game.InZone(o.transform.position, 2)).OrderBy(o => Dist(o.transform.position)).FirstOrDefault();
        cVictim = game.tributes.Where(o => o != this && o.alive && (alliance == null || o.alliance != alliance) && o.food + o.water > 0 && (o.VulnerableActivity || o.hidden) && Dist(o.transform.position) < 25).OrderBy(o => Dist(o.transform.position)).FirstOrDefault();
        cAlly = null;
    }

    List<(string n, int g, float s, HGTribute tg, HGTribute ally)> Goals(int ws)
    {
        var L = new List<(string, int, float, HGTribute, HGTribute)>();
        float hpN = hp / 100f; bool nearFight = game.FightNear(pos, 15); bool endgame = game.alive <= 6 || game.zoneRadius < 22 || game.finale; float squeeze = Mathf.Clamp01(1 - game.zoneRadius / 50f); var al = alliance;
        float Sq(float v) => v * v;
        if ((ws & HGF.InZone) == 0) L.Add((game.FireNear(pos, 9) ? "Fuir l'incendie" : "Survivre à la zone", HGF.InZone, 2.2f, null, null));
        bool career = alliance != null && alliance.careers;
        float bloodbath = game.time < 40 && Vector3.Distance(pos, game.cornucopia) < 22 ? 1 : 0;
        if (bloodbath > 0 && !career && pers.Bravery + sk.melee + sk.agility * 0.5f < 0.85f && weapon == HGWeapon.Fists)
            L.Add(("Fuir le bain de sang", HGF.Hidden, 0.95f + pers.N * 0.4f, cThreat, null));
        if (bloodbath > 0 && weapon == HGWeapon.Fists && game.cornucopiaOpen && (career || pers.Bravery > 0.5f)) L.Add(("Foncer à la Corne", HGF.WellArmed, 1.3f + pers.Bravery * 0.3f, null, null)); // les plus faibles filent vers les bois
        if (game.feastT > 0 && (game.finale || food + water == 0 || kits == 0 || pers.Aggressiveness > 0.6f || career)) L.Add(("Aller au festin", HGF.HasKit, 0.75f + (game.finale ? 1.2f : 0) + pers.Aggressiveness * 0.4f + (food + water == 0 ? 0.4f : 0), null, null));
        if (game.Night && !nearFight) { L.Add(("Passer la nuit à l'abri", HGF.Hidden, 0.45f + pers.C * 0.2f + (career ? -0.3f : 0), null, null)); }
        var th = cThreat;
        if (th)
        {
            float ratio = th.Threat / Mathf.Max(0.05f, Threat);
            float fear = Mathf.Clamp01((ratio - 0.9f) * 1.2f + (1 - hpN) * 0.8f + pers.N * 0.3f - pers.Bravery * 0.35f) * (Dist(th.transform.position) < 15 ? 1 : 0.5f);
            if (fleeT > 0) fear = Mathf.Max(fear, 0.95f);
            float pTh = EstimateOdds(th, out _, out _, out _); string necTh = Necessity(th);
            // rapport de force défavorable : la fuite devient plus attirante, sauf extrême nécessité
            float bad = Mathf.Clamp01((0.5f - pTh) * 2f) * (necTh == null ? 1f : 0.15f);
            L.Add(("Fuir " + F(th), HGF.Safe, 0.35f + fear * 1.3f + bad * (0.5f + pers.N * 0.3f + (1 - pers.Bravery) * 0.3f), th, null));
            float want = (bloodbath > 0 && (career || weapon != HGWeapon.Fists) ? 0.6f : 0) + (career && th.alliance != alliance ? 0.35f : 0) + (game.alive == 2 ? 1.5f : 0) + pers.Aggressiveness * 0.55f + pers.Bravery * 0.35f + (Threat - th.Threat) * 0.9f + (endgame ? 0.45f : 0) - (Tired ? 0.2f : 0) + (th == lastAttacker ? 0.45f : 0) + (al != null && al.focus == th ? 0.35f : 0) - (1 - hpN) * 0.5f;
            L.Add(((th == lastAttacker ? "Riposter contre " : "Éliminer ") + F(th), HGF.TargetDown, 0.3f + want + OddsMod(th, 1.6f), th, null));
            if (pTh < OddsMin && necTh == null)
            {
                // combat défavorable : attendre une meilleure occasion (embuscade, piège, hauteur, renforts)
                if (cCover != null) L.Add(("Tendre une embuscade à " + F(th), HGF.TargetDown, 0.45f + sk.stealth * 0.6f + pers.C * 0.2f + (hidden ? 0.3f : 0), th, null));
                if (MyTrap() != null) L.Add(("Attirer " + F(th) + " dans le piège", HGF.TargetLured, 0.55f + sk.tactics * 0.4f, th, null));
                if (cHigh.HasValue) L.Add(("Prendre la hauteur", HGF.Scouted, 0.4f + sk.tactics * 0.4f, th, null));
                if (al != null && al.Alive.Count(m => m != this && Dist(m.transform.position) > 12) > 0) L.Add(("Attendre des renforts", HGF.WithGroup, 0.5f + pers.A * 0.3f, th, null));
            }
            L.Add(("Se mettre à couvert", HGF.Hidden, 0.2f + fear * 0.9f + sk.stealth * 0.3f, th, null));
        }
        if (al != null)
        {
            if (al.HelpActive(game.time) && al.helpVictim != this && al.helpAttacker && al.helpAttacker.alive) { float pH = EstimateOdds(al.helpAttacker, out _, out _, out _); if (pH >= OddsMin || Necessity(al.helpAttacker) != null || pers.Bravery + pers.A > 1.65f) L.Add(("Secourir " + F(al.helpVictim), HGF.AllyHelped, 0.95f + pers.A * 0.35f + pers.Bravery * 0.3f - (1 - hpN) * 0.6f + OddsMod(al.helpAttacker, 1.8f), al.helpAttacker, al.helpVictim)); }
            var hurt = al.Alive.Where(m => m != this && m.hp < 55).OrderBy(m => m.hp).FirstOrDefault();
            if (hurt && kits > 0) L.Add(("Soigner " + F(hurt), HGF.AllyHelped, 0.45f + pers.A * 0.5f + (1 - hurt.hp / 100f) * 0.4f, null, hurt));
            var hungry = al.Alive.FirstOrDefault(m => m != this && (m.hunger > 60 || m.thirst > 70) && m.food == 0);
            if (hungry && food > 0 && hunger < 60) L.Add(("Partager avec " + F(hungry), HGF.AllyFed, 0.35f + pers.A * 0.55f, null, hungry));
            if (al.guard == this) L.Add(("Monter la garde", HGF.Guarding, 0.8f + pers.C * 0.2f, null, null));
            if (Vector3.Distance(al.camp, pos) > 16 && !nearFight) L.Add(("Rejoindre le groupe", HGF.WithGroup, 0.38f + pers.E * 0.25f, null, null));
            if (al.focus && al.focus.alive && al.focus != th && Dist(al.focus.transform.position) < 30) L.Add(("Attaque groupée sur " + F(al.focus), HGF.TargetDown, 0.5f + pers.Aggressiveness * 0.3f + (Threat - al.focus.Threat) * 0.6f + (role == "chasseur" ? 0.2f : 0) + OddsMod(al.focus, 1.6f), al.focus, null));
        }
        L.Add(("Boire", HGF.Hydrated, Sq(thirst / 100f) * 1.75f + (thirst > 72 ? 0.9f : 0), null, null));
        L.Add(("Manger", HGF.Fed, Sq(hunger / 100f) * 1.5f + (hunger > 78 ? 0.7f : 0), null, null));
        L.Add(("Se soigner", HGF.Healthy, Mathf.Pow(1 - hpN, 1.4f) * 1.5f + bleeding * 0.4f, null, null));
        if (exposure > 15) L.Add(("Se réchauffer", HGF.Warm, Sq(exposure / 100f) * 1.5f, null, null));
        L.Add(("Récupérer", HGF.Rested, Sq(1 - stamina / 100f) * 1.1f, null, null));
        if (weapon == HGWeapon.Fists) L.Add(("Trouver une arme", HGF.Armed, 0.68f + (endgame ? 0.25f : 0) + pers.Aggressiveness * 0.1f, null, null));
        else if ((ws & HGF.WellArmed) == 0) L.Add(("Mieux s'armer", HGF.WellArmed, 0.22f + sk.crafting * 0.35f, null, null));
        if (food == 0) L.Add(("Faire des provisions", HGF.HasFood, 0.28f + pers.C * 0.2f + (role == "cueilleur" ? 0.25f : 0), null, null));
        if (water == 0) L.Add(("Faire des réserves d'eau", HGF.HasWater, 0.3f + pers.C * 0.2f + (role == "cueilleur" ? 0.25f : 0) + (game.biome.id == HGBiome.DesertAride || game.biome.id == HGBiome.Volcan ? 0.2f : 0), null, null));
        if (game.time > scoutedUntil) L.Add(("Repérer le terrain", HGF.Scouted, 0.12f + sk.tactics * 0.35f + (role == "éclaireur" ? 0.3f : 0), null, null));
        if (traps == 0 && sk.crafting > 0.4f) L.Add(("Piéger un sentier", HGF.TrapSet, 0.18f + sk.crafting * 0.4f + (role == "trappeur" ? 0.3f : 0), null, null));
        var prey = BestPrey(endgame);
        if (prey && prey == spared && game.time < spareUntil) prey = null;
        if (prey && (al == null || prey.alliance != al)) { float pP = EstimateOdds(prey, out _, out _, out _); if (pP >= OddsMin || Necessity(prey) != null) L.Add(("Chasser " + F(prey), HGF.TargetDown, 0.1f + pers.Aggressiveness * 0.45f + (endgame ? 0.65f : 0) + squeeze * 0.6f + (role == "chasseur" ? 0.25f : 0) + (Threat - prey.Threat) * 0.5f + (career ? 0.45f : 0) + (game.alive == 2 ? 1.6f : 0) + (game.finale ? Mathf.Clamp01((game.time - game.dayLength * 6.5f) / (game.dayLength * 2f)) * 2.2f : 0) + OddsMod(prey, 1.8f), prey, null)); } // finale : la traque monte avec le temps, les survivants se cherchent
        L.Add(("Se terrer", HGF.Hidden, (0.12f + pers.N * 0.1f + sk.stealth * 0.1f) * (game.finale ? 0.3f : 1f), null, null));
        if (nearFight) L = L.Where(x => x.Item1.StartsWith("Fuir") || x.Item1.StartsWith("Riposter") || x.Item1.StartsWith("Éliminer") || x.Item1.StartsWith("Secourir") || x.Item1.StartsWith("Attaque groupée") || x.Item1.StartsWith("Se mettre") || x.Item1.StartsWith("Survivre") || x.Item1.StartsWith("Soigner") || x.Item1.StartsWith("Chasser") || (x.Item1 == "Boire" && thirst > 72) || (x.Item1 == "Manger" && hunger > 78)).ToList();
        return L;
    }

    void Replan()
    {
        // ne jamais interrompre un travail en cours (boire, remplir sa gourde, cueillir…) sauf combat tout proche :
        // le replanning périodique remettait actT à 0 et ces actions ne finissaient jamais (morts de soif + tributs plantés)
        if (actT > 0 && plan != null && planStep < plan.Count && !game.FightNear(pos, 8)) { replanT = 0.4f; return; }
        BuildContext();
        RefreshOdds();
        int ws = WorldState();
        var goals = Goals(ws).Select(x => (x.n, x.g, s: x.s + (x.n == goalName && game.time - goalSince < 12 ? 0.2f : 0), x.tg, x.ally)).OrderByDescending(x => x.s).ToList();
        topGoals = string.Join(" · ", goals.Take(3).Select(x => $"{x.n} {x.s:0.00}"));
        plan = null;
        foreach (var gl in goals)
        {
            if ((ws & gl.g) == gl.g) continue; // déjà atteint
            cTarget = gl.tg; cAlly = gl.ally;
            if ((gl.g & (HGF.TargetDown | HGF.AllyHelped)) != 0 && gl.g == HGF.TargetDown && cTarget == null) continue;
            var p = HGGoap.Solve(this, ws, gl.g, out _);
            if (p == null || p.Count == 0) continue;
            if (gl.n != goalName) goalSince = game.time;
            goalName = gl.n; goalScore = gl.s; plan = p; target = cTarget ?? (gl.g == HGF.Safe || gl.g == HGF.Hidden ? target : null);
            if (gl.g == HGF.AllyHelped && gl.tg) target = gl.tg;
            GoalsSeen.Add(gl.n.Split(' ')[0] + (gl.n.StartsWith("Se ") || gl.n.StartsWith("Faire") || gl.n.StartsWith("Trouver") || gl.n.StartsWith("Mieux") || gl.n.StartsWith("Repérer") || gl.n.StartsWith("Piéger") || gl.n.StartsWith("Rejoindre") || gl.n.StartsWith("Monter") || gl.n.StartsWith("Attaque") ? " " + gl.n.Split(' ')[1] : ""));
            break;
        }
        planStep = 0; actT = 0;
        if (plan == null) { goalName = "Explorer"; goalScore = 0; planText = "Se repositionner"; plan = new List<HGAction> { Reposition }; }
        else { planText = string.Join(" → ", plan.Select(p => p.name)); PlanCount++; PlanLenSum += plan.Count; MaxPlanLen = Mathf.Max(MaxPlanLen, plan.Count); PlansMade++; }
    }
    static readonly HGAction Reposition = new HGAction { name = "Se repositionner" };

    bool WantRun()
    {
        if (exhausted) return false;
        if (fleeT > 0) return true;
        if (goalName.StartsWith("Fuir") || goalName.StartsWith("Riposter") || goalName.StartsWith("Éliminer") || goalName.StartsWith("Secourir") || goalName.StartsWith("Attaque groupée") || goalName.StartsWith("Survivre") || goalName.StartsWith("Se mettre")) return true;
        if (goalName.StartsWith("Chasser") && target && Dist(target.transform.position) < 14) return true;
        if (actionName == "Prendre à revers" || actionName == "Attirer dans le piège" || actionName == "Se repositionner" && game.FightNear(pos, 15)) return true;
        if (actionName.StartsWith("Piller") && game.time < 40) return true;
        if (!game.InZone(pos, 0)) return true;
        return false;
    }

    void Update()
    {
        if (game == null) return;
        if (!alive) { DeathFall(Time.deltaTime); return; }
        if (!game.running) return;
        if (game.countdown > 0) { vel = 0; if (curAnim != "Idle") Play("Idle"); Face(game.cornucopia, Time.deltaTime, 90); return; } // compte à rebours sur la plateforme
        float dt = Time.deltaTime; float day = dt / game.dayLength;
        float heat = game.biome.id == HGBiome.DesertAride || game.biome.id == HGBiome.Volcan ? 1.15f : 1f;
        hunger = Mathf.Min(100, hunger + day * 38 * (1.2f - sk.survival * 0.4f) * (running ? 1.15f : 1));
        thirst = Mathf.Min(100, thirst + day * 48 * heat * (1.2f - sk.survival * 0.4f) * (running ? 1.2f : 1));
        if (game.biome.id == HGBiome.ToundraGelee) exposure = Mathf.Min(100, exposure + day * 30 * (1.1f - sk.survival * 0.5f) * (running ? 0.6f : 1) * (hidden && cover != null ? 0.5f : 1));
        if (game.biome.id == HGBiome.Volcan && hp > 15 && Random.value < dt * 0.02f) Hurt(3, null, "brûlures (cendres)"); // les cendres blessent, n'achèvent pas
        if (hunger >= 100 && (hp > 22 || game.time > game.dayLength * 4.5f)) Hurt(dt * 0.35f, null, "famine"); // la faim affaiblit puis peut tuer à partir du jour 5
        if (thirst >= 100 && (hp > 22 || game.time > game.dayLength * 4.5f)) Hurt(dt * 0.48f, null, "déshydratation"); // la soif affaiblit puis peut tuer à partir du jour 5
        if (exposure >= 100 && (hp > 22 || game.Night && game.time > game.dayLength * 4.5f)) Hurt(dt * 0.35f, null, "hypothermie"); // le froid affaiblit ; peut tuer la nuit à partir du jour 5
        if (bleeding > 0) { Hurt(dt * bleeding, null, "hémorragie"); bleeding = Mathf.Max(0, bleeding - dt * 0.05f * (1 + sk.survival)); }
        if (!game.InZone(pos, 0) && hp > 12) Hurt(dt * game.zoneDps, null, "champ de force"); // le champ de force rabat et blesse, il n'achève pas (filet de sécurité : jour 9, HGGame)
        if (running && vel > 0.5f) stamina -= dt * 9f * (1.35f - sk.stamina);
        else if (vel > 0.2f) stamina += dt * 2.5f * (0.5f + sk.stamina);
        else stamina += dt * (actionName == "Se reposer à l'abri" || hidden ? 12f : 7f) * (0.5f + sk.stamina);
        stamina = Mathf.Clamp(stamina, 0, 100);
        if (stamina < 8) exhausted = true; else if (stamina > 35) exhausted = false;
        if (running && vel > 0.5f) { MinStaminaRunning = Mathf.Min(MinStaminaRunning, stamina); minStam = Mathf.Min(minStam, stamina); }
        if (!regenCounted && minStam < 80 && stamina > minStam + 15) { regenCounted = true; RegenObserved++; }
        morale = Mathf.Clamp(morale + (alliance != null ? dt * 0.3f : -dt * 0.15f * pers.N), 0, 100);
        if (!alive) return;
        attackCd -= dt; fleeT -= dt; oddsCheckT -= dt;
        if (cover != null && Dist(cover.pos) > 3) { cover.users.Remove(this); cover = null; }
        if (pendT >= 0) { pendT -= dt; if (pendT < 0) Impact(); }
        if (knockT > 0)
        {
            knockT -= dt; vel = 0;
            if (knockT < 0.75f && curAnim == "SitDown") Play("StandUp", true, 0.15f);
            if (knockT <= 0) Play("Idle");
            Recoil(dt); return;
        }
        if (stunT > 0) { stunT -= dt; vel = Mathf.MoveTowards(vel, 0, dt * 8); if (lastAttacker) Face(lastAttacker.transform.position, dt, 540); Recoil(dt); return; }
        Recoil(dt);
        replanT -= dt;
        if (replanT <= 0 || plan == null || planStep >= plan.Count) { replanT = 1.1f + Random.value * 0.6f; Replan(); }
        running = WantRun();
        if (plan != null && planStep < plan.Count) Execute(plan[planStep], dt);
        CombatFootwork();
        Move(dt); Snap();
        game.CheckTraps(this);
        if (!alive) return; // tué par un piège pendant cette frame
        // jamais planté à regarder un combat : mesure + repositionnement forcé
        bool near = game.FightNear(pos, 15);
        bool engaged = target && target.alive && Dist(target.transform.position) < (weapon.ranged ? weapon.range : weapon.range + 0.6f) && (attackCd > 0 || pendT >= 0 || actionName.StartsWith("Att") || actionName.StartsWith("Secourir") || actionName == "Tirer à l'arc" || actionName == "Se repositionner" || actionName == "Tendre une embuscade");
        bool moving = path.Count > 0 && pathIdx < path.Count; // en route (accélère ou tourne vers le prochain point)
        bool busy = engaged || moving || vel > 0.25f || pendT >= 0 || stunT > 0 || knockT > 0 || (hidden && cover != null) || actT > 0 || curAnim == "Punch" || curAnim == "Shoot_OneHanded" || curAnim == "SwordSlash";
        if (near && !busy) { idleT += dt; if (idleT > 0.15f) { IdleNearFight += dt; IdleBy.TryGetValue(actionName, out var q); IdleBy[actionName] = q + dt; } if (idleT > 0.15f) { if (game.time - lastIdleLog > 6 && IdleLogs < 60) { lastIdleLog = game.time; IdleLogs++; Debug.Log($"[HGIDLE] {tName} act={actionName} plan={planText} step={planStep} path={path.Count}/{pathIdx} dest={Dist(dest):0.0} vel={vel:0.00} cd={attackCd:0.0} tgt={(target ? Dist(target.transform.position).ToString("0.0") : "-")} hid={hidden} actT={actT:0.0} anim={curAnim} goal={goalName}"); } plan = new List<HGAction> { Reposition }; planStep = 0; actT = 0; path.Clear(); Repositions++; idleT = 0; replanT = Mathf.Max(replanT, 1.2f); } }
        else idleT = 0;
    }

    /// Près d'un combat, un tribut sans déplacement en cours ne reste jamais planté : il tourne autour de son adversaire
    /// (garde haute, cherche l'ouverture) ou s'écarte du combat en biais, le temps que son plan reprenne la main.
    void CombatFootwork()
    {
        if (actT > 0 || pendT >= 0 || (hidden && cover != null) || (path.Count > 0 && pathIdx < path.Count)) return;
        if (!game.FightNear(pos, 15)) return;
        var foe = target && target.alive && Dist(target.transform.position) < 8 ? target : cThreat && cThreat.alive && Dist(cThreat.transform.position) < 8 ? cThreat : null;
        if (foe && fleeT <= 0 && (alliance == null || foe.alliance != alliance) && !(foe == spared && game.time < spareUntil) && Dist(foe.transform.position) < weapon.range + 0.6f && attackCd <= 0.35f)
        { float pf = EstimateOdds(foe, out _, out _, out _); if (pf >= OddsMin || Necessity(foe) != null || foe.target == this) { target = foe; Fight(foe, Time.deltaTime, false); if (path.Count > 0 || pendT >= 0) return; } else { fleeFrom = foe; fleeT = Mathf.Max(fleeT, 2.5f); Avoids++; } } // adversaire à portée : on frappe, sauf combat estimé perdu (alors on décroche)
        Vector3 sp;
        if (foe && fleeT <= 0)
        {
            var off = pos - foe.transform.position; off.y = 0; if (off.sqrMagnitude < 0.01f) off = -transform.forward;
            sp = foe.transform.position + Quaternion.Euler(0, strafeDir * 70, 0) * off.normalized * Mathf.Clamp(off.magnitude, Mathf.Max(1.2f, weapon.range), 3f);
        }
        else
        {
            var aw = pos - game.NearestFight(pos); aw.y = 0; if (aw.sqrMagnitude < 0.01f) aw = transform.forward;
            sp = pos + Quaternion.Euler(0, strafeDir * 30, 0) * aw.normalized * 4;
        }
        if (Random.value < 0.02f) strafeDir = -strafeDir;
        dest = sp; path = new List<Vector3> { sp }; pathIdx = 0; Footwork++;
    }

    void Recoil(float dt)
    {
        if (knockVel.sqrMagnitude > 0.0001f) { transform.position += knockVel * dt; knockVel = Vector3.MoveTowards(knockVel, Vector3.zero, dt * 6); }
        if (sideStepT > 0) { sideStepT -= dt; transform.position += sideStepV * dt; }
        Snap();
    }
    void Snap() { var p = transform.position; p.y = HGArena.H(p.x, p.z); transform.position = p; }

    void StepDone() { planStep++; actT = 0; path.Clear(); if (plan != null && planStep >= plan.Count) replanT = 0; }
    void Fail() { plan = null; replanT = 0; actT = 0; path.Clear(); }

    void Execute(HGAction a, float dt)
    {
        if (a != curAction) { curAction = a; ambushWait = 0; }
        actionName = a.name; ActionsSeen.Add(a.name);
        bool keepHidden = a.name == "Se cacher" || a.name == "Tendre une embuscade" || a.name == "Semer son poursuivant" || a.name == "Se reposer à l'abri" || a.name == "Panser ses plaies";
        if (!keepHidden) hidden = false;
        var al = alliance;
        switch (a.name)
        {
            case "Rejoindre la zone":
                { if (game.FireNear(pos, 12)) { GoTo(cZone); if (!game.FireNear(pos, 9)) StepDone(); break; }
                float m = Mathf.Min(3, game.zoneRadius * 0.4f); var zt = Dist(cZone) < 1f ? game.zoneCenter : cZone; GoTo(zt); if (game.InZone(pos, m)) StepDone(); else if (Arrived(0.5f) || pathIdx >= path.Count && path.Count > 0) { cZone = game.zoneCenter + Random.insideUnitSphere * game.zoneRadius * 0.3f; cZone.y = 0; path.Clear(); zoneStuck++; if (zoneStuck > 3) { cZone = game.zoneCenter; zoneStuck = 0; } } else if (vel > 0.3f) zoneStuck = 0; }
                break;
            case "Piller la Corne d'abondance":
                if (!game.cornucopiaOpen) { Fail(); break; }
                GoTo(game.cornucopia + (pos - game.cornucopia).normalized * 2.2f);
                if (Arrived(2.8f)) Work(1.2f, () => game.LootCornucopia(this));
                break;
            case "Fouiller une caisse":
                { var c = game.NearestCrate(pos); if (c == null) { Fail(); break; } GoTo(c.pos); if (Arrived(1.6f)) Work(1.5f, () => game.OpenCrate(this, c)); }
                break;
            case "Fouiller un cadavre":
                { var c = cCorpse; if (c == null || c.looted) { Fail(); break; } GoTo(c.transform.position); if (Arrived(1.6f)) Work(1.5f, () => { c.looted = true; food += c.food + 1; water += c.water; kits += c.kits + 1; c.food = c.water = c.kits = 0; if (c.weapon.dmg > weapon.dmg) Equip(c.weapon); game.Feed($"{tName} fouille le corps de {c.tName}."); }); }
                break;
            case "Ramasser du bois": if (!cWood.HasValue) { Fail(); break; } GoTo(cWood.Value + (pos - cWood.Value).normalized * 1.2f); if (Arrived(1.8f)) Work(2f, () => wood++); break;
            case "Ramasser des pierres": if (!cStone.HasValue) { Fail(); break; } GoTo(cStone.Value + (pos - cStone.Value).normalized * 1.3f); if (Arrived(1.9f)) Work(1.8f, () => stone++); break;
            case "Tailler une lance": path.Clear(); Work(3.6f - 2f * sk.crafting, () => { wood--; stone--; Crafts++; var w = HGWeapon.All.First(x => x.name == "Lance"); if (w.dmg > weapon.dmg || weapon.ranged) Equip(w); game.Feed($"{tName} taille une lance avec du bois et une pierre."); }); break;
            case "Fabriquer un arc": path.Clear(); Work(4.5f - 2f * sk.crafting, () => { wood--; kits--; Crafts++; Equip(HGWeapon.All.First(x => x.ranged)); game.Feed($"{tName} fabrique un arc."); }); break;
            case "Cueillir des baies": GoTo(cForage); if (Arrived(1.6f)) Work(2f, () => { food += 1 + (Random.value < sk.survival ? 1 : 0); }); break;
            case "Remplir sa gourde": GoTo(cWater); if (Arrived(2.6f)) Work(2f, () => { water += 1 + (Random.value < sk.survival ? 1 : 0); }); break;
            case "Voler des provisions":
                {
                    var v = cVictim; if (v == null || !v.alive) { Fail(); break; }
                    GoTo(v.transform.position);
                    if (Dist(v.transform.position) < 1.5f)
                    {
                        if (Random.value < 0.35f + 0.5f * sk.stealth - 0.3f * v.sk.tactics) { if (v.food > 0) { v.food--; food++; } if (v.water > 0) { v.water--; water++; } Steals++; game.Feed($"{tName} vole discrètement les provisions de {v.tName} !"); StepDone(); }
                        else { v.target = this; v.lastAttacker = this; v.replanT = 0; game.Feed($"{v.tName} surprend {tName} en train de le voler !"); Fail(); }
                    }
                }
                break;
            case "Manger" when game.FightNear(pos, 15) && actT <= 0:
            case "Boire" when game.FightNear(pos, 15) && actT <= 0:
            case "Se soigner" when game.FightNear(pos, 15) && actT <= 0:
                { var fp = game.NearestFight(pos); var aw = pos - fp; aw.y = 0; if (aw.sqrMagnitude < 0.01f) aw = transform.forward; var sp = pos + aw.normalized * 6; dest = sp; path = new List<Vector3> { sp }; pathIdx = 0; running = !exhausted; }
                break;
            case "Manger": Work(1f, () => { food--; hunger = Mathf.Max(0, hunger - 60); }); break;
            case "Boire": Work(0.8f, () => { water--; thirst = Mathf.Max(0, thirst - 70); }); break;
            case "Se soigner": Work(2f, () => { kits--; hp = Mathf.Min(100, hp + 35 + 25 * sk.survival); bleeding = 0; }); break;
            case "Panser ses plaies": path.Clear(); hidden = cover != null; Work(4f, () => { hp = Mathf.Min(100, hp + 15 + 10 * sk.survival); bleeding = 0; }); break;
            case "Gagner un abri":
                {
                    var c = cCover; if (c == null || !c.Free(this)) { Fail(); break; }
                    GoTo(c.pos); if (Arrived(1.2f)) { cover = c; if (!c.users.Contains(this)) c.users.Add(this); StepDone(); }
                }
                break;
            case "Se cacher": path.Clear(); if (cover == null) { Fail(); break; } hidden = true; Play("Sit"); actT += dt; if (actT > 2.2f) { CoverUses++; StepDone(); } break;
            case "Semer son poursuivant":
                path.Clear(); hidden = true; actT += dt;
                if (actT > 2.5f) { if (cThreat == null || !cThreat.alive || !game.CanSee(cThreat, this, cThreat.VisionRange)) StepDone(); else { fleeFrom = cThreat; fleeT = 4; hidden = false; Fail(); } }
                break;
            case "Se reposer à l'abri": path.Clear(); hidden = cover != null && cover.conc >= 0.5f; Play("Sit"); actT += dt; hp = Mathf.Min(100, hp + dt * 1.5f); if (actT > 5) { Play("StandUp", true); StepDone(); } break;
            case "Faire un feu": Work(2.5f, () => { wood--; exposure = Mathf.Max(0, exposure - 70); game.SpawnFire(pos + transform.forward); }); break;
            case "Repérer depuis les hauteurs":
                if (!cHigh.HasValue) { Fail(); break; }
                GoTo(cHigh.Value); if (Arrived(2f)) Work(1.6f, () => { scoutedUntil = game.time + 45; Scouts++; knownEnemy = game.NearestEnemy(this, VisionRange + 25); if (knownEnemy && Random.value < 0.4f) game.Feed($"{tName} repère {knownEnemy.tName} depuis les hauteurs."); });
                break;
            case "Poser un piège sur un sentier": GoTo(cTrapSpot); if (Arrived(1.5f)) Work(2f, () => { kits--; traps++; game.PlaceTrap(this, pos + transform.forward * 1.0f); }); break;
            case "Attirer dans le piège":
                {
                    var tr = MyTrap(); var tg = cTarget; if (tr == null || tg == null || !tg.alive) { Fail(); break; }
                    var spot = tr.pos + (tr.pos - tg.transform.position).normalized * 2.5f; GoTo(spot);
                    if (Arrived(1.2f)) { Face(tg.transform.position, dt, 400); tg.target = this; tg.lastAttacker = this; tg.replanT = 0; luredUntil = game.time + 8; Lures++; if (Random.value < 0.5f) game.Feed($"{tName} nargue {tg.tName} pour l'attirer dans son piège."); StepDone(); }
                }
                break;
            case "Tendre une embuscade":
                if (target == null || !target.alive) { Fail(); break; }
                if (hidden && Dist(target.transform.position) > 6 && ambushWait < 6) { ambushWait += dt; path.Clear(); Face(target.transform.position, dt, 120); break; }
                { float pa = EstimateOdds(target, out _, out _, out _); if (hidden && pa < OddsMin && Necessity(target) == null && target.target != this) { ambushWait = 0; break; } } // embuscade : on laisse passer un groupe trop fort
                Fight(target, dt, true); if (target == null || !target.alive) StepDone();
                break;
            case "Prendre à revers":
                {
                    var tg = target; var mate = FlankPartner(); if (tg == null || !tg.alive) { Fail(); break; }
                    if (mate == null) { StepDone(); break; }
                    var side = (tg.transform.position - mate.transform.position); side.y = 0; var spot = tg.transform.position + side.normalized * weapon.range * 0.75f;
                    dest = spot; path = new List<Vector3> { spot }; pathIdx = 0;
                    if (Dist(spot) < 0.7f) { flankedUntil = game.time + 5; Flanks++; StepDone(); }
                }
                break;
            case "Secourir un allié":
            case "Secourir à mains nues":
                if (al == null || !al.HelpActive(game.time)) { if (target && target.alive && Dist(target.transform.position) < 6) { Fight(target, dt, false); break; } Fail(); break; }
                target = al.helpAttacker;
                if (Dist(target.transform.position) < weapon.range + 0.3f && actT == 0) { actT = 0.0001f; Rescues++; if (Random.value < 0.5f) game.Feed($"{tName} vole au secours de {al.helpVictim.tName} !"); }
                Fight(target, dt, false); if (!target || !target.alive) StepDone();
                break;
            case "Attaque surprise":
            case "Attaque coordonnée":
            case "Tirer à l'arc":
            case "Attaquer":
            case "Attaquer à mains nues":
                if (target == null || !target.alive || (target == spared && game.time < spareUntil)) { Fail(); break; }
                Fight(target, dt, a.name == "Attaque surprise");
                if (target == null || !target.alive) StepDone();
                break;
            case "Fuir":
                {
                    var th = cThreat ?? fleeFrom; if (th == null || !th.alive) { StepDone(); break; }
                    var away = pos - th.transform.position; away.y = 0; if (away.sqrMagnitude < 0.01f) away = transform.forward;
                    var spot = pos + away.normalized * 12 + (game.zoneCenter - pos).normalized * 4;
                    if (cCover != null && Vector3.Dot(cCover.pos - pos, away) > 0 && Dist(cCover.pos) > 2) spot = cCover.pos;
                    GoTo(spot); float dth = Dist(th.transform.position); if (dth > 18 || (Arrived(1.2f) && dth > 8)) StepDone();
                }
                break;
            case "Appeler à l'aide":
                { lastCallT = game.time; AllyCalls++; if (al != null) al.RequestHelp(this, cThreat ?? lastAttacker, game.time); game.Feed($"{tName} appelle ses alliés à l'aide !"); StepDone(); } // crié en courant, sans s'arrêter
                break;
            case "Partager des vivres":
                {
                    var m = cAlly; if (m == null || !m.alive || food == 0) { Fail(); break; }
                    GoTo(m.transform.position); if (Dist(m.transform.position) < 1.8f) Work(0.8f, () => { food--; m.food++; Shares++; game.Feed($"{tName} partage sa nourriture avec {m.tName}."); });
                }
                break;
            case "Soigner un allié":
                {
                    var m = cAlly; if (m == null || !m.alive || kits == 0) { Fail(); break; }
                    GoTo(m.transform.position); if (Dist(m.transform.position) < 1.8f) Work(2f, () => { kits--; m.hp = Mathf.Min(100, m.hp + 30); m.bleeding = 0; AllyHeals++; game.Feed($"{tName} soigne son allié {m.tName}."); });
                }
                break;
            case "Monter la garde":
                {
                    if (al == null) { Fail(); break; }
                    actT += dt;
                    float ang = game.time * 0.6f + index; var spot = al.camp + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * 4f;
                    if (Dist(spot) > 1f) { dest = spot; path = new List<Vector3> { spot }; pathIdx = 0; }
                    var e = game.NearestEnemy(this, VisionRange);
                    if (e && Vector3.Distance(e.transform.position, al.camp) < 20) { al.RequestHelp(this, e, game.time); target = e; game.Feed($"{tName} donne l'alerte : {e.tName} approche du camp !"); GuardShifts++; StepDone(); break; }
                    if (actT > 9) { GuardShifts++; StepDone(); }
                }
                break;
            case "Rejoindre le groupe": if (al == null) { Fail(); break; } GoTo(al.camp); if (Arrived(4f)) StepDone(); break;
            case "Se repositionner":
                {
                    actionName = "Se repositionner";
                    var fp = game.NearestFight(pos);
                    var ally = al?.Alive.FirstOrDefault(m => m != this && m.target && m.target.alive && Vector3.Distance(m.transform.position, fp) < 6);
                    if (ally && weapon != HGWeapon.Fists || ally && hp > 50) { target = ally.target; Fight(target, dt, false); if (!target || !target.alive) StepDone(); break; }
                    if (target && target.alive && Dist(target.transform.position) < 8) { Fight(target, dt, false); break; }
                    var away = pos - fp; away.y = 0; if (away.sqrMagnitude < 0.01f) away = Random.insideUnitSphere;
                    var c = game.BestCover(this, null);
                    var spot = c != null && Vector3.Dot(c.pos - fp, away) > 0 ? c.pos : pos + away.normalized * 8;
                    GoTo(spot); actT += dt; if (Arrived(1.3f) || actT > 6) { if (c != null && Dist(c.pos) < 1.5f) cover = c; StepDone(); }
                }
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

    bool Arrived(float r) { var e = spreadOff == Vector3.zero ? dest : navDest; return (new Vector3(e.x, 0, e.z) - new Vector3(transform.position.x, 0, transform.position.z)).magnitude <= r; }

    public Vector3 navDest, spreadOff; public bool spreadLock; float spreadAng; bool spreadInit;

    public void GoTo(Vector3 p, bool run = false)
    {
        p.y = 0;
        navDest = p;
        p = SpreadTarget(p);
        float tol = (p - transform.position).sqrMagnitude > 64 ? 6.25f : 1f; // cible mobile lointaine : on garde le chemin
        if (path.Count > 0 && pathIdx < path.Count && (p - dest).sqrMagnitude < tol) return; // chemin fini mais pas arrivé : on recalcule (sinon tribut planté)
        dest = p; pathIdx = 0;
        Nav.PersonalCost = 0.9f; Nav.PersonalSeed = index * 7 + 3;
        path = Nav.Ready && (p - transform.position).sqrMagnitude > 9 ? Nav.FindPath(transform.position, p) : null;
        Nav.PersonalCost = 0;
        if (path == null || path.Count == 0) path = new List<Vector3> { p }; // cible hors grille : ligne droite plutôt que rester planté
        // le 1er point du chemin est souvent la cellule où l'on se trouve : le sauter évite de freiner à 0 à chaque recalcul
        while (path.Count > 1) { var d0 = path[0] - transform.position; d0.y = 0; if (d0.magnitude < 0.7f) path.RemoveAt(0); else break; }
        // cible dans un obstacle (buisson, rocher) : le chemin s'arrête à la cellule praticable la plus proche, qui devient la destination
        { var end = path[path.Count - 1]; end.y = 0; if ((end - p).sqrMagnitude > 0.64f && (end - p).sqrMagnitude < 25f) dest = end; }
    }

    /// v0.6.0 : point d'approche personnel autour de la vraie destination (éventail selon l'angle d'arrivée, place dans le groupe),
    /// sauf quand on doit être au contact (portée d'action) : là on vise la vraie destination.
    Vector3 SpreadTarget(Vector3 p)
    {
        if (!spreadInit) { spreadInit = true; spreadAng = index * 2.39996f; }
        var d = p - pos; d.y = 0; float dist = d.magnitude;
        if (spreadLock || dist < 4.5f) { spreadOff = Vector3.zero; return p; }
        Vector3 off;
        bool grouped = false;
        if (alliance != null)
        {
            // formation : les membres du groupe qui vont dans la même direction se placent côte à côte
            var dir = d / dist;
            var mates = alliance.Alive.Where(m => m != this && m.vel > 0.3f && Vector3.Dot(m.transform.forward, dir) > 0.5f && Vector3.Distance(m.transform.position, pos) < 14).ToList();
            if (mates.Count > 0)
            {
                var all = mates.Concat(new[] { this }).OrderBy(m => m.index).ToList();
                int rank = all.IndexOf(this);
                var right = Vector3.Cross(Vector3.up, dir);
                off = right * (rank - (all.Count - 1) * 0.5f) * 1.7f;
                grouped = true;
            }
            else off = Vector3.zero;
        }
        else off = Vector3.zero;
        if (!grouped)
        {
            // éventail : chacun approche la destination sous un angle qui lui est propre (± ~55°)
            float a = Mathf.Sin(spreadAng) * 55f * Mathf.Deg2Rad;
            var back = -d / dist;
            off = (Quaternion.Euler(0, a * Mathf.Rad2Deg, 0) * back) * Mathf.Min(2.6f, dist * 0.25f);
        }
        // ne pas pousser le point dans un obstacle
        for (int k = 0; k < 3; k++)
        {
            var q = p + off; q.y = 0;
            if (!Nav.Ready || Nav.ToCell(q, out var cx, out var cz) && Nav.Walkable(cx, cz)) { spreadOff = off; return q; }
            off *= 0.5f;
        }
        spreadOff = Vector3.zero; return p;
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
            if (d.magnitude < (pathIdx == path.Count - 1 ? 0.2f : 0.4f)) { pathIdx++; }
            else
            {
                dir = d.normalized;
                float remain = d.magnitude; for (int i = pathIdx + 1; i < path.Count; i++) remain += Vector3.Distance(path[i - 1], path[i]);
                want = Speed;
                { var ah = transform.position + dir * 0.5f; float grade = (HGArena.H(ah.x, ah.z) - transform.position.y) / 0.5f; want *= Mathf.Clamp(1 - grade * 0.9f, 0.55f, 1.15f); if (grade > 0.1f && vel > 0.3f) stamina = Mathf.Max(0, stamina - dt * grade * 5f); }
                want = Mathf.Min(want, Mathf.Sqrt(2 * 5f * Mathf.Max(0, remain - 0.3f)) + 0.3f); // freinage à l'arrivée
                float ang = Vector3.Angle(transform.forward, dir);
                if (ang > 50) want *= Mathf.Lerp(1, 0.25f, Mathf.InverseLerp(50, 150, ang)); // on ralentit pour tourner
                Face(to, dt, (running ? 300 : 220) * (0.7f + 0.6f * sk.agility));
            }
        }
        vel = Mathf.MoveTowards(vel, want, dt * (want > vel ? 3.5f + 2 * sk.agility : 7f));
        {
            var step = transform.forward * vel * dt;
            // séparation : ne pas se traverser + évitement local (v0.6.0) : on s'écarte latéralement de celui qui est devant
            // plutôt que de ralentir derrière lui (ce qui créait des files indiennes)
            bool inFight = target && target.alive && Dist(target.transform.position) < 4f;
            var fwd = transform.forward; fwd.y = 0; fwd.Normalize();
            var right = Vector3.Cross(Vector3.up, fwd);
            foreach (var o in game.tributes)
            {
                if (o == this || !o.alive) continue;
                var off = transform.position - o.transform.position; off.y = 0; float m = off.magnitude;
                if (m < 0.001f || m > 4.5f) continue;
                bool duel = o == target || o.target == this;
                float sep = duel ? 0.45f : 0.8f;
                if (m < sep) step += off / m * (sep - m) * Mathf.Min(1, dt * 8);
                if (duel || inFight || o.hidden || vel < 0.3f) continue;
                var toO = -off; float ahead = Vector3.Dot(toO, fwd);
                if (ahead < 0.2f) continue; // derrière nous ou sur le côté
                float lat = Vector3.Dot(toO, right);
                var of = o.transform.forward; of.y = 0;
                bool sameWay = o.vel < 0.3f || Vector3.Dot(of.normalized, fwd) > 0.2f;
                if (!sameWay && m > 2.5f) continue;
                if (Mathf.Abs(lat) > 1.9f) continue;
                // côté d'évitement : celui où l'autre n'est pas ; à égalité, chacun son côté (index)
                float side = Mathf.Abs(lat) > 0.15f ? -Mathf.Sign(lat) : (index % 2 == 0 ? 1 : -1);
                // alliés du même groupe : on se décale pour marcher côte à côte
                float strength = (1.9f - Mathf.Abs(lat)) / 1.9f * Mathf.Clamp01(1f - (m - 1.2f) / 3.3f) * (o.vel < 0.3f ? 0.6f : 1f);
                var push = right * side * strength * 3.4f * vel * dt;
                var np = transform.position + push; np.y = 0;
                if (!Nav.Ready || Nav.ToCell(np, out var cx, out var cz) && Nav.Walkable(cx, cz)) step += push;
                // si l'autre est lent et juste devant, on ralentit un peu seulement
                if (m < 1.1f && Mathf.Abs(lat) < 0.5f) vel = Mathf.Min(vel, Mathf.Max(o.vel, 0.6f) + 0.4f);
                AvoidCount++;
            }
            transform.position += step;
        }
        if (running && vel > RunSpeed * 0.7f && !ranOnce) { ranOnce = true; RunObserved++; }
        // animation
        if (vel < 0.15f)
        {
            if (curAnim == "Walk" || curAnim == "Run") Play("Idle", false, 0.25f);
            else if (curAnim == "Idle") anim.speed = idleMul * (Tired ? 0.75f : 1);
            if (actionName != "Se reposer à l'abri" && !hidden && attackCd < 0.2f && actT <= 0 && curAnim != "Idle" && curAnim != "RecieveHit" && curAnim != "StandUp" && curAnim != "SitDown" && curAnim != "Punch" && curAnim != "Shoot_OneHanded") Play("Idle", false, 0.3f);
        }
        else
        {
            // vraie course (clip Run) au-delà de ~1,2 × la vitesse de marche, avec hystérésis ; cadence calée sur la vitesse réelle
            bool runAnim = running && vel > WalkSpeed * (curAnim == "Run" ? 1.05f : 1.2f);
            var wantAnim = runAnim ? "Run" : "Walk";
            if (curAnim != wantAnim) Play(wantAnim, false, 0.18f);
            if (curAnim == "Run") RunAnimFrames++;
            float stride = (curAnim == "Run" ? NatRun : NatWalk) * scaleK;
            if (anim) anim.speed = Mathf.Clamp(vel / stride, 0.5f, 2.2f);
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
        // réévaluation continue : si le rapport de force a basculé (renforts adverses, blessure), on décroche sauf extrême nécessité
        if (oddsCheckT <= 0) { oddsCheckT = 0.8f; float p = EstimateOdds(t, out _, out _, out _); if (p < 0.34f && Necessity(t) == null && hp < 70) { Retreats++; cThreat = t; fleeFrom = t; fleeT = 3.5f; replanT = 0; path.Clear(); game.Feed($"{tName} décroche face à {t.tName} (chances {p * 100:0} %)."); return; } }
        var to = t.transform.position - transform.position; to.y = 0;
        float dist = to.magnitude;
        float range = weapon.range;
        if (pendT >= 0) { Face(t.transform.position, dt, 400); path.Clear(); return; }
        if (dist > range * 0.8f)
        {
            if (dist < 4f) { dest = t.transform.position; path = new List<Vector3> { t.transform.position + -to.normalized * range * 0.5f }; pathIdx = 0; }
            else GoTo(t.transform.position, true);
            return;
        }
        game.ReportFight(transform.position);
        if (alliance != null && (alliance.focus == null || !alliance.focus.alive)) alliance.focus = t;
        Face(t.transform.position, dt, 540);
        if (attackCd > 0.35f && pendT < 0)
        {
            // pas de statue pendant la recharge : on tourne autour de la cible / on cherche l'angle
            var off = Quaternion.Euler(0, strafeDir * 40, 0) * (-to.normalized) * Mathf.Max(0.6f, range * 0.75f);
            var sp = t.transform.position + off; dest = sp; path = new List<Vector3> { sp }; pathIdx = 0;
            if (Random.value < dt * 0.4f) strafeDir = -strafeDir;
            return;
        }
        path.Clear();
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
        if (weapon.ranged) { game.Arrow(this, t); HGAudio.Ensure().Play("arrow", 0.5f); pendT = 0.25f; }
        else pendT = curAnim == "SwordSlash" ? 0.3f : 0.24f; // impact du clip Punch (~40 % de 0,75 s)
        pendTarget = t; pendAmbush = ambush; NoteEngagement(t);
    }

    void Impact()
    {
        var t = pendTarget; pendTarget = null; pendT = -1;
        if (!t || !t.alive || !alive) return;
        game.ReportFight(transform.position);
        var to = t.transform.position - transform.position; to.y = 0;
        float dist = to.magnitude, ang = Vector3.Angle(transform.forward, to);
        if (!weapon.ranged && (dist > weapon.range + 0.05f || ang > 50)) { Whiffs++; return; } // coup dans le vide : la cible a bougé
        float acc = weapon.ranged ? 0.3f + 0.6f * sk.ranged - 0.25f * t.sk.agility : 0.68f + 0.3f * sk.melee - 0.25f * t.sk.agility * (t.Tired ? 0.4f : 1);
        if (pendAmbush && hidden) acc += 0.35f;
        if (t.stunT > 0 || t.Down) acc += 0.25f;
        if (Random.value < acc)
        {
            float dmg = weapon.dmg * (weapon.ranged ? 1.8f : 2.4f) * (0.6f + (weapon.ranged ? sk.ranged : sk.melee)) * (pendAmbush ? 1.5f : 1) * (game.time < 70 && Vector3.Distance(pos, game.cornucopia) < 25 ? 1.8f : 1); // bain de sang : armes de la Corne, mêlée confuse, pas de fuite
            if (Random.value < 0.25f * sk.melee && !weapon.ranged) t.bleeding += 0.6f;
            if (!weapon.ranged)
            {
                Hits++;
                MaxHitDist.TryGetValue(weapon.name, out var md); MaxHitDist[weapon.name] = Mathf.Max(md, dist);
                if (dist > weapon.range + 0.05f || ang > 50) BadHits.Add($"{weapon.name} {dist:0.00} m {ang:0}°");
            }
            t.Hurt(dmg, this, weapon == HGWeapon.Fists ? "roué de coups" : "tué à l'arme (" + weapon.name + ")");
            HGVfx.Ensure().HitBurst(t.transform.position, dmg, pendAmbush || dmg >= 26);
            HGAudio.Ensure().Play(pendAmbush || dmg >= 26 ? "crit" : "hit", 0.45f);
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
        lastAttacker = by; lastHitT = game.time; pendT = -1; pendTarget = null; path.Clear();
        var away = transform.position - by.transform.position; away.y = 0; away = away.sqrMagnitude > 0.001f ? away.normalized : -transform.forward;
        knockVel = away * (0.45f + dmg / 30f);
        bool heavy = dmg >= 26 || (hp < 25 && Random.value < 0.3f);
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
        if (alliance != null && pers.E > 0.3f && game.time - lastCallT > 8)
        {
            lastCallT = game.time; AllyCalls++; alliance.RequestHelp(this, by, game.time);
            foreach (var m in alliance.members) if (m != this && m.alive && Vector3.Distance(m.transform.position, transform.position) < 25) { m.target = by; m.lastAttacker = by; m.replanT = 0; }
            game.Feed($"{tName} appelle ses alliés à l'aide contre {by.tName} !");
        }
        target = by; replanT = Mathf.Min(replanT, 0.2f);
    }

    void Die(HGTribute by, string cause)
    {
        if (by == null && cause == "hémorragie" && lastAttacker && game.time - lastHitT < 45) { by = lastAttacker.alive ? lastAttacker : null; cause = "hémorragie (blessé par " + lastAttacker.tName.Split(' ')[0] + ")"; if (by == null) killedByName = lastAttacker.tName; }
        alive = false; hp = 0; deathTime = game.time; deathCause = cause; killedBy = by ? by.tName : killedByName;
        path.Clear(); vel = 0; running = false;
        // chute : s'effondre (SitDown accéléré) puis bascule en arrière jusqu'au sol
        if (by) { var away = transform.position - by.transform.position; away.y = 0; if (away.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(-away); }
        Play("Death", true, 0.08f); deathClip = curAnim == "Death"; if (anim) anim.speed = deathClip ? 1.1f : 1.8f; fallT = 0;
        if (by) by.kills++;
        if (heldWeapon) Destroy(heldWeapon);
        game.OnDeath(this, by);
    }

    bool deathClip; string killedByName = ""; public string FallInfo => $"{tName.Split(' ')[0]} fallT={fallT:0.0} clip={deathClip} anim={curAnim}"; public float lastHitT = -99;
    public bool Fallen => !alive && fallT > 1.0f && deathClip || !alive && fallT > 1.0f && pivot && pivot.localEulerAngles.x > 180 && pivot.localEulerAngles.x < 285;

    void DeathFall(float dt)
    {
        if (fallT < 0 || !pivot) return;
        fallT += dt;
        if (deathClip) return; // le clip Death (UACP 2019) fait déjà tomber le corps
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
        if (fleeT > 0 && fleeFrom) return "Fuit " + F(fleeFrom);
        if (exhausted) return "Épuisé";
        switch (actionName)
        {
            case "Attaquer": case "Attaquer à mains nues": case "Attaque surprise": case "Attaque coordonnée": case "Tirer à l'arc": case "Secourir un allié": case "Secourir à mains nues":
                if (target && Dist(target.transform.position) < 3) return "Combat " + F(target);
                return (running ? "Charge " : "Traque ") + (target ? F(target) : "");
            case "Tendre une embuscade": return hidden ? "En embuscade" : "Bondit !";
            case "Prendre à revers": return "Contourne " + (target ? F(target) : "");
            case "Se repositionner": return "Se replace";
            case "Se cacher": case "Semer son poursuivant": return hidden ? "Caché (" + (cover != null ? cover.kind : "?") + ")" : "Se cache";
            case "Gagner un abri": return "Vers un abri";
            case "Se reposer à l'abri": return "Se repose";
            case "Monter la garde": return "Monte la garde";
            case "Repérer depuis les hauteurs": return "Observe d'en haut";
        }
        return actionName.Length > 22 ? actionName.Substring(0, 22) + "…" : actionName;
    }
}
