using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Interrupteur global de la « vie » v2 (besoins, emplois du temps étendus, familles, météo...).
/// Les tests historiques (slides) tournent avec Life.Enabled = false pour garder des conditions reproductibles.
public static class Life
{
    public static bool Enabled = true;
    public static bool PermanentDeath = true;
}

/// PNJ : personnalité OCEAN/MBTI, besoins, émotions, famille, relations, souvenirs, rumeurs, santé, argent, âge.
public partial class Npc
{
    // ---- identité
    public Personality pers = Personality.Of(0.5f, 0.5f, 0.5f, 0.5f, 0.5f);
    public bool female;
    public float age = 30;
    public string job = "";
    public int wage;
    public bool v2;                 // PNJ ajouté en v2 (hors scénarios des slides)
    public Family family;
    public Npc spouse;
    public readonly List<Npc> parents = new List<Npc>(), children = new List<Npc>();
    public readonly Dictionary<Npc, Rel> rels = new Dictionary<Npc, Rel>();
    public readonly List<MemEvent> memories = new List<MemEvent>();
    public readonly HashSet<int> knownFacts = new HashSet<int>();

    // ---- besoins (0 = satisfait, 100 = critique ; la faim existe déjà)
    public float thirst = 20, fatigue = 20, dirt = 15, loneliness = 30, boredom = 30;
    // ---- émotions (0..1)
    public float joy = 0.4f, sadness, anger, fear;
    // ---- santé / état
    public float drunk;             // 0..1
    public float sickness;          // 0 = sain, >0 malade
    public float wet;               // trempé par la pluie
    public float mourning;          // deuil (0..1)
    public Npc mournFor;
    public bool pregnant; public int dueDay;
    public string idleActivity;     // animation d'ambiance (bâiller, se gratter...)
    public Npc chatPartner; public float chatUntil;
    public string lastBark = ""; float nextBark;
    float nextLifeTick, nextIdleFx;
    int lastWageDay = -1, lastHealthDay = -1;

    public bool Sick => sickness > 0.05f;
    public bool Child => age < 14;
    public bool Injured => health < maxHealth * 0.6f;
    public float LifeSpeedFactor => !Life.Enabled ? 1f : (age >= 65 ? 0.8f : Child ? 1.05f : 1f) * (health < 50 ? 0.75f : 1) * (Sick ? 0.85f : 1) * (drunk > 0.5f ? 0.8f : 1);
    public Rel RelTo(Npc o)
    {
        if (!o) return new Rel();
        if (!rels.TryGetValue(o, out var r)) { r = new Rel { friendship = Mathf.Lerp(-10, 25, 1 - pers.Distance(o.pers) * 2) }; rels[o] = r; }
        return r;
    }
    public void Remember(string text, float valence)
    {
        memories.Add(new MemEvent { day = DayNight.Day, clock = DayNight.Clock, text = text, valence = valence });
        if (memories.Count > 14) memories.RemoveAt(0);
        if (valence > 0) joy = Mathf.Clamp01(joy + valence * 0.3f); else sadness = Mathf.Clamp01(sadness - valence * 0.2f);
    }

    // ================================================================== humeur
    public float MoodValue => Mathf.Clamp(joy - sadness * 0.9f - anger * 0.6f - fear * 0.7f
        - (hunger > 70 ? 0.25f : 0) - (thirst > 70 ? 0.2f : 0) - (fatigue > 80 ? 0.2f : 0) - (Sick ? 0.3f : 0) - (loneliness > 75 ? 0.15f : 0) + (drunk > 0.3f ? 0.2f : 0) - pers.N * 0.15f + 0.1f, -1, 1);
    public string EmotionFr
    {
        get
        {
            float m = Mathf.Max(joy, sadness, anger, fear);
            if (m < 0.25f) return "calme";
            if (m == fear) return "effrayé" + (female ? "e" : "");
            if (m == anger) return "en colère";
            if (m == sadness) return mourning > 0.2f ? "en deuil" : "triste";
            return "joyeu" + (female ? "se" : "x");
        }
    }
    public string MoodFr
    {
        get
        {
            float v = MoodValue;
            string s = v > 0.55f ? "radieux" : v > 0.2f ? "de bonne humeur" : v > -0.15f ? "neutre" : v > -0.5f ? "maussade" : "au plus mal";
            if (drunk > 0.6f) s += ", ivre"; else if (drunk > 0.3f) s += ", éméché";
            if (Sick) s += ", malade"; if (Injured) s += ", blessé";
            return s;
        }
    }
    public string NeedsFr => $"faim {hunger:0} · soif {thirst:0} · fatigue {fatigue:0} · saleté {dirt:0} · solitude {loneliness:0} · ennui {boredom:0}";

