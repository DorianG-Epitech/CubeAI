using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// ============================================================================
// Slides 34-35 : les actions changent l'état du PNJ.
//  - préconditions testent les éléments
//  - effets changent les valeurs des éléments
//  - la plupart des actions changent UN élément, mais certaines en changent plusieurs (slide 55)
// Les actions sont décrites dans une base de données XML (Resources/NpcActions.xml) puis "ancrées"
// (grounding) sur les objets du monde concernés par la requête.
// ============================================================================
public sealed class GAction
{
    public string name;       // ex. "Prendre bol → main gauche"
    public string type;       // nom dans la base (ex. "PickLeft")
    public Urgency urgency;
    public int priority;      // slide 37 : ordre d'application des actions
    public int cost = 1;      // slide 37 : coût de toutes les actions = 1
    public float duration = 1f;
    public string fragment;   // animation jouée
    public El[] effects;      // éléments modifiés (sélection des actions, slide 53)
    public WObj target;       // objet vers lequel marcher (délai de pathfinding, slide 72)
    public Vector3? walkPos;  // position explicite (ex. la place d'origine d'un objet)
    public Func<NpcState, bool> pre;
    public Action<NpcState> eff;
    public Action<Npc> world; // effets physiques à l'exécution
    public bool generated;    // action générée depuis les données d'unstance (slide 60)
    public bool combined;     // action combinée (slide 57)

    public NpcState Apply(NpcState s) { var n = new NpcState(s); eff(n); return n; }
    public override string ToString() => name;
}

public abstract class ActionTemplate
{
    public string Name;
    public Urgency Urgency = Urgency.Default;
    public bool HasUrgency;
    public int Priority;
    public float Duration = 1f;
    public string Fragment;
    public abstract El[] Effects { get; }
    public abstract IEnumerable<GAction> Ground(Npc npc, PlanCandidates c);

    protected GAction New(string label, WObj target = null)
    {
        return new GAction
        {
            name = label, type = Name, urgency = Urgency, priority = Priority, duration = Duration,
            fragment = Fragment ?? Name, effects = Effects, target = target
        };
    }

    public static bool CanUseHands(NpcState s) =>
        (s[El.Stance].v == "debout" || s[El.Stance].v == "accroupi") && s[El.Unstance].v == "aucun" && s[El.Minigame].v == "aucun";
    public static bool HandEmpty(NpcState s, El h) => s[h].v == "vide";
}

/// Objets candidats à l'ancrage pour une requête donnée.
public sealed class PlanCandidates
{
    public readonly List<WObj> items = new List<WObj>();
    public readonly List<WObj> sos = new List<WObj>();
    public void Add(WObj o)
    {
        if (!o) return;
        if (o.IsItem) { if (!items.Contains(o)) items.Add(o); }
        else if (!sos.Contains(o)) sos.Add(o);
    }
}

// ---------------------------------------------------------------- Posture
public sealed class ChangeStanceTemplate : ActionTemplate
{
    public string From, To;
    public SoKind[] Kinds = new SoKind[0];
    public bool HandsEmpty;
    public bool SameObject; // RequiresEqualFromToObjects (slide 35)
    static readonly El[] effS = { El.Stance };
    static readonly El[] effH = { El.Stance, El.HorseUsage };
    public override El[] Effects => To == "cheval" ? effH : effS;

