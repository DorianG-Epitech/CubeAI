using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// PNJ cube. Partie "cerveau" : perception, mémoire, planification des comportements (behavior scheduling, slide 14),
/// réactions au joueur, automate de combat (slide 33), mini-jeux (slide 32), dialogue.
public partial class Npc
{
    // ---- perception
    public float fov = 120, sightRange = 18;
    public bool seesPlayer;
    public readonly Dictionary<object, Memory> memory = new Dictionary<object, Memory>();
    public Memory PlayerMem => Mem(PlayerCtl.I);
    public Memory Mem(object who)
    {
        if (who == null) who = "?";
        if (!memory.TryGetValue(who, out var m)) { m = new Memory(); memory[who] = m; }
        return m;
    }
    public object threat; float threatUntil;
    public PlayerCtl talkingTo;
    float nextPercept, nextThink; bool forceThink;

    // ---- comportements
    public MbtRun run;
    public string behavior = "";
    public float behaviorScore;
    public readonly Dictionary<string, float> utility = new Dictionary<string, float>();
    public bool kcd1Sitting; bool kcd1Cleanup;
    public float confiscateWatch;
    public float goapRetryAt; // après un échec GOAP complet, on retente plus tard (pas de boucle)

    // ---- combat
    public string combatState = "-", combatAnim = "";
    float nextAttack, blockUntil, nextShot;
    public WObj currentWeapon;

    // ================================================================== boucle
    void UpdateBrain()
    {
        if (Time.time < pausedUntil) return;
        hunger = Mathf.Min(100, hunger + hungerRate * (Life.Enabled ? 0.28f : 1f) * DayNight.GameMinutesThisFrame); // vie v2 : faim toutes les ~5 h de jeu
        UpdateLife();
        goapWorld.hungry = hunger >= 50;
        if (Time.time >= nextPercept) { nextPercept = Time.time + 0.25f; Perceive(); }
        if (threat != null && (Time.time > threatUntil || !TargetAlive(threat))) { if (threat is PlayerCtl) GameLog.Add($"{displayName} se calme."); threat = null; forceThink = true; }
        if (forceThink || Time.time >= nextThink) { forceThink = false; nextThink = Time.time + 0.5f; Think(); }
        if (run != null && run.result == NodeStatus.Running)
        {
            var r = run.root.Tick(run.ctx);
            if (r != NodeStatus.Running) { run.result = r; behaviorScore = 0; nextThink = Time.time + 0.3f; }
        }
        if (state[El.Combat].v != "aucun") UpdateCombat();
        if (state[El.Minigame].v != "aucun") UpdateMinigame();
        if (talkingTo) FaceTowards(talkingTo.transform.position);
        else if (seesPlayer && Arrived && pose == "debout" && threat == null && PlayerCtl.I && Vector3.Distance(PlayerCtl.I.transform.position, transform.position) < 3.5f && state[El.Unstance].v == "aucun" && !Busy)
            FaceTowards(PlayerCtl.I.transform.position);
    }

    // ================================================================== perception
    public bool CanSee(Vector3 targetEye, bool crouching, out float dist)
    {
        dist = Vector3.Distance(Eye, targetEye);
        if (behavior == "Dormir" && state[El.Stance].v == "allonge") return false;
        float range = sightRange;
        if (crouching) range *= 0.5f;                            // accroupi : activation d'un autre sous-système (slide 27)
        if (DayNight.IsNight && !(PlayerCtl.I && PlayerCtl.I.HoldsLight)) range *= 0.55f;
        if (dist > range) return false;
        var dir = targetEye - Eye;
        if (dist > 1.8f && Vector3.Angle(transform.forward, Flat(dir)) > fov * 0.5f) return false;
        return !Physics.Raycast(Eye, dir.normalized, dist - 0.3f, Layers.SightMask);
    }

