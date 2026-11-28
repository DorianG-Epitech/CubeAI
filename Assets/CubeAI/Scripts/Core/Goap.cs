using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

// ============================================================================
// Slides 23-24 : Goal-Oriented Action Planning – exemple de la faim.
//   État courant : le PNJ a faim.  But : le PNJ n'a PAS faim.
//   Manger    – pré : a de la nourriture, a faim   – eff : utilise la nourriture, retire la faim
//   Cuisiner  – pré : a des ingrédients            – eff : utilise les ingrédients, crée de la nourriture
//   Commander – pré : a de l'argent                – eff : utilise l'argent, crée de la nourriture
//   Solutions possibles : Cuisiner→Manger, Commander→Manger ; le choix dépend du coût.
//   Le chemin le moins cher est trouvé avec A*.
// (+ Acheter des ingrédients / Travailler pour montrer des plans plus longs)
// ============================================================================
public struct GWorld : IEquatable<GWorld>
{
    public bool hungry; public int food, ingredients, money;
    public bool Equals(GWorld o) => hungry == o.hungry && food == o.food && ingredients == o.ingredients && money == o.money;
    public override int GetHashCode() => (hungry ? 1 : 0) + food * 3 + ingredients * 97 + money * 1009;
    public override string ToString() => $"faim={(hungry ? "oui" : "non")} nourriture={food} ingrédients={ingredients} argent={money}";
}

public sealed class GoapAction
{
    public string name, tree, preTxt, effTxt;
    public int cost;
    public Func<GWorld, bool> pre;
    public Func<GWorld, GWorld> eff;
}

public static class Goap
{
    public const int OrderPrice = 4;

    public sealed class Plan
    {
        public List<GoapAction> actions = new List<GoapAction>();
        public int cost, expanded;
        public List<(string seq, int cost)> alternatives = new List<(string, int)>();
        public override string ToString() => actions.Count == 0 ? "(rien à faire)" : string.Join(" → ", actions.Select(a => a.name)) + $"  (coût {cost})";
    }

    public static List<GoapAction> Actions(Npc npc)
    {
        return new List<GoapAction>
        {
            new GoapAction { name = "Manger", tree = "Manger", cost = 1, preTxt = "a de la nourriture, a faim", effTxt = "utilise la nourriture, retire la faim",
                pre = w => w.food > 0 && w.hungry, eff = w => { w.food--; w.hungry = false; return w; } },
            new GoapAction { name = "Cuisiner", tree = "Cuisiner", cost = npc.cookCost, preTxt = "a des ingrédients", effTxt = "utilise les ingrédients, crée de la nourriture",
                pre = w => w.ingredients > 0, eff = w => { w.ingredients--; w.food++; return w; } },
            new GoapAction { name = "Commander", tree = "Commander", cost = npc.orderCost, preTxt = $"a de l'argent (≥{OrderPrice})", effTxt = "utilise l'argent, crée de la nourriture",
                pre = w => w.money >= OrderPrice, eff = w => { w.money -= OrderPrice; w.food++; return w; } },
            new GoapAction { name = "Acheter des ingrédients", tree = "Acheter", cost = 3, preTxt = "a de l'argent (≥1)", effTxt = "utilise l'argent, crée des ingrédients",
                pre = w => w.money >= 1, eff = w => { w.money--; w.ingredients++; return w; } },
            new GoapAction { name = "Travailler", tree = "Travailler", cost = 6, preTxt = "-", effTxt = "+4 argent",
                pre = w => w.money < 8, eff = w => { w.money += 4; return w; } },
        };
    }

    sealed class N { public GWorld w; public int g; public N p; public GoapAction a; public int seq; }

    public static Plan Solve(Npc npc, HashSet<string> banned = null) => Solve(npc.goapWorld, Actions(npc), banned);

    public static Plan Solve(GWorld start, List<GoapAction> acts, HashSet<string> banned = null)
    {
        var plan = new Plan();
        var open = new SortedSet<(int f, int seq, N n)>(Comparer<(int f, int seq, N n)>.Create((a, b) => a.f != b.f ? a.f.CompareTo(b.f) : a.seq.CompareTo(b.seq)));
        var best = new Dictionary<GWorld, int>();
        int seq = 0;
        open.Add((H(start), seq++, new N { w = start }));
        best[start] = 0;
        N goal = null;
        while (open.Count > 0 && plan.expanded < 5000)
        {
            var cur = open.Min; open.Remove(cur);
            var n = cur.n;
            if (!n.w.hungry) { goal = n; break; }
            plan.expanded++;
            foreach (var a in acts)
            {
                if (banned != null && banned.Contains(a.name)) continue;
                if (!a.pre(n.w)) continue;
                var w2 = a.eff(n.w);
                int g = n.g + a.cost;
                if (best.TryGetValue(w2, out var bg) && bg <= g) continue;
                best[w2] = g;
                open.Add((g + H(w2), seq++, new N { w = w2, g = g, p = n, a = a }));
            }
        }
        if (goal == null) return plan;
        for (var n = goal; n.p != null; n = n.p) plan.actions.Add(n.a);
        plan.actions.Reverse();
        plan.cost = goal.g;
        plan.alternatives = Alternatives(start, acts, banned);
        return plan;
    }
    static int H(GWorld w) => w.hungry ? 1 : 0;

    /// Énumère les solutions possibles (profondeur ≤ 4) pour les afficher (slide 24 : "Possible solutions").
    public static List<(string, int)> Alternatives(GWorld start, List<GoapAction> acts, HashSet<string> banned)
    {
        var res = new List<(string, int)>();
        void Rec(GWorld w, List<GoapAction> path, int cost, int depth)
        {
            if (!w.hungry) { res.Add((string.Join(" → ", path.Select(p => p.name)), cost)); return; }
            if (depth >= 4) return;
            foreach (var a in acts)
            {
                if (banned != null && banned.Contains(a.name)) continue;
                if (!a.pre(w)) continue;
                if (path.Count > 0 && a.name == "Travailler" && path[path.Count - 1].name == "Travailler") continue;
                path.Add(a); Rec(a.eff(w), path, cost + a.cost, depth + 1); path.RemoveAt(path.Count - 1);
            }
        }
        Rec(start, new List<GoapAction>(), 0, 0);
        return res.Distinct().OrderBy(x => x.Item2).Take(6).ToList();
    }
}
