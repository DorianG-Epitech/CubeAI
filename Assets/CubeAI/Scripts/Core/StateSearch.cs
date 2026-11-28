using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

// ============================================================================
// Slide 37 : recherche d'état du PNJ – algorithme A*.
//   - on choisit le meilleur état candidat de la file
//   - on essaie d'appliquer toutes les actions (la plupart ont des préconditions non remplies)
//   - on ajoute les états résultants à la file
//   - on répète jusqu'à atteindre l'état requis
//   - coût de toutes les actions : 1 ; ordre d'application = PRIORITÉ
// Slide 53 : sélection d'un sous-ensemble d'actions. Slide 54 : statistiques.
// ============================================================================
public static class StateSearch
{
    public static bool UsePriority = true;   // touche P
    public static bool UseSelection = true;  // touche O
    public static readonly SearchStats Stats = new SearchStats();

    public sealed class Result
    {
        public bool ok, immediate, fallback;
        public List<GAction> plan = new List<GAction>();
        public int selected, total, steps;
        public string selectedSummary = "";
        public string error;
        public Urgency urgency;
        public override string ToString()
        {
            if (!ok) return "ÉCHEC : " + error;
            if (immediate) return "succès immédiat (état déjà atteint)";
            return string.Join(" → ", plan.Select(a => a.name));
        }
    }

    sealed class Node
    {
        public NpcState s; public int g, h, seq; public Node parent; public GAction act;
        public int F => g + h;
    }
    sealed class Cmp : IComparer<Node>
    {
        public int Compare(Node a, Node b)
        {
            int c = a.F.CompareTo(b.F); if (c != 0) return c;
            c = b.g.CompareTo(a.g); if (c != 0) return c;   // à f égal : le plus profond d'abord
            return a.seq.CompareTo(b.seq);                  // puis l'ordre d'insertion (=priorité)
        }
    }

    /// Heuristique : nombre d'éléments non satisfaits, avec 2 pour un objet à ramasser puis reposer
    /// (ObjetMisDeCôté / ObjetsÀRendre) ou pour une main qui contient déjà un autre objet (poser + prendre).
    public static int H(NpcState s, RequiredState req)
    {
        int h = 0;
        foreach (var kv in req.req)
        {
            var cur = s[kv.Key];
            if (cur.Matches(kv.Value)) continue;
            if (kv.Key == El.ItemSetAside || kv.Key == El.ItemsToReturn) h += s.Holds(cur.id) ? 1 : 2;
            else if (Els.IsHand(kv.Key) && cur.v != "vide" && kv.Value.v != "vide") h += 2;
            else h += 1;
        }
        return h;
    }

    public static PlanCandidates Candidates(Npc npc, NpcState cur, RequiredState req)
    {
        var c = new PlanCandidates();
        foreach (var k in Els.All) { c.Add(WObj.Get(cur[k].id)); }
        foreach (var kv in req.req) c.Add(WObj.Get(kv.Value.id));
        foreach (var o in npc.owned) c.Add(o);
        // objets d'aide
        var bed = WObj.Get(req.Has(El.Stance) ? req.req[El.Stance].id : -1);
        if (bed && bed.linkedStash) c.Add(bed.linkedStash);
        if (npc.homeStash) c.Add(npc.homeStash);
        if (cur[El.ItemsToReturn].id >= 0 || (req.Has(El.Equipment) && req.req[El.Equipment].v == "armure"))
            foreach (var o in WObj.AllObjs) if (o.so == SoKind.GuardStash) c.Add(o);
        return c;
    }