    void Perceive()
    {
        var p = PlayerCtl.I;
        bool was = seesPlayer;
        float dist = 999;
        seesPlayer = p && p.alive && CanSee(p.EyePos, p.crouching, out dist);
        if (p)
        {
            var m = PlayerMem;
            m.seenNow = seesPlayer;
            if (seesPlayer)
            {
                m.lastSeen = Time.time; m.lastPos = p.transform.position;
                if (Hostile(p)) SetThreat(p, 20);
                // salut quand on voit le joueur (réaction au joueur)
                if (!was && Time.time - m.lastGreet > 40 && dist < 9 && threat == null && behavior != "Dormir" && role != Role.Bandit)
                {
                    m.lastGreet = Time.time;
                    Say(m.relation > 40 ? $"Ah, salut l'ami !" : m.relation < -20 ? "Encore toi..." : m.aggressions > 0 ? "Je t'ai à l'œil." : "Bonjour, étranger.");
                }
                ReactToPlayer(p, dist);
                // un garde qui voit une arme dégainée surveille
                if ((role == Role.Guard) && p.HoldingWeapon && dist < 12 && !Hostile(p)) confiscateWatch += 0.25f; else confiscateWatch = Mathf.Max(0, confiscateWatch - 0.25f);
            }
            else confiscateWatch = Mathf.Max(0, confiscateWatch - 0.25f);
        }
        // hostiles PNJ (bandits <-> villageois)
        foreach (var n in All)
        {
            if (n == this || n.dead) continue;
            bool enemy = (role == Role.Bandit) != (n.role == Role.Bandit);
            if (!enemy) continue;
            if (CanSee(n.Eye, n.state[El.Stance].v == "accroupi", out var d))
            {
                var m = Mem(n); m.lastSeen = Time.time; m.lastPos = n.transform.position;
                if (role == Role.Bandit || role == Role.Guard || (WantsFight && d < 10)) SetThreat(n, 15);
                else if (d < 12) SetThreat(n, 10);
            }
        }
        if (role == Role.Bandit && p && p.alive && seesPlayer) SetThreat(p, 20);
    }

    public bool Hostile(PlayerCtl p)
    {
        if (!p || !p.alive) return false;
        if (role == Role.Bandit) return true;
        var m = PlayerMem;
        if (Time.time - m.lastAggression < 45) return true;
        if (m.relation <= -80) return true;
        if (role == Role.Guard || role == Role.WallGuard) return Time.time - PlayerCtl.lastCrime < 40 && PlayerCtl.crimeWitnessedBy.Contains(this);
        return false;
    }
    public void SetThreat(object who, float secs)
    {
        if (who == null) return;
        if (threat == null) forceThink = true;
        threat = who; threatUntil = Mathf.Max(threatUntil, Time.time + secs);
    }

    public void Hear(Vector3 pos, float radius, object source, string what)
    {
        if (dead || ReferenceEquals(source, this)) return;
        float d = Vector3.Distance(pos, transform.position);
        bool asleep = behavior == "Dormir" && state[El.Stance].v == "allonge";
        if (d > radius * (asleep ? 0.4f : 1f)) return;
        if (Time.time - lastHeard > 1.5f) { lastHeard = Time.time; heardWhat = what; heardPos = pos; }
        if (what == "cri" || what == "coup")
        {
            // témoin d'une agression du joueur
            if (source is PlayerCtl pl && (seesPlayer || d < 6))
            {
                PlayerMem.relation -= 10;
                PlayerCtl.crimeWitnessedBy.Add(this);
                if (role == Role.Guard || role == Role.WallGuard) { SetThreat(pl, 30); Say("Halte ! Au nom de la loi !"); }
            }
        }
        else if (what == "cri du joueur" && !asleep && threat == null) { Say(PlayerMem.relation >= 0 ? "Oui ? Qu'y a-t-il ?" : "Arrête de brailler !"); lookAtUntil = Time.time + 3; }
    }
    float lastHeard = -99; public string heardWhat = ""; public Vector3 heardPos; float lookAtUntil;