    // ================================================================== tick
    void UpdateLife()
    {
        if (!Life.Enabled || dead) return;
        float m = DayNight.GameMinutesThisFrame;
        bool asleep = behavior == "Dormir" && state[El.Stance].v == "allonge";
        bool working = IsWorkBehavior(behavior);
        thirst = Mathf.Clamp(thirst + m * (0.09f + (working ? 0.05f : 0) + (Calendar.Season == 1 ? 0.04f : 0)) * (asleep ? 0.3f : 1), 0, 100);
        fatigue = Mathf.Clamp(fatigue + m * (asleep ? -0.22f : 0.075f + (working ? 0.03f : 0) + (Sick ? 0.06f : 0) + (age > 65 ? 0.02f : 0)), 0, 100);
        dirt = Mathf.Clamp(dirt + m * (working ? 0.05f : 0.015f) * (1.3f - pers.C * 0.6f), 0, 100);
        bool social = Speech != null || talkingTo != null || chatPartner != null;
        loneliness = Mathf.Clamp(loneliness + m * (social ? -0.8f : asleep ? 0.005f : 0.03f + pers.E * 0.05f), 0, 100);
        boredom = Mathf.Clamp(boredom + m * (IsFunBehavior(behavior) ? -0.5f : working ? 0.02f : asleep ? 0 : 0.05f + pers.O * 0.04f), 0, 100);
        // émotions : retour lent vers la base (névrosisme = émotions négatives plus durables)
        float k = m * 0.004f;
        joy = Mathf.MoveTowards(joy, 0.25f + 0.3f * pers.E, k);
        sadness = Mathf.MoveTowards(sadness, mourning * 0.8f, k * (1.2f - pers.N));
        anger = Mathf.MoveTowards(anger, 0, k * (1.5f - pers.N));
        fear = Mathf.MoveTowards(fear, threat != null ? 0.8f : 0, k * 3);
        mourning = Mathf.MoveTowards(mourning, 0, m * 0.0004f);
        drunk = Mathf.MoveTowards(drunk, 0, m * 0.0025f);
        if (Weather.Raining && !WorldBuilder.IsInterior(transform.position) && !asleep) wet = Mathf.Min(1, wet + m * 0.02f); else wet = Mathf.Max(0, wet - m * 0.01f);
        if (Sick) sickness = Mathf.Max(0, sickness - m * 0.0006f * (asleep ? 2.5f : 1));
        if (health < maxHealth && health > 0 && threat == null) health = Mathf.Min(maxHealth, health + m * (asleep ? 0.08f : 0.02f));

        if (Time.time >= nextLifeTick) { nextLifeTick = Time.time + 2f + Random.value; LifeTick(); }
        UpdateIdleFx();
    }

    static bool IsWorkBehavior(string b) => b == "Forger" || b == "Plumer" || b == "Cordonnier" || b == "Bûcheron" || b == "Boulangère" || b == "Ménage" || b == "Marchand" || b == "Guérisseuse"
        || b == "Prêtre" || b == "Serveuse" || b == "Aubergiste" || b == "Patrouille" || b == "Champs" || b == "Traire" || b == "Pêcher" || b == "Lavandière" || b == "Voyage à cheval" || b == "Charrette";
    static bool IsFunBehavior(string b) => b == "Soirée taverne" || b == "Jouer" || b == "Bavarder" || b == "Écouter" || b == "Lire" || b == "Pêcher" || b == "Client taverne" || b == "Danser" || b == "Flâner";