    public override IEnumerable<GAction> Ground(Npc npc, PlanCandidates c)
    {
        if (Kinds.Length == 0)
        {
            var a = New(Lbl(null));
            a.pre = s => s[El.Stance].v == From && s[El.Unstance].v == "aucun" && s[El.Minigame].v == "aucun" && (!HandsEmpty || (HandEmpty(s, El.LeftHand) && HandEmpty(s, El.RightHand)));
            a.eff = s => s[El.Stance] = new Elem(To, Els.Invalid);
            string to = To;
            a.world = n => n.ApplyStance(to, null);
            yield return a;
            yield break;
        }
        foreach (var so in c.sos)
        {
            if (!Kinds.Contains(so.so)) continue;
            var o = so;
            var a = New(Lbl(o), o);
            a.pre = s => s[El.Stance].v == From && s[El.Unstance].v == "aucun" && s[El.Minigame].v == "aucun"
                         && (!SameObject || s[El.Stance].id == o.wuid)
                         && (SameObject || o.user == null || o.user == npc) && (o.reservedBy == null || o.reservedBy == npc)
                         && (!HandsEmpty || (HandEmpty(s, El.LeftHand) && HandEmpty(s, El.RightHand)))
                         && (To != "cheval" || s[El.HorseUsage].v == "aucun" || s[El.HorseUsage].id == o.wuid);
            string to = To;
            a.eff = s =>
            {
                s[El.Stance] = new Elem(to, o.wuid);
                if (to == "cheval") s[El.HorseUsage] = new Elem("cheval", o.wuid);
            };
            a.world = n => n.ApplyStance(to, o);
            yield return a;
        }
    }
    string Lbl(WObj o)
    {
        string u = HasUrgency ? " [" + Urgency + "]" : "";
        switch (To)
        {
            case "assis": return From == "allonge" ? "Se redresser (assis)" + u : "S'asseoir sur " + (o ? o.label : "?") + u;
            case "agenouille": return "S'agenouiller devant " + (o ? o.label : "?") + u;
            case "appuye": return "S'adosser à " + (o ? o.label : "?") + u;
            case "allonge": return "S'allonger dans " + (o ? o.label : "?") + u;
            case "cheval": return "Monter sur " + (o ? o.label : "?") + u;
            case "charrette": return "Monter dans " + (o ? o.label : "?") + u;
            case "accroupi": return "S'accroupir" + u;
            default: return (From == "cheval" ? "Descendre de cheval" : From == "charrette" ? "Descendre de la charrette" : From == "accroupi" ? "Se relever" : "Se lever") + u;
        }
    }
}

// ---------------------------------------------------------------- Se lever en combat (multi-éléments, slide 35/55)
public sealed class StanceToCombatTemplate : ActionTemplate
{
    public string From, To;
    public string Hand; // Right / Left / Both
    public override El[] Effects => Hand == "Both" ? new[] { El.Stance, El.LeftHand, El.RightHand } : Hand == "Left" ? new[] { El.Stance, El.LeftHand } : new[] { El.Stance, El.RightHand };
    public override IEnumerable<GAction> Ground(Npc npc, PlanCandidates c)
    {
        var own = c.items.Where(i => i.holsterable && i.owner == npc).ToList();
        if (Hand == "Both")
        {
            foreach (var r in own) foreach (var l in own)
                {
                    if (r == l || r.cat != ItemCat.Weapon || l.cat == ItemCat.Weapon) continue;
                    var rr = r; var ll = l;
                    var a = New($"Se lever en combat ({rr.label} + {ll.label}) [{Urgency}]");
                    a.pre = s => s[El.Stance].v == From && s[El.Unstance].v == "aucun" && HandEmpty(s, El.LeftHand) && HandEmpty(s, El.RightHand) && !s.Holds(rr.wuid) && !s.Holds(ll.wuid);
                    a.eff = s => { s[El.Stance] = new Elem(To, Els.Invalid); s[El.RightHand] = new Elem(rr.label, rr.wuid); s[El.LeftHand] = new Elem(ll.label, ll.wuid); };
                    a.world = n => { n.ApplyStance(To, null); n.TakeInHand(rr, El.RightHand); n.TakeInHand(ll, El.LeftHand); };
                    yield return a;
                }
            yield break;
        }
        El h = Hand == "Left" ? El.LeftHand : El.RightHand;
        foreach (var w in own)
        {
            if (h == El.RightHand && w.cat != ItemCat.Weapon) continue;
            if (h == El.LeftHand && w.cat == ItemCat.Weapon) continue;
            var ww = w;
            var a = New($"Se lever en dégainant {ww.label} ({(h == El.LeftHand ? "MG" : "MD")}) [{Urgency}]");
            a.pre = s => s[El.Stance].v == From && s[El.Unstance].v == "aucun" && HandEmpty(s, h) && !s.Holds(ww.wuid);
            a.eff = s => { s[El.Stance] = new Elem(To, Els.Invalid); s[h] = new Elem(ww.label, ww.wuid); };
            a.world = n => { n.ApplyStance(To, null); n.TakeInHand(ww, h); };
            yield return a;
        }
    }
}