    // ================================================================== messages (slide 8)
    void OnMessage(NpcMsg m)
    {
        switch (m.type)
        {
            case "AuSecours":
                inbox.Remove(m);
                if (m.payload == null) break;
                if (WantsFight || role == Role.Guard || role == Role.WallGuard) { SetThreat(m.payload, 30); Say($"J'arrive, {m.from.displayName} !"); }
                else if (Vector3.Distance(m.from.transform.position, transform.position) < 12) SetThreat(m.payload, 12);
                break;
            default:
                LifeMessage(m);
                break;
            case "Salut":
                inbox.Remove(m);
                if (behavior != "Dormir" && threat == null) { var f = m.from; Say($"Salut, {f.displayName} !"); Mem(f).relation += 1; }
                break;
        }
    }
    public void CallForHelp(object attacker)
    {
        foreach (var n in All)
            if (n != this && !n.dead && n.role != Role.Bandit && Vector3.Distance(n.transform.position, transform.position) < 32)
                n.Receive(new NpcMsg { type = "AuSecours", from = this, payload = attacker });
    }

    // ================================================================== choix du comportement (utilité + emploi du temps)
    public bool WantsFight
    {
        get
        {
            if (role == Role.Guard || role == Role.WallGuard || role == Role.Bandit) return health > 20;
            bool armed = owned.Any(o => o.cat == ItemCat.Weapon);
            return health > 30 && armed && bravery >= 0.4f;
        }
    }
    public string ScheduledBehavior()
    {
        float h = DayNight.Hour;
        bool night = h >= 21 || h < 6;
        if (Time.time < forcedWakeUntil && role != Role.Guard && role != Role.WallGuard) return v2 ? "Temps libre" : "Flâner";
        var lifeB = LifeSchedule(); if (lifeB != null) return lifeB;
        switch (role)
        {
            case Role.Villager: return night ? "Dormir" : "Flâner";
            case Role.Innkeeper: return h >= 23 || h < 6 ? "Dormir" : "Aubergiste";
            case Role.Farmer: return night ? "Dormir" : h < 12 ? "Plumer" : h < 18 ? "Cordonnier" : "Flâner";
            case Role.Smith: return night ? "Dormir" : h >= 7 && h < 19 ? "Forger" : "Flâner";
            case Role.Guard: return "Patrouille";
            case Role.WallGuard: return "Guet";
            case Role.Rider: return night ? "Dormir" : h < 12 ? "Voyage à cheval" : h < 17 ? "Charrette" : "Flâner";
            case Role.Sleeper: return h >= 20 || h < 6 ? "Dormir" : "Vaisselle";
            case Role.Customer: return h >= 23 || h < 7 ? "Dormir" : "Client taverne";
            case Role.Kcd1: return "Assis (KCD1)";
            case Role.Kcd2: return "Assis (KCD2)";
            case Role.Bandit: return "Attaque";
        }
        return "Flâner";
    }

    public string forcedBehavior; public float forcedUntil = 1e9f; // menu debug / test
    public float pausedUntil;
    void Think()
    {
        // KCD1 : impossible d'interrompre la transition de nettoyage
        if (behavior == "Nettoyage KCD1 (Out)" && run != null && run.result == NodeStatus.Running) return;
        utility.Clear();
        utility[ScheduledBehavior()] = 50;
        if (threat != null) { if (WantsFight) utility["Combat"] = 100; else utility["Fuite"] = 95; }
        if (talkingTo) utility["Discussion"] = 92;
        if (role == Role.Guard && confiscateWatch >= 3f && PlayerCtl.I && PlayerCtl.I.HoldingWeapon) utility["Confisquer"] = 80;
        if (state[El.ItemsToReturn].v != "aucun") utility["Ranger confisqué"] = 70;
        if (role == Role.WallGuard && WorldBuilder.BanditsNear(45)) utility["Créneau"] = 88;
        if (goapWorld.hungry && (!v2 || Life.Enabled) && Time.time >= goapRetryAt && role != Role.Guard && role != Role.WallGuard && role != Role.Bandit && role != Role.Kcd1 && role != Role.Kcd2)
            utility["Faim (GOAP)"] = Mathf.Lerp(45, 85, (hunger - 50) / 50f) + (behavior == "Faim (GOAP)" ? 10 : 0);
        if (behavior == "Dormir" && utility.ContainsKey("Faim (GOAP)")) utility["Faim (GOAP)"] -= 40; // on ne se réveille pas pour manger
        LifeUtilities();
        if (forcedBehavior != null && Time.time > forcedUntil) forcedBehavior = null;
        if (forcedBehavior != null) utility[forcedBehavior] = 99;

        var best = utility.OrderByDescending(kv => kv.Value).First();
        bool finished = run == null || run.result != NodeStatus.Running;
        if (best.Key != behavior || finished)
        {
            float curScore = utility.TryGetValue(behavior, out var cs) ? cs : 0;
            if (finished || best.Value > curScore + 4 || !utility.ContainsKey(behavior)) StartBehavior(best.Key, best.Value);
        }
    }

