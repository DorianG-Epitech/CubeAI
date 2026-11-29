using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Foyer : membres, maison (intérieur), table familiale, bourse commune, arbre généalogique.
public class Family
{
    public static readonly List<Family> All = new List<Family>();
    public string name;
    public readonly List<Npc> members = new List<Npc>();
    public Bounds home;
    public WObj table;
    public readonly List<WObj> seats = new List<WObj>();
    public string houseName;
    public Family(string n, string house) { name = n; houseName = house; All.Add(this); }
    public IEnumerable<Npc> Alive => members.Where(m => m && !m.dead);
    public bool InHome(Vector3 p) => home.size != Vector3.zero && home.Contains(new Vector3(p.x, home.center.y, p.z));
}

/// Relation entre deux PNJ (valeurs d'opinion) : amitié/haine, romance, familiarité.
public class Rel
{
    public float friendship;   // -100 (haine) .. 100 (amitié)
    public float romance;      // 0..100
    public int talks;
    public string kin = "";    // lien de parenté ("époux", "fille", "père"...)
    public string Label => friendship <= -50 ? "hait" : friendship <= -15 ? "n'aime pas" : romance >= 60 ? "aime (amour)" : friendship >= 60 ? "grand ami" : friendship >= 25 ? "ami" : "connaissance";
}

/// Souvenir daté (affiché dans le panneau d'inspection et utilisé dans les dialogues).
public class MemEvent { public int day; public string clock; public string text; public float valence; }

/// Rumeur : un fait observé qui se propage de PNJ en PNJ quand ils bavardent (réputation du joueur).
public class Fact
{
    public int id; public string text; public float valence; public bool aboutPlayer; public Npc subject; public int day; public string clock; public string kind;
}
public static class Rumors
{
    public static readonly List<Fact> Facts = new List<Fact>();
    static int next = 1;
    public static Fact Add(string kind, string text, float valence, bool aboutPlayer, Npc subject, IEnumerable<Npc> witnesses)
    {
        // évite les doublons très rapprochés
        var f = Facts.LastOrDefault(x => x.kind == kind && x.subject == subject && x.aboutPlayer == aboutPlayer && x.day == DayNight.Day && Mathf.Abs(ClockH(x.clock) - DayNight.Hour) < 0.3f);
        if (f == null) { f = new Fact { id = next++, kind = kind, text = text, valence = valence, aboutPlayer = aboutPlayer, subject = subject, day = DayNight.Day, clock = DayNight.Clock }; Facts.Add(f); }
        foreach (var w in witnesses) if (w && !w.dead) w.knownFacts.Add(f.id);
        return f;
    }
    static float ClockH(string c) { var p = c.Split(':'); return int.Parse(p[0]) + int.Parse(p[1]) / 60f; }
    public static Fact Get(int id) => Facts.FirstOrDefault(f => f.id == id);
    /// Réputation du joueur dans le village : moyenne des opinions des PNJ vivants (-100..100).
    public static float PlayerReputation
    {
        get
        {
            var l = Npc.All.Where(n => n && !n.dead && n.role != Role.Bandit && n.gameObject.activeInHierarchy).ToList();
            return l.Count == 0 ? 0 : l.Average(n => n.PlayerMem.relation);
        }
    }
    public static string ReputationFr(float r) => r <= -60 ? "honni" : r <= -25 ? "mal vu" : r < 15 ? "inconnu" : r < 45 ? "apprécié" : "héros du village";
}

/// Calendrier : saisons (3 jours chacune), années (12 jours), vieillissement, naissances.
public static class Calendar
{
    public static readonly string[] SeasonsFr = { "Printemps", "Été", "Automne", "Hiver" };
    public static int Season => ((DayNight.Day - 1) / 3) % 4;
    public static int Year => 1 + (DayNight.Day - 1) / 12;
    public static string SeasonFr => SeasonsFr[Season];
    public static bool IsSunday => DayNight.Day % 7 == 0;
    public static string DayName => new[] { "Dimanche", "Lundi", "Mardi", "Mercredi", "Jeudi", "Vendredi", "Samedi" }[DayNight.Day % 7];
    public static string DateFr => $"{DayName} {DayNight.Day} – {SeasonFr}, an {Year}";
    public static float Temperature => new[] { 13f, 24f, 11f, -2f }[Season] + (DayNight.IsNight ? -6 : 0) + Weather.TempOffset;
}

/// Prix et salaires (en sous).
public static class Economy
{
    public static int Price(ItemKind k)
    {
        switch (k)
        {
            case ItemKind.Bread: return 3; case ItemKind.Apple: return 1; case ItemKind.Carrot: return 1; case ItemKind.Beer: return 2;
            case ItemKind.Cheese: return 4; case ItemKind.Sausage: return 4; case ItemKind.Fish: return 3; case ItemKind.Potion: return 6;
            case ItemKind.Sword: return 25; case ItemKind.Bow: return 18; case ItemKind.Axe: return 10; case ItemKind.Dagger: return 12;
            case ItemKind.Torch: return 2; case ItemKind.Book: return 8; case ItemKind.Shield: return 15; case ItemKind.Spear: return 14;
        }
        return 2;
    }
}