    public static Result Search(Npc npc, NpcState cur, RequiredState req, Urgency urg, int maxSteps = 4000, bool forceAll = false)
    {
        ActionDb.Load();
        var r = new Result { urgency = urg };
        Stats.requests++;
        if (req.SatisfiedBy(cur))
        {
            r.ok = true; r.immediate = true; Stats.immediate++;
            return r;
        }
        var cands = Candidates(npc, cur, req);
        var templates = ActionDb.ForUrgency(urg).ToList();
        r.total = templates.Count;

        // --- sélection d'actions (slide 53)
        List<ActionTemplate> chosen = templates;
        if (UseSelection && !forceAll)
        {
            var E = new HashSet<El>();
            foreach (var k in Els.All) if (!cur.IsDefault(k)) E.Add(k);
            foreach (var kv in req.req) { if (!kv.Value.Equals(Els.Default(kv.Key))) E.Add(kv.Key); if (!cur[kv.Key].Matches(kv.Value)) E.Add(kv.Key); }
            var ext = new HashSet<El>(E);
            foreach (var k in E) foreach (var rel in Els.Related[k]) ext.Add(rel);
            chosen = templates.Where(t => t.Effects.Any(ext.Contains)).ToList();
            r.selectedSummary = "éléments : " + string.Join(", ", E.Select(Els.Fr)) + " (+ liés)";
        }
        else r.selectedSummary = "toutes les actions";

        var actions = new List<GAction>();
        foreach (var t in chosen) actions.AddRange(t.Ground(npc, cands));
        if (UsePriority) actions = actions.OrderByDescending(a => a.priority).ToList(); // OrderBy est stable => ordre de la base conservé à priorité égale
        r.selected = actions.Count;

        var open = new SortedSet<Node>(new Cmp());
        var best = new Dictionary<NpcState, int>();
        var closed = new HashSet<NpcState>();
        int seq = 0;
        var start = new Node { s = cur, g = 0, h = H(cur, req), seq = seq++ };
        open.Add(start); best[cur] = 0;
        Node goal = null;
        while (open.Count > 0)
        {
            var n = open.Min; open.Remove(n);
            if (closed.Contains(n.s)) continue;
            if (req.SatisfiedBy(n.s)) { goal = n; break; }
            closed.Add(n.s);
            r.steps++;
            if (r.steps > maxSteps) break;
            foreach (var a in actions)
            {
                bool okPre;
                try { okPre = a.pre(n.s); } catch { okPre = false; }
                if (!okPre) continue;
                var ns = a.Apply(n.s);
                if (closed.Contains(ns)) continue;
                int g = n.g + a.cost;
                if (best.TryGetValue(ns, out var bg) && bg <= g) continue;
                best[ns] = g;
                open.Add(new Node { s = ns, g = g, h = H(ns, req), parent = n, act = a, seq = seq++ });
            }
        }
        Stats.Record(r.selected, r.steps);
        if (goal == null)
        {
            if (UseSelection && !forceAll)
            {
                // la recherche ne peut pas gérer les éléments si les actions liées manquent (slide 53) -> repli sur toutes les actions
                Stats.fallbacks++;
                var r2 = Search(npc, cur, req, urg, maxSteps, true);
                Stats.requests--; // ne compter qu'une requête
                r2.fallback = true;
                return r2;
            }
            r.ok = false; r.error = $"aucun plan ({r.steps} étapes, {r.selected} actions)";
            Stats.failures++;
            return r;
        }
        for (var n = goal; n.parent != null; n = n.parent) r.plan.Add(n.act);
        r.plan.Reverse();
        r.ok = true;
        return r;
    }
}

public sealed class SearchStats
{
    public int requests, immediate, failures, fallbacks, searches;
    public int maxSelected, maxSteps; public long sumSelected, sumSteps;
    public void Record(int sel, int steps)
    {
        searches++; sumSelected += sel; sumSteps += steps;
        if (sel > maxSelected) maxSelected = sel;
        if (steps > maxSteps) maxSteps = steps;
    }
    public string Dump()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Requêtes de recherche d'état : {requests}");
        sb.AppendLine($"Actions sélectionnées max / moy : {maxSelected} / {(searches > 0 ? (double)sumSelected / searches : 0):0.00}");
        sb.AppendLine($"Étapes de recherche max / moy : {maxSteps} / {(searches > 0 ? (double)sumSteps / searches : 0):0.00}");
        sb.AppendLine($"Succès immédiats : {immediate}");
        sb.AppendLine($"Replis (toutes actions) : {fallbacks}   Échecs : {failures}");
        sb.Append($"Priorité [P] : {(StateSearch.UsePriority ? "ON" : "OFF")}   Sélection [O] : {(StateSearch.UseSelection ? "ON" : "OFF")}");
        return sb.ToString();
    }
}
