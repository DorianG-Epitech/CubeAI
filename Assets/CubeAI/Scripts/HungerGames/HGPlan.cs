using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Faits du monde (bitmask) pour le planificateur GOAP des Hunger Games.
public static class HGF
{
    public const int Armed = 1, HasFood = 2, HasWater = 4, Fed = 8, Hydrated = 16, Healthy = 32, InZone = 64, TargetDown = 128, Hidden = 256, TrapSet = 512, HasKit = 1024, Rested = 2048, Warm = 4096,
        HasWood = 1 << 13, HasStone = 1 << 14, WellArmed = 1 << 15, AtCover = 1 << 16, Scouted = 1 << 17, TargetLured = 1 << 18, Flanked = 1 << 19, Safe = 1 << 20, AllyHelped = 1 << 21, AllyFed = 1 << 22, Guarding = 1 << 23, WithGroup = 1 << 24, HasBow = 1 << 25;
    public static readonly string[] Names = { "Armé", "A de la nourriture", "A de l'eau", "Nourri", "Hydraté", "En bonne santé", "Dans la zone", "Cible éliminée", "Caché", "Piège posé", "A un kit", "Reposé", "Au chaud", "A du bois", "A des pierres", "Bien armé", "À l'abri", "Terrain repéré", "Cible attirée", "En position de revers", "En sécurité", "Allié aidé", "Allié nourri", "De garde", "Avec le groupe", "A un arc" };
    public static string Describe(int m) { var l = new List<string>(); for (int i = 0; i < Names.Length; i++) if ((m & (1 << i)) != 0) l.Add(Names[i]); return l.Count == 0 ? "—" : string.Join(", ", l); }
}

public class HGAction
{
    public string name, doc; public int pre, preNot, add, del;
    public System.Func<HGTribute, float> cost; public System.Func<HGTribute, bool> ok;
}