// ---------------------------------------------------------------- Mains (slide 34 + question ouverte slide 72)
public sealed class HandTemplate : ActionTemplate
{
    public string Kind; // Pick, Place, SetAside, Draw, Holster, Swap, StashConfiscated
    public string Hand; // Left/Right
    El H => Hand == "Left" ? El.LeftHand : El.RightHand;
    public override El[] Effects
    {
        get
        {
            switch (Kind)
            {
                case "Place": return new[] { H, El.ItemSetAside };
                case "SetAside": return new[] { H, El.ItemSetAside };
                case "StashConfiscated": return new[] { H, El.ItemsToReturn };
                default: return new[] { H };
            }
        }
    }
    string HandFr => Hand == "Left" ? "main gauche" : "main droite";

    public override IEnumerable<GAction> Ground(Npc npc, PlanCandidates c)
    {
        El h = H;
        foreach (var it in c.items)
        {
            var o = it;
            bool owned = o.holsterable && o.owner == npc;
            switch (Kind)
            {
                case "Pick":
                {
                    if (owned) continue;
                    var a = New($"Prendre {o.label} → {HandFr}", o);
                    a.pre = s => CanUseHands(s) && HandEmpty(s, h) && !s.Holds(o.wuid) && Free(o, npc)
                                 && (s[El.ItemsToReturn].id != o.wuid);
                    a.eff = s => s[h] = new Elem(o.label, o.wuid);
                    a.world = n => n.TakeInHand(o, h);
                    yield return a; break;
                }
                case "Place":
                {
                    if (owned || o.cat == ItemCat.Money) continue;
                    var a = New($"Remettre {o.label} à sa place ({HandFr})");
                    if (o.hasHome) a.walkPos = o.homePos;
                    a.pre = s => CanUseHands(s) && s[h].id == o.wuid && s[El.ItemsToReturn].id != o.wuid;
                    a.eff = s => { s[h] = Els.Default(h); if (s[El.ItemSetAside].id == o.wuid) s[El.ItemSetAside] = Els.Default(El.ItemSetAside); };
                    a.world = n => n.PlaceHome(o, h);
                    yield return a; break;
                }
                case "SetAside":
                {
                    if (owned) continue;
                    var a = New($"Poser {o.label} temporairement ({HandFr}) [{Urgency}]");
                    a.pre = s => s[h].id == o.wuid && s[El.ItemSetAside].v == "aucun" && s[El.Stance].v != "allonge" && s[El.ItemsToReturn].id != o.wuid;
                    a.eff = s => { s[h] = Els.Default(h); s[El.ItemSetAside] = new Elem("objet", o.wuid); };
                    a.world = n => n.SetAside(o, h);
                    yield return a; break;
                }
                case "Draw":
                {
                    if (!owned) continue;
                    if (h == El.RightHand && o.cat != ItemCat.Weapon) continue;
                    if (h == El.LeftHand && o.cat == ItemCat.Weapon) continue;
                    var a = New($"Dégainer {o.label} ({HandFr})");
                    a.pre = s => s[El.Stance].v != "allonge" && s[El.Unstance].v == "aucun" && HandEmpty(s, h) && !s.Holds(o.wuid);
                    a.eff = s => s[h] = new Elem(o.label, o.wuid);
                    a.world = n => n.TakeInHand(o, h);
                    yield return a; break;
                }
                case "Holster":
                {
                    if (!owned) continue;
                    var a = New($"Rengainer {o.label} ({HandFr})");
                    a.pre = s => s[h].id == o.wuid && s[El.Unstance].v == "aucun" && s[El.Combat].v == "aucun" && s[El.Minigame].v == "aucun";
                    a.eff = s => s[h] = Els.Default(h);
                    a.world = n => n.HolsterItem(o, h);
                    yield return a; break;
                }
                case "Swap":
                {
                    if (!owned || o.cat != ItemCat.Weapon) continue;
                    foreach (var it2 in c.items)
                    {
                        if (it2 == o || !(it2.holsterable && it2.owner == npc) || it2.cat != ItemCat.Weapon) continue;
                        var b = it2;
                        var a = New($"Changer d'arme {o.label} → {b.label}");
                        a.pre = s => s[h].id == o.wuid && !s.Holds(b.wuid) && s[El.Unstance].v == "aucun" && s[El.Minigame].v == "aucun";
                        a.eff = s => s[h] = new Elem(b.label, b.wuid);
                        a.world = n => { n.HolsterItem(o, h); n.TakeInHand(b, h); };
                        yield return a;
                    }
                    break;
                }
                case "StashConfiscated":
                {
                    foreach (var st in c.sos)
                    {
                        if (st.so != SoKind.GuardStash) continue;
                        var stash = st;
                        var a = New($"Ranger {o.label} confisqué dans {stash.label}", stash);
                        a.pre = s => CanUseHands(s) && s[h].id == o.wuid && s[El.ItemsToReturn].id == o.wuid;
                        a.eff = s => { s[h] = Els.Default(h); s[El.ItemsToReturn] = Els.Default(El.ItemsToReturn); };
                        a.world = n => n.StashItem(o, h, stash);
                        yield return a;
                    }
                    break;
                }
            }
        }
    }
    static bool Free(WObj o, Npc npc) => o.holder == null || ReferenceEquals(o.holder, npc) || o.holder is WObj;
}

