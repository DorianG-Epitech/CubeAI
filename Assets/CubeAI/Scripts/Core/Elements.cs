using System;
using System.Collections.Generic;
using System.Text;

// ============================================================================
// Slides 26-32 : l'état d'un PNJ est un ensemble d'ÉLÉMENTS indépendants.
// Chaque élément = (valeur, wuid). wuid = identifiant d'objet du monde (-1 = invalide).
// Ajouter un nouveau type d'élément n'influence pas les éléments existants (slide 73).
// ============================================================================
public enum El
{
    Stance,        // debout (défaut), assis, allongé, cheval, charrette, accroupi  (slide 26)
    LeftHand,      // contenu main gauche (slide 26)
    RightHand,     // contenu main droite (slide 26)
    Unstance,      // animation In-Loop-Out (slide 27-28)
    Equipment,     // vêtements / armure (slide 32)
    Minigame,      // arc depuis un créneau, lancer de rochers (slide 32)
    ItemSetAside,  // objet posé temporairement, à remettre en place (slide 33)
    HorseUsage,    // cheval utilisé + réservation (slide 33)
    ItemsToReturn, // objets confisqués à ranger au poste de garde (slide 33)
    Combat,        // automates de combat (slide 33)
}

public static class Els
{
    public static readonly El[] All = (El[])Enum.GetValues(typeof(El));
    public const int Count = 10;
    public const int Invalid = -1;
    public const int Any = -2; // joker utilisé dans les états requis

    public static Elem Default(El e)
    {
        switch (e)
        {
            case El.Stance: return new Elem("debout", Invalid);
            case El.LeftHand:
            case El.RightHand: return new Elem("vide", Invalid);
            case El.Equipment: return new Elem("vetements", Invalid);
            default: return new Elem("aucun", Invalid);
        }
    }

    public static bool IsHand(El e) => e == El.LeftHand || e == El.RightHand;

    // Éléments "liés" (slide 53 : sélection des actions – éléments liés)
    public static readonly Dictionary<El, El[]> Related = new Dictionary<El, El[]>
    {
        { El.Stance,        new[] { El.LeftHand, El.RightHand, El.Unstance, El.HorseUsage } },
        { El.LeftHand,      new[] { El.Stance, El.Unstance, El.ItemSetAside, El.ItemsToReturn } },
        { El.RightHand,     new[] { El.Stance, El.Unstance, El.ItemSetAside } },
        { El.Unstance,      new[] { El.Stance, El.LeftHand, El.RightHand } },
        { El.Equipment,     new[] { El.LeftHand, El.RightHand, El.Stance } },
        { El.Minigame,      new[] { El.RightHand, El.LeftHand, El.Stance } },
        { El.ItemSetAside,  new[] { El.LeftHand, El.RightHand, El.Stance } },
        { El.HorseUsage,    new[] { El.Stance } },
        { El.ItemsToReturn, new[] { El.LeftHand, El.Stance } },
        { El.Combat,        new[] { El.RightHand, El.Stance } },
    };

    public static string Fr(El e)
    {
        switch (e)
        {
            case El.Stance: return "Posture";
            case El.LeftHand: return "MainGauche";
            case El.RightHand: return "MainDroite";
            case El.Unstance: return "Unstance";
            case El.Equipment: return "Équipement";
            case El.Minigame: return "MiniJeu";
            case El.ItemSetAside: return "ObjetMisDeCôté";
            case El.HorseUsage: return "UsageCheval";
            case El.ItemsToReturn: return "ObjetsÀRendre";
            case El.Combat: return "Combat";
        }
        return e.ToString();
    }
}

[Serializable]
public struct Elem : IEquatable<Elem>
{
    public string v;
    public int id;
    public Elem(string v, int id) { this.v = v; this.id = id; }
    public bool Equals(Elem o) => v == o.v && id == o.id;
    public override bool Equals(object obj) => obj is Elem o && Equals(o);
    public override int GetHashCode() => (v == null ? 0 : v.GetHashCode()) * 31 + id;
    public bool Matches(Elem required) => v == required.v && (required.id == Els.Any || required.id == id);
    public override string ToString()
    {
        if (id == Els.Invalid) return v;
        if (id == Els.Any) return v + " (n'importe)";
        var o = WObj.Get(id);
        return v + " (" + (o ? o.label : "wuid " + id) + ")";
    }
}

/// État courant complet d'un PNJ – stocké HORS des arbres (slide 73 : "ne gardez pas l'état des PNJ uniquement dans les scripts/MBT").
public sealed class NpcState : IEquatable<NpcState>
{
    public readonly Elem[] e = new Elem[Els.Count];
    int hash; bool hashed;

    public NpcState() { foreach (var x in Els.All) e[(int)x] = Els.Default(x); }
    public NpcState(NpcState o) { Array.Copy(o.e, e, Els.Count); }

    public Elem this[El k] { get => e[(int)k]; set { e[(int)k] = value; hashed = false; } }

    public NpcState With(El k, Elem v) { var s = new NpcState(this); s[k] = v; return s; }
    public bool IsDefault(El k) => e[(int)k].Equals(Els.Default(k));

    public bool Equals(NpcState o)
    {
        if (o == null) return false;
        for (int i = 0; i < Els.Count; i++) if (!e[i].Equals(o.e[i])) return false;
        return true;
    }
    public override bool Equals(object obj) => Equals(obj as NpcState);
    public override int GetHashCode()
    {
        if (!hashed) { int h = 17; for (int i = 0; i < Els.Count; i++) h = h * 486187739 + e[i].GetHashCode(); hash = h; hashed = true; }
        return hash;
    }
    public bool Holds(int wuid) => this[El.LeftHand].id == wuid || this[El.RightHand].id == wuid;

    public string Dump(bool onlyNonDefault = false)
    {
        var sb = new StringBuilder();
        foreach (var k in Els.All)
        {
            if (onlyNonDefault && IsDefault(k)) continue;
            sb.Append(Els.Fr(k)).Append(": ").Append(this[k]).Append('\n');
        }
        return sb.ToString();
    }
}

/// État requis partiel (seuls les éléments contraints).
public sealed class RequiredState
{
    public readonly Dictionary<El, Elem> req = new Dictionary<El, Elem>();
    public Elem this[El k] { set => req[k] = value; }
    public bool Has(El k) => req.ContainsKey(k);
    public bool SatisfiedBy(NpcState s)
    {
        foreach (var kv in req) if (!s[kv.Key].Matches(kv.Value)) return false;
        return true;
    }
    public int Unsatisfied(NpcState s)
    {
        int n = 0;
        foreach (var kv in req) if (!s[kv.Key].Matches(kv.Value)) n++;
        return n;
    }
    public RequiredState Clone() { var r = new RequiredState(); foreach (var kv in req) r.req[kv.Key] = kv.Value; return r; }
    public static RequiredState FromFull(NpcState s) { var r = new RequiredState(); foreach (var k in Els.All) r.req[k] = s[k]; return r; }
    public string Dump()
    {
        var sb = new StringBuilder();
        foreach (var kv in req) sb.Append(Els.Fr(kv.Key)).Append(": ").Append(kv.Value).Append('\n');
        return sb.ToString();
    }
}

/// Urgence d'une demande de changement d'état (slide 62).
public enum Urgency { Default, Slow, Fast, Instant }