/// GOAP : recherche A* dans l'espace des états du monde (bitmask), coûts dépendant des compétences, de la personnalité,
/// du contexte (trajets réels, dangers, biome) et préconditions procédurales (un abri atteignable existe, une cible est connue...).
public static class HGGoap
{
    static HGAction A(string n, int pre, int preNot, int add, int del, System.Func<HGTribute, float> c, System.Func<HGTribute, bool> ok, string doc) => new HGAction { name = n, pre = pre, preNot = preNot, add = add, del = del, cost = c, ok = ok, doc = doc };
    static float I(float v) => 1 - v;
    static bool Hot(HGTribute t) => t.game.biome.id == HGBiome.DesertAride || t.game.biome.id == HGBiome.Volcan;
    public static readonly List<HGAction> Actions = new List<HGAction>
    {
        A("Rejoindre la zone", 0, HGF.InZone, HGF.InZone, 0, t => 1 + t.Travel(t.cZone), null, "1 + trajet"),
        A("Piller la Corne d'abondance", 0, HGF.WellArmed, HGF.Armed | HGF.WellArmed | HGF.HasFood | HGF.HasKit, 0, t => t.Travel(t.game.cornucopia) + 2 + 5 * I(t.pers.Bravery) - 2 * t.sk.melee + 2.5f * t.cCornDanger * I(t.sk.melee), t => t.game.cornucopiaOpen, "Corne ouverte · trajet + 2 + 5(1−courage) − 2·mêlée + 2,5·ennemis proches(1−mêlée)"),
        A("Fouiller une caisse", 0, HGF.HasKit, HGF.HasKit | HGF.HasFood, 0, t => t.Travel(t.cCrate.Value) + 2 + I(t.sk.survival), t => t.cCrate.HasValue, "caisse dans la zone · trajet + 2 + (1−survie)"),
        A("Fouiller un cadavre", 0, HGF.HasKit, HGF.HasKit | HGF.HasFood | HGF.HasWater, 0, t => t.Travel(t.cCorpse.transform.position) + 1.5f + 3 * t.pers.A, t => t.cCorpse != null, "cadavre non fouillé à < 30 m · trajet + 1,5 + 3·agréabilité"),
        A("Ramasser du bois", 0, HGF.HasWood, HGF.HasWood, 0, t => t.Travel(t.cWood.Value) + 0.8f, t => t.cWood.HasValue, "arbre/tronc · trajet + 0,8"),
        A("Ramasser des pierres", 0, HGF.HasStone, HGF.HasStone, 0, t => t.Travel(t.cStone.Value) + 0.8f, t => t.cStone.HasValue, "rocher/galets · trajet + 0,8"),
        A("Tailler une lance", HGF.HasWood | HGF.HasStone, HGF.WellArmed, HGF.Armed | HGF.WellArmed, HGF.HasWood | HGF.HasStone, t => 1.2f + 2.5f * I(t.sk.crafting) + (t.cEnemyNear ? 3 : 0), null, "bois + pierres · 1,2 + 2,5(1−artisanat) + 3 si ennemi proche"),
        A("Fabriquer un arc", HGF.HasWood | HGF.HasKit, HGF.HasBow, HGF.Armed | HGF.WellArmed | HGF.HasBow, HGF.HasWood | HGF.HasKit, t => 3 + 4 * I(t.sk.crafting) + 4 * I(t.sk.ranged) + (t.cEnemyNear ? 3 : 0), null, "bois + kit (corde) · 3 + 4(1−artisanat) + 4(1−tir)"),
        A("Cueillir des baies", 0, HGF.HasFood, HGF.HasFood, 0, t => t.Travel(t.cForage) + 1 + 2 * I(t.sk.survival), null, "trajet + 1 + 2(1−survie)"),
        A("Remplir sa gourde", 0, HGF.HasWater, HGF.HasWater, 0, t => t.Travel(t.cWater) + 1.5f + (Hot(t) ? 1.5f : 0) + 2 * I(t.sk.survival), null, "point d'eau · trajet + 1,5 (+1,5 désert/volcan) + 2(1−survie)"),
        A("Voler des provisions", 0, HGF.HasFood, HGF.HasFood | HGF.HasWater, 0, t => t.Travel(t.cVictim.transform.position) + 3 + 5 * I(t.sk.stealth) + 4 * t.pers.A + 2 * t.pers.N, t => t.cVictim != null, "ennemi occupé avec des vivres à < 25 m · trajet + 3 + 5(1−discrétion) + 4·agréabilité + 2·névrosisme"),
        A("Manger", HGF.HasFood, 0, HGF.Fed, HGF.HasFood, t => 1 + (t.cEnemyNear ? 3 : 0), null, "nourriture · 1 (+3 si ennemi proche)"),
        A("Boire", HGF.HasWater, 0, HGF.Hydrated, HGF.HasWater, t => 1 + (t.cEnemyNear ? 2 : 0), null, "eau · 1 (+2 si ennemi proche)"),
        A("Se soigner", HGF.HasKit, 0, HGF.Healthy, HGF.HasKit, t => 2 - t.sk.survival + (t.cEnemyNear ? 2 : 0), null, "kit · 2 − survie (+2 si ennemi proche)"),
        A("Panser ses plaies", HGF.AtCover, 0, HGF.Healthy, 0, t => 6 + 4 * I(t.sk.survival), null, "à l'abri · 6 + 4(1−survie)"),
        A("Gagner un abri", 0, HGF.AtCover, HGF.AtCover, 0, t => t.Travel(t.cCover.pos) + 0.5f + 2 * I(t.cCover.conc), t => t.cCover != null, "abri libre atteignable dans la zone · trajet + 0,5 + 2(1−dissimulation)"),
        A("Se cacher", HGF.AtCover, HGF.Hidden, HGF.Hidden, 0, t => 0.5f + 1.5f * I(t.sk.stealth) * I(t.cCover != null ? t.cCover.conc : 0.3f), null, "à l'abri · 0,5 + 1,5(1−discrétion)(1−dissimulation)"),
        A("Semer son poursuivant", HGF.Hidden, 0, HGF.Safe, 0, t => 0.5f + 1.5f * I(t.sk.stealth), null, "caché · 0,5 + 1,5(1−discrétion)"),
        A("Se reposer à l'abri", HGF.AtCover, 0, HGF.Rested, 0, t => 3 + (t.cEnemyNear ? 6 : 0) - (t.alliance != null && t.alliance.guard != null && t.alliance.guard != t ? 1.5f : 0), null, "à l'abri · 3 (+6 si ennemi proche, −1,5 si un allié monte la garde)"),
        A("Faire un feu", HGF.HasWood, 0, HGF.Warm, HGF.HasWood, t => 2 + I(t.sk.survival) + (t.cEnemyNear ? 5 : 0), null, "bois · 2 + (1−survie) (+5 si ennemi proche : la fumée trahit)"),
        A("Repérer depuis les hauteurs", 0, HGF.Scouted, HGF.Scouted, 0, t => t.Travel(t.cHigh.Value) + 1 + 2 * I(t.sk.tactics), t => t.cHigh.HasValue, "point haut à < 45 m · trajet + 1 + 2(1−tactique)"),
        A("Poser un piège sur un sentier", HGF.HasKit, HGF.TrapSet, HGF.TrapSet, HGF.HasKit, t => t.Travel(t.cTrapSpot) + 1 + 4 * I(t.sk.crafting), null, "kit · près d'un point d'eau / passage · trajet + 1 + 4(1−artisanat)"),
        A("Attirer dans le piège", HGF.TrapSet, 0, HGF.TargetLured, 0, t => 2 + 3 * I(t.sk.agility) + 2 * I(t.sk.tactics) + 2 * I(t.pers.Bravery), t => t.cTarget != null && t.MyTrap() != null, "piège posé + cible connue · 2 + 3(1−agilité) + 2(1−tactique) + 2(1−courage)"),
        A("Attaque surprise", HGF.TargetLured, 0, HGF.TargetDown, 0, t => 1, t => t.cTarget != null, "cible attirée · 1"),
        A("Tendre une embuscade", HGF.Hidden | HGF.Armed, 0, HGF.TargetDown, 0, t => 0.5f + 2 * I(t.sk.stealth) + t.Travel(t.cTarget.transform.position) * 0.3f, t => t.cTarget != null, "caché + armé · 0,5 + 2(1−discrétion) + 0,3·trajet"),
        A("Prendre à revers", HGF.Armed, HGF.Flanked, HGF.Flanked, 0, t => 1 + 2 * I(t.sk.tactics) + t.Travel(t.cTarget.transform.position), t => t.cTarget != null && t.FlankPartner() != null, "armé + un allié engage déjà la cible · 1 + 2(1−tactique) + trajet"),
        A("Attaque coordonnée", HGF.Armed | HGF.Flanked, 0, HGF.TargetDown, 0, t => 0.8f + 2 * I(t.sk.melee) + t.AttackRisk() * 0.5f, t => t.cTarget != null, "armé + en position de revers · 0,8 + 2(1−mêlée)"),
        A("Tirer à l'arc", HGF.HasBow, 0, HGF.TargetDown, 0, t => 1.5f + 4 * I(t.sk.ranged) + t.Travel(t.cTarget.transform.position) * 0.3f + t.AttackRisk() * 0.7f, t => t.cTarget != null, "arc · 1,5 + 4(1−tir) + trajet×0,3"),
        A("Attaquer", HGF.Armed, 0, HGF.TargetDown, 0, t => t.Travel(t.cTarget.transform.position) + 4.5f + 4 * I(t.pers.Aggressiveness) + 3 * I(t.sk.melee) + 3 * Mathf.Max(0, t.cTarget.Threat - t.Threat) + (t.cTarget.Dist(t.transform.position) > 10 ? 2 : 0) + t.AttackRisk(), t => t.cTarget != null, "armé · trajet + 4,5 + 4(1−agressivité) + 3(1−mêlée) + 3·max(0, menace cible − la sienne) (+2 si cible à > 10 m)"),
        A("Attaquer à mains nues", 0, HGF.Armed, HGF.TargetDown, 0, t => t.Travel(t.cTarget.transform.position) + 9 - 3 * t.pers.Aggressiveness + 6 * Mathf.Max(0, t.cTarget.Threat - t.Threat) + (t.cTarget.weapon != HGWeapon.Fists ? 4 : 0) - (t.game.alive <= 4 ? 6 : 0) + t.AttackRisk(), t => t.cTarget != null, "non armé · trajet + 9 − 3·agressivité + 6·max(0, écart de menace) (+4 si la cible est armée, −6 quand ≤ 4 survivants)"),
        A("Fuir", 0, HGF.Safe, HGF.Safe, 0, t => 3.5f + 2.5f * t.pers.Bravery + (t.exhausted ? 3 : 0) - (t.cThreat != null && t.cThreat.Dist(t.transform.position) < 4 ? 2 : 0), t => t.cThreat != null, "menace connue · 3,5 + 2,5·courage (+3 si épuisé, −2 si menace à < 4 m)"),
        A("Appeler à l'aide", 0, HGF.Safe, HGF.Safe, 0, t => 1 + 2 * I(t.pers.E), t => t.alliance != null && t.cThreat != null && t.game.time - t.lastCallT > 12 && (t.alliance.helpVictim != t || !t.alliance.HelpActive(t.game.time)) && t.alliance.Alive.Any(m => m != t && Vector3.Distance(m.transform.position, t.transform.position) < 30), "menace connue, allié à < 30 m, dernier appel > 12 s · 1 + 2(1−extraversion)"),
        A("Partager des vivres", HGF.HasFood, 0, HGF.AllyFed, HGF.HasFood, t => t.Travel(t.cAlly.transform.position) + 1 + 3 * I(t.pers.A), t => t.cAlly != null, "nourriture + allié affamé · trajet + 1 + 3(1−agréabilité)"),
        A("Soigner un allié", HGF.HasKit, 0, HGF.AllyHelped, HGF.HasKit, t => t.Travel(t.cAlly.transform.position) + 1 + 2 * I(t.pers.A), t => t.cAlly != null && t.cAlly.hp < 70, "kit + allié blessé · trajet + 1 + 2(1−agréabilité)"),
        A("Secourir un allié", HGF.Armed, 0, HGF.AllyHelped, 0, t => t.Travel(t.cTarget.transform.position) + 1 + 2 * I(t.pers.Bravery) + t.AttackRisk() * 0.6f, t => t.cTarget != null && t.alliance != null, "armé + appel à l'aide · trajet + 1 + 2(1−courage)"),
        A("Secourir à mains nues", 0, HGF.Armed, HGF.AllyHelped, 0, t => t.Travel(t.cTarget.transform.position) + 4 + 2 * I(t.pers.Bravery) + t.AttackRisk() * 0.6f, t => t.cTarget != null && t.alliance != null, "non armé + appel à l'aide · trajet + 4 + 2(1−courage)"),
        A("Monter la garde", 0, HGF.Guarding, HGF.Guarding, 0, t => t.Travel(t.alliance.camp) + 1 + 2 * I(t.pers.C), t => t.alliance != null, "en alliance · trajet jusqu'au camp + 1 + 2(1−conscienciosité)"),
        A("Rejoindre le groupe", 0, HGF.WithGroup, HGF.WithGroup, 0, t => t.Travel(t.alliance.camp) + 0.5f, t => t.alliance != null, "en alliance · trajet jusqu'au camp + 0,5"),
    };