    public void StartBehavior(string name, float score)
    {
        if (run != null && run.result == NodeStatus.Running) run.root.Abort(run.ctx);
        collector.Clear();
        // KCD1 : l'état est enfermé dans l'arbre -> il faut exécuter le "Out" (nettoyage) avant toute transition
        if (kcd1Sitting && name != "Assis (KCD1)")
        {
            name = "Nettoyage KCD1 (Out)";
        }
        behavior = name; behaviorScore = score;
        var ctx = new MbtCtx { npc = this };
        run = new MbtRun { name = name, root = Trees.Build(name, this), ctx = ctx, started = Time.time };
        run.root.ResetTree();
    }

    // ================================================================== dégâts, réactions spécifiques à la posture (slide 27)
    public void OnHit(object attacker, float dmg, string what)
    {
        if (dead) return;
        if (state[El.Combat].v != "aucun" && Time.time < blockUntil && attacker != null && Vector3.Angle(transform.forward, TargetPos(attacker) - transform.position) < 70)
        { dmg *= 0.25f; Say("Paré !", 1.2f); }
        health -= dmg;
        var st = state[El.Stance].v;
        string reaction;
        if (kcd1Sitting) reaction = "KCD1 : aucune réaction spécifique (état inconnu hors du MBT)";
        else if (st == "assis")
        {
            // réaction spécifique : tombe du banc -> l'élément de posture change par événement
            if (unstanceData != null) ApplyUnstance(unstanceData, WObj.Get(state[El.Unstance].id), false);
            ClearUnstanceHands();
            state[El.Unstance] = Els.Default(El.Unstance);
            ApplyStance("debout", null); state[El.Stance] = Els.Default(El.Stance);
            reaction = "tombe du banc";
            PlayAnim("HitFallFromBench", 0.6f);
        }
        else if (st == "allonge") { reaction = "sursaute dans son lit"; PlayAnim("HitInBed", 0.6f); }
        else if (st == "cheval") { reaction = "le cheval se cabre"; PlayAnim("HitOnHorse", 0.6f); }
        else
        {
            reaction = "recule";
            PlayAnim("Hit", 0.4f);
            if (attacker != null) { var push = Flat(transform.position - TargetPos(attacker)) * 0.5f; var np = transform.position + push; if (Nav.ToCell(np, out var x, out var z) && Nav.Walkable(x, z)) transform.position = np; }
            // objet lâché -> mis de côté (slide 33) : à remettre en place plus tard
            foreach (var h in new[] { El.LeftHand, El.RightHand })
            {
                var o = WObj.Get(state[h].id);
                if (o && !(o.holsterable && o.owner == this) && state[El.ItemSetAside].v == "aucun" && state[El.ItemsToReturn].id != o.wuid)
                {
                    DropAside(o, h);
                    reaction += $", lâche {o.label}";
                    break;
                }
            }
        }
        GameLog.Add($"{displayName} touché ({what}, -{dmg:0} PV) : {reaction}");
        lastHitReaction = reaction;
        if (attacker is PlayerCtl p)
        {
            var m = PlayerMem; m.aggressions++; m.relation -= 35; m.lastAggression = Time.time;
            PlayerCtl.lastCrime = Time.time; PlayerCtl.crimeWitnessedBy.Add(this);
            if (Life.Enabled && role != Role.Bandit) { PlayerDeed("agression", $"a frappé {displayName}", -0.6f, this); p.wanted += 6; anger = Mathf.Min(1, anger + 0.6f); fear = Mathf.Min(1, fear + (1 - pers.Bravery) * 0.6f); }
        }
        if (attacker != null) SetThreat(attacker, 30);
        Noise.Emit(transform.position, 14, attacker, "cri");
        if (health <= 0) { Die(attacker); return; }
        if (!WantsFight && role != Role.Bandit) { Say(health < 40 ? "À l'aide ! Gardes !" : "Aïe ! Au secours !"); CallForHelp(attacker); }
        else Say(role == Role.Guard || role == Role.WallGuard ? "Tu vas le regretter !" : "Tu l'auras voulu !");
        forceThink = true;
    }
    public string lastHitReaction = "";

