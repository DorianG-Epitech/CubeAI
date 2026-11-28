using System.Linq;
using System.Text;
using UnityEngine;

/// Outils de debug visuels (slide 6 : "outils de programmation visuelle et de debug", slide 36 : affichage de l'état courant/requis
/// et des actions restantes) : étiquettes, cônes de perception, chemins, arbre MBT coloré, collecteur d'état, GOAP, utilités.
public class DebugOverlay : MonoBehaviour
{
    public static bool On = true, Cones = true, Paths = true, Labels = true;
    public static int Page = 0; // 0 état/recherche, 1 MBT, 2 GOAP/utilité/mémoire
    public static Npc Selected;
    static readonly string[] PageNames = { "État & recherche (slide 36)", "MBT + collecteur (slides 41-52)", "GOAP, utilité, perception, mémoire" };

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Tab)) On = !On;
        if (Input.GetKeyDown(KeyCode.F2)) Cones = !Cones;
        if (Input.GetKeyDown(KeyCode.F3)) Paths = !Paths;
        if (Input.GetKeyDown(KeyCode.F4)) Labels = !Labels;
        if (Input.GetKeyDown(KeyCode.F6)) Page = (Page + 1) % 3;
        if (Input.GetKeyDown(KeyCode.V) && PlayerCtl.I) { var n = PlayerCtl.I.LookNpc(40); if (n) Selected = n; }
        if (Input.GetKeyDown(KeyCode.RightBracket)) Cycle(1);
        if (Input.GetKeyDown(KeyCode.LeftBracket)) Cycle(-1);
        if (!Selected && Npc.All.Count > 0) Selected = Npc.All[0];
    }
    static void Cycle(int d)
    {
        var l = Npc.All.Where(n => n.gameObject.activeInHierarchy).ToList();
        if (l.Count == 0) return;
        int i = Mathf.Max(0, l.IndexOf(Selected));
        Selected = l[(i + d + l.Count) % l.Count];
    }

    void LateUpdate()
    {
        DebugDraw.lines.Clear();
        if (!On) return;
        var cam = Camera.main.transform.position;
        foreach (var n in Npc.All)
        {
            if (!n.gameObject.activeInHierarchy || n.dead) continue;
            if (Vector3.Distance(n.transform.position, cam) > 60) continue;
            if (Cones)
            {
                var c = n.seesPlayer ? new Color(1, 0.2f, 0.2f, 0.9f) : n.threat != null ? new Color(1, 0.6f, 0, 0.8f) : new Color(1, 1, 0.3f, 0.45f);
                var e = n.Eye; float r = n.sightRange * (DayNight.IsNight ? 0.55f : 1f);
                var f = n.transform.forward;
                var l = Quaternion.Euler(0, -n.fov / 2, 0) * f; var rr = Quaternion.Euler(0, n.fov / 2, 0) * f;
                DebugDraw.Line(e, e + l * r, c); DebugDraw.Line(e, e + rr * r, c);
                Vector3 prev = e + l * r;
                for (int i = 1; i <= 12; i++) { var d = Quaternion.Euler(0, -n.fov / 2 + n.fov * i / 12f, 0) * f; var p = e + d * r; DebugDraw.Line(prev, p, c); prev = p; }
                if (n.seesPlayer && PlayerCtl.I) DebugDraw.Line(e, PlayerCtl.I.EyePos - Vector3.up * 0.3f, Color.red);
                if (Time.time - 0 < 1e9 && !string.IsNullOrEmpty(n.heardWhat)) { }
            }
            if (Paths)
            {
                var path = n.CurrentPath;
                if (path != null && path.Count > 0)
                {
                    var prev = n.transform.position + Vector3.up * 0.1f;
                    foreach (var p in path) { var q = p + Vector3.up * 0.1f; DebugDraw.Line(prev, q, new Color(0.2f, 0.9f, 1f)); prev = q; }
                }
                var a = n.CurAction;
                if (a != null && a.target) DebugDraw.Line(n.Eye, a.target.transform.position + Vector3.up * 0.5f, new Color(1, 0.3f, 1));
                if (n.threat != null) DebugDraw.Line(n.Eye, Npc.TargetPos(n.threat) + Vector3.up, new Color(1, 0.1f, 0.1f));
            }
        }
        if (Selected && Selected.gameObject.activeInHierarchy) DebugDraw.Circle(Selected.transform.position + Vector3.up * 0.05f, 0.8f, new Color(0.3f, 1f, 0.3f));
    }

    static string Col(NodeStatus s, bool visited)
    {
        switch (s)
        {
            case NodeStatus.Running: return "#5aaaff";
            case NodeStatus.Success: return "#66dd66";
            case NodeStatus.Failure: return "#ff6666";
        }
        return visited ? "#bbbbbb" : "#888888";
    }

    void OnGUI()
    {
        if (!On || !Hud.I) return;
        var cam = Camera.main;
        var st = Hud.I.Small;
        if (Labels)
        {
            foreach (var n in Npc.All)
            {
                if (!n.gameObject.activeInHierarchy) continue;
                float d = Vector3.Distance(cam.transform.position, n.transform.position);
                if (d > 28) continue;
                var sp = cam.WorldToScreenPoint(n.Eye + Vector3.up * 0.75f);
                if (sp.z < 0) continue;
                var a = n.CurAction;
                var sb = new StringBuilder();
                sb.Append($"<color=#ffd94a>{n.behavior}</color>");
                if (a != null) sb.Append($"\n<color=#ff88ff>> {a.name}</color>");
                else if (!string.IsNullOrEmpty(n.anim) && n.anim != "Talk") sb.Append($"\n<color=#aaddff>anim : {n.anim}</color>");
                if (n.state[El.Combat].v != "aucun") sb.Append($"\n<color=#ff6666>combat : {n.combatState}</color>");
                if (n.goapPlan != null && n.behavior == "Faim (GOAP)") sb.Append($"\n<color=#99ff99>GOAP : {n.goapPlan}</color>");
                var r = new Rect(sp.x - 160, Screen.height - sp.y - 62, 320, 60);
                GUI.Label(r, sb.ToString(), new GUIStyle(st) { alignment = TextAnchor.LowerCenter, wordWrap = true });
            }
        }
        DrawPanel();
        // statistiques globales (slide 54)
        var sr = new Rect(Screen.width - 420, 40, 410, 150);
        GUI.Box(sr, "", Hud.I.Box);
        GUI.Label(new Rect(sr.x + 8, sr.y + 4, sr.width - 16, sr.height), "<b>Statistiques de la recherche d'état (slide 54)</b>\n" + StateSearch.Stats.Dump() +
            $"\nBase : {ActionDb.XmlEntries} entrées XML + {ActionDb.GeneratedCount} actions d'unstance générées", st);
    }

    Vector2 scroll;
    void DrawPanel()
    {
        var n = Selected; if (!n) return;
        var r = new Rect(Screen.width - 520, 196, 510, Screen.height - 420);
        GUI.Box(r, "", Hud.I.Box);
        var sb = new StringBuilder();
        sb.Append($"<b>{n.displayName}</b> ({n.role}) – {n.behavior}   <size=11>[F6] page {Page + 1}/3 : {PageNames[Page]}</size>\n");
        if (Page == 0)
        {
            sb.Append("<color=#ffcc66><b>État courant</b></color>\n");
            foreach (var k in Els.All) sb.Append($"  {Els.Fr(k)} : {(n.state.IsDefault(k) ? "<color=#888888>" + n.state[k] + "</color>" : n.state[k].ToString())}\n");
            if (n.kcd1Sitting) sb.Append("  <color=#ff8888>(KCD1 : assis visuellement, mais la posture est inconnue hors du MBT)</color>\n");
            sb.Append("<color=#ffcc66><b>État requis (collecté + obligations)</b></color>\n");
            if (n.lastRequired != null) foreach (var kv in n.lastRequired.req) sb.Append($"  {Els.Fr(kv.Key)} : {kv.Value}\n");
            sb.Append($"<color=#ffcc66><b>Actions restantes</b></color>  (urgence {n.lastUrgency}, {n.execStatus})\n");
            if (n.plan != null) for (int i = 0; i < n.plan.Count; i++)
                {
                    var a = n.plan[i];
                    string c = i < n.planIdx ? "#777777" : i == n.planIdx && n.Busy ? "#ff88ff" : "#ffffff";
                    sb.Append($"  <color={c}>{i + 1}. {a.name}{(a.generated ? " <i>(générée)</i>" : "")}{(a.combined ? " <i>(combinée)</i>" : "")}  prio {a.priority}</color>\n");
                }
            if (n.lastSearch != null) sb.Append($"  sélection : {n.lastSearch.selected}/{n.lastSearch.total} modèles→actions, {n.lastSearch.steps} étapes A*{(n.lastSearch.fallback ? ", repli" : "")}\n  {n.lastSearch.selectedSummary}\n");
            sb.Append("<color=#ffcc66><b>Historique des requêtes</b></color>\n");
            foreach (var h in n.searchHistory.AsEnumerable().Reverse().Take(6)) sb.Append("  " + h + "\n");
        }
        else if (Page == 1)
        {
            sb.Append("<color=#ffcc66><b>Arbre MBT</b></color>  <size=11><color=#5aaaff># en cours</color> <color=#66dd66># réussi</color> <color=#ff6666># échec</color> <color=#888888># non visité</color></size>\n");
            if (n.run != null) Tree(sb, n.run.root, 0);
            sb.Append("<color=#ffcc66><b>Collecteur d'état requis</b></color>\n");
            foreach (var e in n.collector.stack)
            {
                bool over = n.collector.Overridden(e);
                sb.Append(over ? $"  <color=#888888><i>{Els.Fr(e.el)} = {e.val} (écrasé)</i></color>\n" : $"  <color=#ff9955>{Els.Fr(e.el)} = {e.val}</color>  ← {e.src.Kind}\n");
            }
            if (n.run != null) { sb.Append("<color=#ffcc66><b>Variables (types utilisateur)</b></color>\n"); sb.Append(Indent(n.run.ctx.bb.Dump())); }
            var msgs = n.Inbox.ToList();
            if (msgs.Count > 0) sb.Append($"Boîte de messages : {string.Join(", ", msgs.Select(m => m.type + " de " + m.from.displayName))}\n");
        }
        else
        {
            var w = n.goapWorld;
            sb.Append($"<color=#ffcc66><b>GOAP faim (slides 23-24)</b></color>\n  faim {n.hunger:0} % · {w}\n");
            var pl = Goap.Solve(n);
            sb.Append($"  Plan choisi : <color=#99ff99>{pl}</color>\n  Solutions possibles :\n");
            foreach (var alt in pl.alternatives) sb.Append($"    {alt.seq}  (coût {alt.cost})\n");
            sb.Append("  Actions : ");
            sb.Append(string.Join(" · ", Goap.Actions(n).Select(a => $"{a.name}[{a.cost}]")) + "\n");
            sb.Append("<color=#ffcc66><b>Utilité des comportements (planification)</b></color>\n");
            foreach (var kv in n.utility.OrderByDescending(x => x.Value)) sb.Append($"  {(kv.Key == n.behavior ? "> " : "  ")}{kv.Key} : {kv.Value:0}\n");
            sb.Append($"  Emploi du temps : {n.ScheduledBehavior()}\n");
            sb.Append("<color=#ffcc66><b>Perception</b></color>\n");
            sb.Append($"  voit le joueur : {(n.seesPlayer ? "OUI" : "non")} · portée {n.sightRange:0} m · angle {n.fov:0}° · entendu : {n.heardWhat}\n");
            sb.Append($"  menace : {(n.threat is Npc t ? t.displayName : n.threat is PlayerCtl ? "joueur" : n.threat is WObj wo ? wo.label : "aucune")} · veut se battre : {n.WantsFight}\n");
            sb.Append($"  automate de combat : {n.combatState}  · réaction au dernier coup : {n.lastHitReaction}\n");
            var m = n.PlayerMem;
            sb.Append("<color=#ffcc66><b>Mémoire du joueur</b></color>\n");
            sb.Append($"  relation {m.relation:0} · agressions {m.aggressions} · insultes {m.insults} · cadeaux {m.gifts} · discussions {m.talks}\n  vu il y a {(m.lastSeen < 0 ? "jamais" : (Time.time - m.lastSeen).ToString("0") + " s")} · hostile : {n.Hostile(PlayerCtl.I)}\n");
        }
        scroll = GUI.BeginScrollView(new Rect(r.x + 6, r.y + 4, r.width - 10, r.height - 8), scroll, new Rect(0, 0, r.width - 30, 1400));
        GUI.Label(new Rect(0, 0, r.width - 30, 1400), sb.ToString(), new GUIStyle(Hud.I.Small) { wordWrap = true, fontSize = 12 });
        GUI.EndScrollView();
    }
    static string Indent(string s) => string.Join("\n", s.Split('\n').Where(x => x.Length > 0).Select(x => "  " + x)) + "\n";
    static void Tree(StringBuilder sb, MNode node, int depth)
    {
        if (depth > 12) return;
        sb.Append(new string(' ', depth * 3));
        sb.Append($"<color={Col(node.status, node.visited)}>{node.title}</color>");
        if (!string.IsNullOrEmpty(node.Info) && node.visited) sb.Append($" <size=10><color=#cccccc>– {Trunc(node.Info, 90)}</color></size>");
        sb.Append('\n');
        foreach (var k in node.kids) Tree(sb, k, depth + 1);
    }
    static string Trunc(string s, int n) => s.Length <= n ? s : s.Substring(0, n) + "…";
}