// ---------------------------------------------------------------- Équipement (slide 32)
public sealed class EquipmentTemplate : ActionTemplate
{
    public string From, To;
    public SoKind StashKind = SoKind.Stash;
    public override El[] Effects => new[] { El.Equipment };
    public override IEnumerable<GAction> Ground(Npc npc, PlanCandidates c)
    {
        foreach (var st in c.sos)
        {
            if (st.so != StashKind) continue;
            var stash = st;
            var a = New($"{(To == "vetements" ? "Remettre ses vêtements" : To == "armure" ? "Enfiler l'armure" : "Enlever ses vêtements")} ({stash.label})", stash);
            a.pre = s => s[El.Stance].v == "debout" && s[El.Equipment].v == From && HandEmpty(s, El.LeftHand) && HandEmpty(s, El.RightHand) && s[El.Unstance].v == "aucun";
            string to = To;
            a.eff = s => s[El.Equipment] = new Elem(to, Els.Invalid);
            a.world = n => n.SetEquipment(to);
            yield return a;
        }
    }
}

// ---------------------------------------------------------------- Mini-jeux (slide 32)
public sealed class MinigameTemplate : ActionTemplate
{
    public string Game;  // arc / rochers / aucun (sortie)
    public ItemKind RightItem = ItemKind.None;
    public override El[] Effects => new[] { El.Minigame };
    public override IEnumerable<GAction> Ground(Npc npc, PlanCandidates c)
    {
        if (Game == "aucun")
        {
            var a = New("Quitter le mini-jeu");
            a.pre = s => s[El.Minigame].v != "aucun";
            a.eff = s => s[El.Minigame] = Els.Default(El.Minigame);
            a.world = n => n.SetMinigame("aucun", null);
            yield return a; yield break;
        }
        foreach (var st in c.sos)
        {
            if (st.so != SoKind.Battlement) continue;
            var b = st; string g = Game;
            var a = New(Game == "arc" ? $"Tirer à l'arc depuis {b.label}" : $"Lancer des rochers depuis {b.label}", b);
            a.pre = s =>
            {
                if (s[El.Stance].v != "debout" || s[El.Minigame].v != "aucun" || s[El.Unstance].v != "aucun") return false;
                if (b.user != null && b.user != npc) return false;
                if (RightItem != ItemKind.None) { var r = WObj.Get(s[El.RightHand].id); return r && r.item == RightItem; }
                return HandEmpty(s, El.LeftHand) && HandEmpty(s, El.RightHand);
            };
            a.eff = s => s[El.Minigame] = new Elem(g, b.wuid);
            a.world = n => n.SetMinigame(g, b);
            yield return a;
        }
    }
}

// ---------------------------------------------------------------- Rendre le cheval (slide 33)
public sealed class ReturnHorseTemplate : ActionTemplate
{
    public override El[] Effects => new[] { El.HorseUsage };
    public override IEnumerable<GAction> Ground(Npc npc, PlanCandidates c)
    {
        foreach (var h in c.sos)
        {
            if (h.so != SoKind.Horse) continue;
            var horse = h;
            var a = New($"Ramener {horse.label} à l'écurie");
            a.pre = s => s[El.Stance].v == "debout" && s[El.HorseUsage].id == horse.wuid;
            a.eff = s => s[El.HorseUsage] = Els.Default(El.HorseUsage);
            a.world = n => n.ReturnHorse(horse);
            yield return a;
        }
    }
}

// ---------------------------------------------------------------- Automates de combat (slide 33)
public sealed class CombatTemplate : ActionTemplate
{
    public string Mode; // melee / distance / aucun
    public override El[] Effects => new[] { El.Combat };
    public override IEnumerable<GAction> Ground(Npc npc, PlanCandidates c)
    {
        string m = Mode;
        var a = New(m == "aucun" ? "Sortir du mode combat" : m == "melee" ? "Activer l'automate de combat (mêlée)" : "Activer l'automate de combat (distance)");
        a.pre = s =>
        {
            if (m == "aucun") return s[El.Combat].v != "aucun";
            if (s[El.Combat].v != "aucun" || s[El.Stance].v != "debout" || s[El.Minigame].v != "aucun") return false;
            var r = WObj.Get(s[El.RightHand].id);
            if (!r || r.cat != ItemCat.Weapon) return false;
            return m == "distance" ? r.item == ItemKind.Bow : r.item != ItemKind.Bow;
        };
        a.eff = s => s[El.Combat] = m == "aucun" ? Els.Default(El.Combat) : new Elem(m, Els.Invalid);
        a.world = n => n.SetCombatMode(m);
        yield return a;
    }
}

// ---------------------------------------------------------------- Unstances générées (slides 57-60)
[Serializable]
public sealed class UnstanceData
{
    public string Name, Stance, In, Loop, Out, Label;
    public SoKind Kind;
    public ItemKind LeftItem, RightItem; // objet pris pendant l'unstance-in
    public float LoopSpeed = 1;
}

public sealed class UnstanceTemplate : ActionTemplate
{
    public UnstanceData U;
    public string Part; // In, Out, StanceIn (combinée), StanceOut (combinée)
    public override El[] Effects
    {
        get
        {
            var l = new List<El> { El.Unstance };
            if (Part.StartsWith("Stance")) l.Add(El.Stance);
            if (U.LeftItem != ItemKind.None) l.Add(El.LeftHand);
            if (U.RightItem != ItemKind.None) l.Add(El.RightHand);
            return l.ToArray();
        }
    }
    bool NeedsSeat => U.Stance != "debout"; // assis, allongé, agenouillé, appuyé : la posture porte l'objet