    public void DropAside(WObj o, El h)
    {
        state[h] = Els.Default(h);
        state[El.ItemSetAside] = new Elem("objet", o.wuid);
        o.Drop(HandAnchor(h).position, transform.forward * 1.2f + Vector3.up * 1.5f);
        GameLog.Add($"{displayName} a lâché {o.label} (ObjetMisDeCôté = {o.label})");
    }
    void ClearUnstanceHands()
    {
        foreach (var h in new[] { El.LeftHand, El.RightHand }) if (state[h].id == Els.Invalid && state[h].v != "vide") state[h] = Els.Default(h);
    }

    void Die(object killer)
    {
        dead = true; deadAt = Time.time; health = 0;
        if (run != null && run.result == NodeStatus.Running) run.root.Abort(run.ctx);
        run = null; behavior = "Mort"; collector.Clear();
        if (co != null) { StopCoroutine(co); co = null; }
        StopMoving();
        foreach (var h in new[] { El.LeftHand, El.RightHand })
        {
            var o = WObj.Get(state[h].id);
            if (o) { if (o.holsterable && o.owner == this) HolsterItem(o, h); else o.Drop(HandAnchor(h).position, Vector3.up); }
        }
        if (unstanceData != null) ApplyUnstance(unstanceData, WObj.Get(state[El.Unstance].id), false);
        var so = WObj.Get(state[El.Stance].id);
        if (so) { if (so.user == this) so.user = null; if (so.so == SoKind.Horse || so.so == SoKind.Cart) { so.transform.SetParent(null, true); } }
        if (minigameSo && minigameSo.user == this) minigameSo.user = null;
        var keepEq = state[El.Equipment];
        var hs = state[El.HorseUsage];
        state = new NpcState(); state[El.Equipment] = keepEq; state[El.HorseUsage] = hs;
        pose = "debout"; kcd1Sitting = false;
        bodyR.sharedMaterial = Mats.Get(Color.Lerp(color, Color.gray, 0.7f));
        Say("Argh...", 2);
        if (Life.Enabled) OnDeathLife(killer);
        GameLog.Add($"[MORT] {displayName} est mort" + (killer is PlayerCtl ? " (tué par le joueur)" : killer is Npc k ? $" (tué par {k.displayName})" : ""));
        if (killer is PlayerCtl) foreach (var n in All) if (n != this && !n.dead && Vector3.Distance(n.transform.position, transform.position) < 25) { n.PlayerMem.relation -= 30; }
    }
    void HideCorpse() { gameObject.SetActive(false); GameLog.Add($"{displayName} a été enterré au cimetière."); }
    public void Resurrect()
    {
        gameObject.SetActive(true); deadAt = -999;
        dead = false; health = maxHealth; threat = null; ApplyBodyColor();
        var p = homePos; p.y = Nav.HeightAt(p); transform.position = p; forceThink = true;
        mourning = 0; sadness = 0;
    }
    void Respawn()
    {
        if (Life.Enabled && Life.PermanentDeath && role != Role.Bandit && role != Role.Guard && role != Role.WallGuard) { deadAt = Time.time + 1e6f; HideCorpse(); return; }
        dead = false; health = maxHealth; threat = null;
        ApplyBodyColor();
        if (role == Role.Bandit) { gameObject.SetActive(false); return; }
        var p = homePos; p.y = Nav.HeightAt(p); transform.position = p;
        GameLog.Add($"{displayName} est de retour (réapparition)");
        forceThink = true;
    }