    public static List<HGAction> Solve(HGTribute t, int start, int goal, out int expanded)
    {
        // préconditions procédurales et coûts évalués une fois par planification (ils dépendent du contexte, pas de l'état symbolique)
        var acts = new List<(HGAction a, float c)>();
        foreach (var a in Actions) { if (a.ok != null && !a.ok(t)) continue; acts.Add((a, Mathf.Max(0.2f, a.cost(t)))); }
        var open = new SortedSet<(float f, int seq, int s)>();
        var g = new Dictionary<int, float> { [start] = 0 };
        var par = new Dictionary<int, (int, HGAction)>();
        int seq = 0; expanded = 0;
        open.Add((H(start, goal), seq++, start));
        while (open.Count > 0 && expanded < 4000)
        {
            var cur = open.Min; open.Remove(cur);
            if ((cur.s & goal) == goal)
            {
                var plan = new List<HGAction>();
                for (int s = cur.s; par.ContainsKey(s) && s != start; s = par[s].Item1) plan.Add(par[s].Item2);
                plan.Reverse(); return plan;
            }
            expanded++;
            foreach (var (a, c) in acts)
            {
                if ((cur.s & a.pre) != a.pre || (cur.s & a.preNot) != 0) continue;
                int n = (cur.s | a.add) & ~a.del;
                if (n == cur.s) continue;
                float ng = g[cur.s] + c;
                if (g.TryGetValue(n, out var og) && og <= ng) continue;
                g[n] = ng; par[n] = (cur.s, a);
                open.Add((ng + H(n, goal), seq++, n));
            }
        }
        return null;
    }
    static float H(int s, int goal) { int m = goal & ~s; int c = 0; while (m != 0) { c += m & 1; m >>= 1; } return c * 0.5f; }
}