    /// Toutes les ~2 s : salaires, maladie, bavardages ambiants, naissances, vieillissement.
    void LifeTick()
    {
        float h = DayNight.Hour;
        // salaire à 18h (les travailleurs consciencieux gagnent un peu plus)
        if (wage > 0 && h >= 18 && lastWageDay != DayNight.Day) { lastWageDay = DayNight.Day; int w = Mathf.RoundToInt(wage * (0.7f + 0.6f * pers.C)); goapWorld.money += w; }
        // santé quotidienne (6h) : maladie selon saleté, pluie, hiver, contagion
        if (h >= 6 && h < 7 && lastHealthDay != DayNight.Day)
        {
            lastHealthDay = DayNight.Day;
            float p = 0.02f + dirt / 100f * 0.08f + wet * 0.08f + (Calendar.Season == 3 ? 0.05f : 0) + (age > 65 ? 0.03f : 0);
            if (!Sick && Random.value < p) { sickness = 0.6f + Random.value * 0.4f; Remember("Je suis tombé malade", -0.4f); GameLog.Add($"[SANTÉ] {displayName} est malade."); }
            if (pregnant && DayNight.Day >= dueDay) GiveBirth();
            else if (!pregnant && female && spouse && !spouse.dead && age >= 18 && age <= 42 && RelTo(spouse).romance > 60 && children.Count(c => c && !c.dead) < 4 && Random.value < 0.1f)
            { pregnant = true; dueDay = DayNight.Day + 3; Remember("J'attends un enfant !", 0.8f); GameLog.Add($"[FAMILLE] {displayName} attend un enfant."); }
        }
        // contagion
        if (Sick) foreach (var n in All) if (n != this && !n.dead && !n.Sick && Vector3.Distance(n.transform.position, transform.position) < 2.2f && Random.value < 0.02f) { n.sickness = 0.5f; GameLog.Add($"[SANTÉ] {n.displayName} a attrapé la maladie de {displayName}."); }
        if (Sick && Random.value < 0.15f) Bark(Random.value < 0.5f ? "*tousse* *tousse*" : "Atchoum !", 2);
        if (drunk > 0.5f && Random.value < 0.15f) Bark(new[] { "*hic*", "Encore une tournée !", "Je t'aime, toi... *hic*", "La la la lalala ♪" }[Random.Range(0, 4)], 2.5f);
        if (wet > 0.6f && Random.value < 0.08f) Bark("Brr, je suis trempé...", 2.5f);
        if (Calendar.Temperature < 2 && !WorldBuilder.IsInterior(transform.position) && Random.value < 0.06f) Bark("Quel froid de canard !", 2.5f);
        if (hunger > 85 && Random.value < 0.07f) Bark("J'ai l'estomac dans les talons...", 2.5f);
        if (fatigue > 88 && Random.value < 0.08f) { Bark("*bâille*", 2); }
    }

    /// Phrase d'ambiance (bark) avec délai, sans écraser une phrase en cours.
    public void Bark(string s, float dur = 3f, bool urgent = false)
    {
        if (talkingTo || (!urgent && (Time.time < nextBark || Speech != null))) return;
        nextBark = Time.time + 6 + Random.value * 6;
        lastBark = s; Say(s, dur);
    }

    /// Petites animations d'ambiance quand rien d'autre ne se passe (réalisme : on ne reste jamais figé).
    void UpdateIdleFx()
    {
        if (Time.time < nextIdleFx) return;
        nextIdleFx = Time.time + 5 + Random.value * 9;
        idleActivity = null;
        if (pose != "debout" || !Arrived || state[El.Unstance].v != "aucun") return;
        float r = Random.value;
        if (fatigue > 75 && r < 0.4f) { PlayAnim("Yawn", 2.2f); return; }
        if (r < 0.15f) PlayAnim("LookAround", 2f);
        else if (r < 0.22f && wet > 0.3f) PlayAnim("Shiver", 1.5f);
    }

    // ================================================================== événements sociaux
    /// Un PNJ témoin d'un acte du joueur : opinion directe + rumeur qui circulera.
    public static void PlayerDeed(string kind, string text, float valence, Npc subject, float radius = 14)
    {
        var p = PlayerCtl.I; if (!p) return;
        var wit = All.Where(n => n && !n.dead && n.role != Role.Bandit && (n == subject || (n.seesPlayer && Vector3.Distance(n.transform.position, p.transform.position) < radius))).ToList();
        if (wit.Count == 0) return;
        Rumors.Add(kind, text, valence, true, subject, wit);
        foreach (var w in wit) if (w != subject) w.Remember("J'ai vu l'étranger : " + text, valence * 0.5f);
    }