public static class Scenarios
{
    public static Npc Find(string prefix) => Npc.All.FirstOrDefault(n => n.displayName.StartsWith(prefix));
    public static WObj Dummy;

    /// Slide 38 : un objet est tombé par terre + état requis "couché, vêtements enlevés".
    public static void DroppedBowl()
    {
        var h = Find("Hana"); if (!h) return;
        var bowl = WorldBuilder.HanaBowl;
        if (h.state[El.LeftHand].id != bowl.wuid && h.state[El.RightHand].id != bowl.wuid)
        {
            if (bowl.holder is Npc other) other.ReleaseFromHand(bowl);
            if (bowl.holder is PlayerCtl p) p.ForceRelease(bowl);
            h.ReceiveItemInHand(bowl, El.LeftHand);
        }
        var hand = h.state[El.LeftHand].id == bowl.wuid ? El.LeftHand : El.RightHand;
        h.DropAside(bowl, hand);
        h.forcedBehavior = "Dormir"; h.forcedUntil = Time.time + 45;
        h.StartBehavior("Dormir", 99);
        GameLog.Add("Scénario slide 38 : Hana a lâché son bol et doit aller se coucher");
    }
    public static void AlarmComparison()
    {
        if (!Dummy)
        {
            Dummy = WorldBuilder.Item(ItemKind.Rock, new Vector3(-5.5f, 0.1f, 28.5f), "Mannequin d'alerte");
            Dummy.transform.localScale = new Vector3(3, 6, 3);
        }
        foreach (var n in new[] { Find("Vojta"), Find("Zdena") }) if (n) n.SetThreat(Dummy, 10);
        GameLog.Add("Alerte : Vojta (KCD1) et Zdena (KCD2) doivent passer en combat");
    }
    public static void Hungry() { var j = Find("Jan"); if (j) { j.hunger = 100; j.goapWorld.hungry = true; } }
}