/// Alliance avec tableau noir partagé : cible commune, camp, garde, appel à l'aide, rôles selon les compétences.
public class HGAlliance
{
    public bool careers; // meute des Carrières (districts 1, 2, 4) formée dès le gong
    public List<HGTribute> members = new List<HGTribute>();
    public string Name => string.Join(" & ", members.Where(m => m && m.alive).Select(m => m.tName.Split(' ')[0]));
    public HGTribute focus, guard, helpVictim, helpAttacker; public float helpT = -99;
    public Vector3 camp; public HGCover campCover;
    public IEnumerable<HGTribute> Alive => members.Where(m => m && m.alive);
    public Vector3 Center() { var a = Alive.ToList(); if (a.Count == 0) return Vector3.zero; var c = Vector3.zero; foreach (var m in a) c += m.transform.position; return c / a.Count; }
    public void RequestHelp(HGTribute v, HGTribute att, float now) { helpVictim = v; helpAttacker = att; helpT = now; if (focus == null || !focus.alive) focus = att; }
    public bool HelpActive(float now) => helpVictim && helpVictim.alive && helpAttacker && helpAttacker.alive && now - helpT < 9;
    public void UpdateBoard(HGGame g)
    {
        var a = Alive.ToList();
        var pool = new List<HGTribute>(a);
        void Pick(string r, System.Func<HGTribute, float> k) { if (pool.Count == 0) return; var b = pool.OrderByDescending(k).First(); b.role = r; pool.Remove(b); }
        Pick("chasseur", m => m.sk.melee + m.sk.ranged * 0.5f + (m.weapon != HGWeapon.Fists ? 0.3f : 0));
        Pick("éclaireur", m => m.sk.tactics + m.sk.agility * 0.5f);
        Pick("cueilleur", m => m.sk.survival);
        Pick("trappeur", m => m.sk.crafting);
        foreach (var m in pool) m.role = "soutien";
        if (focus && (!focus.alive || a.All(m => Vector3.Distance(m.transform.position, focus.transform.position) > 35))) focus = null;
        var c = Center();
        campCover = g.BestCoverNear(c, 22, a.Count);
        camp = campCover != null ? campCover.pos : c;
        bool vulnerable = a.Any(m => m.VulnerableActivity);
        guard = vulnerable && a.Count >= 2 ? a.Where(m => !m.VulnerableActivity).OrderByDescending(m => (m.weapon != HGWeapon.Fists ? 1 : 0) + m.sk.tactics).FirstOrDefault() : null;
    }
}