    // ================================================================== automate de combat (slide 33)
    public static Vector3 TargetPos(object t) => t is Npc n ? n.transform.position : t is PlayerCtl p ? p.transform.position : t is WObj o && o ? o.transform.position : Vector3.zero;
    static bool TargetAlive(object t) => t is Npc n ? n && !n.dead && n.gameObject.activeInHierarchy : t is PlayerCtl p ? p && p.alive : t is WObj o && o && o.gameObject.activeInHierarchy;

    void UpdateCombat()
    {
        if (threat == null) { combatState = "Aucune cible"; combatAnim = ""; return; }
        var tp = TargetPos(threat);
        float d = Vector3.Distance(Flat2(tp), Flat2(transform.position));
        currentWeapon = WObj.Get(state[El.RightHand].id);
        float dmg = currentWeapon ? Items.Damage(currentWeapon.item) : 6;
        if (health < 25 && role != Role.Bandit && role != Role.Guard) { combatState = "Repli"; threatUntil = Time.time + 20; return; }
        if (state[El.Combat].v == "distance")
        {
            FaceTowards(tp);
            if (d < 5) { combatState = "Repli (trop proche)"; if (Arrived) MoveTo(transform.position + Flat(transform.position - tp) * 4, true, 0.3f); }
            else if (d > 26) { combatState = "Approche"; if (Arrived || Time.frameCount % 20 == 0) MoveTo(tp, true, 18); }
            else { combatState = "Tir"; StopMoving(); combatAnim = "Shoot"; if (Time.time > nextShot) { nextShot = Time.time + 1.7f; Projectile.Fire(Eye + transform.forward * 0.5f, TargetAim(threat), this, 18, false); } }
            return;
        }
        // mêlée : déplacement, attaque, défense
        if (d > 1.8f)
        {
            combatState = "Approche"; combatAnim = "Ready";
            if (Arrived || Time.frameCount % 15 == 0) MoveTo(tp, true, 1.4f);
            return;
        }
        StopMoving(); FaceTowards(tp);
        bool targetSwinging = threat is PlayerCtl pc && Time.time - pc.lastSwing < 0.35f;
        if (targetSwinging && Time.time > blockUntil && UnityEngine.Random.value < 0.02f + bravery * 0.04f) { blockUntil = Time.time + 0.7f; combatState = "Défense"; combatAnim = "Block"; return; }
        if (Time.time < blockUntil) { combatState = "Défense"; combatAnim = "Block"; return; }
        combatState = "Attaque"; combatAnim = "Attack";
        if (Time.time > nextAttack)
        {
            nextAttack = Time.time + 1.25f;
            if (threat is PlayerCtl p) p.TakeDamage(dmg * (role == Role.Bandit ? 0.5f : 0.6f), this);
            else if (threat is Npc n) n.OnHit(this, dmg * 0.6f, currentWeapon ? currentWeapon.label : "poing");
            else if (threat is WObj) Say("Hiya !", 0.8f);
            Noise.Emit(transform.position, 10, this, "combat");
        }
    }
    static Vector3 TargetAim(object t) => t is Npc n ? n.Eye - Vector3.up * 0.3f : t is PlayerCtl p ? p.EyePos - Vector3.up * 0.4f : TargetPos(t) + Vector3.up;

    // ================================================================== mini-jeux (slide 32) : arc depuis le créneau, rochers
    void UpdateMinigame()
    {
        var target = All.Where(n => n.role == Role.Bandit && !n.dead && n.gameObject.activeInHierarchy).OrderBy(n => Vector3.Distance(n.transform.position, transform.position)).FirstOrDefault();
        if (!target) return;
        float d = Vector3.Distance(target.transform.position, transform.position);
        FaceTowards(target.transform.position);
        if (Time.time < nextShot) return;
        if (state[El.Minigame].v == "arc" && d < 45) { nextShot = Time.time + 1.6f; Projectile.Fire(Eye + transform.forward * 0.6f, target.Eye - Vector3.up * 0.3f, this, 20, false); }
        else if (state[El.Minigame].v == "rochers" && d < 22) { nextShot = Time.time + 2.2f; Projectile.Fire(Eye + transform.forward * 0.6f, target.transform.position + Vector3.up * 0.5f, this, 16, true); }
    }
}