    /// Bavardage : échange d'une réplique entre deux PNJ (sujets selon relation, humeur, rumeurs, famille, météo).
    public string ChatLine(Npc other, int turn)
    {
        var r = RelTo(other); r.talks++;
        float compat = 1 - pers.Distance(other.pers) * 2f;               // -1..1
        float delta = (2.5f + 3f * pers.A) * (0.4f + compat) * (drunk > 0.6f && pers.A < 0.4f ? -1.5f : 1);
        r.friendship = Mathf.Clamp(r.friendship + delta, -100, 100);
        var ro = other.RelTo(this); ro.friendship = Mathf.Clamp(ro.friendship + delta, -100, 100);
        if (spouse == other) { r.romance = Mathf.Min(100, r.romance + 2); ro.romance = Mathf.Min(100, ro.romance + 2); }
        else if (!spouse && !other.spouse && !Child && !other.Child && female != other.female && Mathf.Abs(age - other.age) < 15 && r.friendship > 40)
        { r.romance = Mathf.Min(100, r.romance + 1.5f * (0.5f + pers.E)); ro.romance = Mathf.Min(100, ro.romance + 1.5f * (0.5f + other.pers.E)); }
        loneliness = Mathf.Max(0, loneliness - 12); other.loneliness = Mathf.Max(0, other.loneliness - 12);

        // rumeurs : je raconte un fait que l'autre ignore (selon mon goût du commérage)
        if (turn > 0 && Random.value < 0.3f + pers.Gossip * 0.6f)
        {
            var f = knownFacts.Select(Rumors.Get).Where(x => x != null && !other.knownFacts.Contains(x.id)).OrderByDescending(x => Mathf.Abs(x.valence)).FirstOrDefault();
            if (f != null)
            {
                other.knownFacts.Add(f.id);
                float trust = Mathf.Clamp01(0.4f + ro.friendship / 150f);
                if (f.aboutPlayer) other.PlayerMem.relation = Mathf.Clamp(other.PlayerMem.relation + f.valence * 22 * trust, -100, 100);
                else if (f.subject) other.RelTo(f.subject).friendship += f.valence * 10 * trust;
                return f.aboutPlayer ? $"Tu sais quoi ? L'étranger {f.text}." : $"Il paraît que {f.subject?.displayName} {f.text}.";
            }
        }
        if (r.friendship < -40) return new[] { $"Qu'est-ce que tu me veux, {other.displayName} ?", "Je n'ai rien à te dire.", "Tu as encore le culot de me parler ?" }[Random.Range(0, 3)];
        if (turn == 0)
        {
            if (spouse == other) return female ? "Mon chéri, tout va bien ?" : "Ma chérie, ça va ?";
            if (parents.Contains(other)) return other.female ? "Maman !" : "Papa !";
            if (children.Contains(other)) return $"Alors {other.displayName}, tu as été sage ?";
            return pers.E > 0.6f ? $"Salut {other.displayName} ! Quelle journée !" : $"Bonjour {other.displayName}.";
        }
        var opts = new List<string>();
        if (Weather.Raining) opts.Add("Cette pluie n'en finit pas...");
        if (Weather.State == "neige") opts.Add("Tu as vu cette neige ? Les enfants vont être contents.");
        if (Calendar.Season == 1 && !Weather.Raining) opts.Add("Quelle chaleur aujourd'hui !");
        if (hunger > 60) opts.Add("J'ai une de ces faims...");
        if (fatigue > 70) opts.Add("Je suis épuisé, je n'ai pas fermé l'œil.");
        if (Sick) opts.Add("Je ne me sens pas bien, je crois que j'ai attrapé froid.");
        if (mourning > 0.2f && mournFor) opts.Add($"{mournFor.displayName} me manque tellement...");
        if (children.Any(c => c && !c.dead)) { var c = children.First(x => x && !x.dead); opts.Add($"{c.displayName} grandit si vite !"); }
        if (IsWorkBehaviorJob()) opts.Add(pers.C > 0.6f ? "Il y a tant de travail, mais j'aime ça." : "Le travail, le travail... je préférerais la taverne.");
        if (goapWorld.money < 3) opts.Add("Je n'ai presque plus un sou.");
        if (r.romance > 50 && spouse != other) opts.Add("Tu es particulièrement belle aujourd'hui...".Replace("belle", other.female ? "belle" : "beau"));
        if (WorldBuilder.BanditsSeenRecently) opts.Add("Les bandits rôdent encore, j'ai peur pour les enfants.");
        float rep = PlayerMem.relation;
        if (rep > 40) opts.Add("Cet étranger est quelqu'un de bien.");
        else if (rep < -30) opts.Add("Méfie-toi de l'étranger, c'est une crapule.");
        if (Calendar.IsSunday) opts.Add("Tu viens à la messe ?");
        opts.Add(pers.O > 0.6f ? "J'aimerais tant voir Prague un jour." : "Rien de neuf sous le soleil.");
        opts.Add(MoodValue > 0.2f ? "La vie est belle, non ?" : "Les temps sont durs...");
        return opts[Random.Range(0, opts.Count)];
    }
    bool IsWorkBehaviorJob() => wage > 0 || role == Role.Smith || role == Role.Farmer || role == Role.Innkeeper;