    public override IEnumerable<GAction> Ground(Npc npc, PlanCandidates c)
    {
        foreach (var so in c.sos)
        {
            if (so.so != U.Kind) continue;
            var o = so;
            var a = New(Label(o), o);
            a.generated = true;
            a.combined = Part.StartsWith("Stance");
            a.fragment = Part == "In" ? U.In : Part == "Out" ? U.Out : Part == "StanceIn" ? "SitDown+" + U.In : U.Out + "+StandUp";
            if (a.combined) a.cost = 1; // une action au lieu de deux => chemin moins cher (slide 57)
            switch (Part)
            {
                case "In":
                    a.pre = s => s[El.Unstance].v == "aucun" && s[El.Minigame].v == "aucun"
                                 && (NeedsSeat ? (s[El.Stance].v == U.Stance && s[El.Stance].id == o.wuid) : s[El.Stance].v == "debout")
                                 && HandsOk(s) && (o.user == null || o.user == npc || NeedsSeat);
                    a.eff = s => { s[El.Unstance] = new Elem(U.Name, o.wuid); GiveItems(s); };
                    a.world = n => n.ApplyUnstance(U, o, true);
                    break;
                case "Out":
                    a.pre = s => s[El.Unstance].v == U.Name && s[El.Unstance].id == o.wuid;
                    a.eff = s => { s[El.Unstance] = Els.Default(El.Unstance); TakeItems(s); };
                    a.world = n => n.ApplyUnstance(U, o, false);
                    break;
                case "StanceIn":
                    a.pre = s => s[El.Unstance].v == "aucun" && s[El.Stance].v == "debout" && s[El.Minigame].v == "aucun" && HandsOk(s) && (o.user == null || o.user == npc);
                    a.eff = s => { s[El.Stance] = new Elem(U.Stance, o.wuid); s[El.Unstance] = new Elem(U.Name, o.wuid); GiveItems(s); };
                    a.world = n => { n.ApplyStance(U.Stance, o); n.ApplyUnstance(U, o, true); };
                    break;
                case "StanceOut":
                    a.pre = s => s[El.Unstance].v == U.Name && s[El.Unstance].id == o.wuid;
                    a.eff = s => { s[El.Unstance] = Els.Default(El.Unstance); TakeItems(s); s[El.Stance] = Els.Default(El.Stance); };
                    a.world = n => { n.ApplyUnstance(U, o, false); n.ApplyStance("debout", null); };
                    break;
            }
            yield return a;
        }
    }
    static string StanceVerb(string st) => st == "agenouille" ? "S'agenouiller" : st == "appuye" ? "S'adosser" : st == "allonge" ? "S'allonger" : "S'asseoir";
    // Slide 60 : objet pris pendant l'unstance-in => précondition main vide + effet sur le contenu de la main
    bool HandsOk(NpcState s) => (U.LeftItem == ItemKind.None || s[El.LeftHand].v == "vide") && (U.RightItem == ItemKind.None || s[El.RightHand].v == "vide");
    void GiveItems(NpcState s)
    {
        if (U.LeftItem != ItemKind.None) s[El.LeftHand] = new Elem(Fr(U.LeftItem) + " (unstance)", Els.Invalid);
        if (U.RightItem != ItemKind.None) s[El.RightHand] = new Elem(Fr(U.RightItem) + " (unstance)", Els.Invalid);
    }
    void TakeItems(NpcState s)
    {
        if (U.LeftItem != ItemKind.None) s[El.LeftHand] = Els.Default(El.LeftHand);
        if (U.RightItem != ItemKind.None) s[El.RightHand] = Els.Default(El.RightHand);
    }
    string Label(WObj o)
    {
        switch (Part)
        {
            case "In": return $"Unstance in : {U.Label} ({o.label})";
            case "Out": return $"Unstance out : {U.Label}";
            case "StanceIn": return $"{StanceVerb(U.Stance)} + unstance in : {U.Label} ({o.label})";
            default: return $"Unstance out + se lever : {U.Label}";
        }
    }
    public static string Fr(ItemKind k) => Items.Fr(k);
}