    void GiveBirth()
    {
        pregnant = false;
        var names = female ? new[] { "Ludmila", "Jitka", "Bětka", "Vašek", "Kuba", "Pepík" } : new[] { "Vašek" };
        bool girl = Random.value < 0.5f;
        string nm = girl ? new[] { "Ludmila", "Jitka", "Bětka", "Anežka" }[Random.Range(0, 4)] : new[] { "Vašek", "Kuba", "Pepík", "Vítek" }[Random.Range(0, 4)];
        var baby = WorldBuilder.SpawnChild(nm, girl, this, spouse, 1);
        if (!baby) return;
        Remember($"Naissance de {nm} !", 1); spouse?.Remember($"Naissance de {nm} !", 1);
        foreach (var n in All) if (n.family == family && n != this) n.joy = Mathf.Min(1, n.joy + 0.4f);
        Rumors.Add("naissance", $"a eu un bébé, {nm}", 0.6f, false, this, All.Where(n => n.family == family));
        GameLog.Add($"[FAMILLE] Naissance de {nm} chez {family?.name} !");
    }

    // ================================================================== mort : deuil, héritage, tombe
    void OnDeathLife(object killer)
    {
        if (role == Role.Bandit) return;
        foreach (var n in All)
        {
            if (n == this || n.dead) continue;
            var r = n.rels.TryGetValue(this, out var rr) ? rr : null;
            bool kin = n.family == family && family != null || n.spouse == this || n.children.Contains(this) || n.parents.Contains(this);
            if (kin || (r != null && r.friendship > 40)) { n.mourning = kin ? 1 : 0.5f; n.mournFor = this; n.sadness = Mathf.Max(n.sadness, kin ? 0.9f : 0.5f); n.Remember($"{displayName} est mort...", -1); }
        }
        if (killer is PlayerCtl) { PlayerDeed("meurtre", $"a tué {displayName}", -1, this, 30); foreach (var n in All) if (n.family == family && !n.dead && n != this) n.PlayerMem.relation = -100; }
        // héritage : l'argent va au conjoint, sinon aux enfants, sinon au foyer
        var heirs = new List<Npc>();
        if (spouse && !spouse.dead) heirs.Add(spouse); else heirs.AddRange(children.Where(c => c && !c.dead && !c.Child));
        if (heirs.Count == 0) heirs.AddRange(children.Where(c => c && !c.dead));
        if (heirs.Count > 0 && goapWorld.money > 0)
        {
            int share = goapWorld.money / heirs.Count;
            foreach (var h in heirs) { h.goapWorld.money += share; h.Remember($"J'ai hérité de {share} sous de {displayName}", 0.1f); }
            GameLog.Add($"[HÉRITAGE] {displayName} lègue {goapWorld.money} sous à {string.Join(", ", heirs.Select(x => x.displayName))}.");
            goapWorld.money = 0;
        }
        if (spouse) { spouse.spouse = null; spouse.Remember($"Je suis veu{(spouse.female ? "ve" : "f")}.", -1); }
        WorldBuilder.AddGrave(this);
    }
}
