using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

// ============================================================================
// Arbres de comportement modulaires (MBT) – slides 6-18, 39-52, 66-71.
//  - variables de types définis par l'utilisateur (slide 8)
//  - envoi / réception de messages vers d'autres PNJ et objets (slide 8)
//  - sous-arbres = appel de fonction (slide 8)
//  - les décorateurs AJOUTENT des éléments à l'état requis (slide 39)
//  - les nœuds d'action DÉCLENCHENT le changement d'état (slide 39)
//  - le PNJ garde son état quand le MBT se termine (slide 25)
// ============================================================================
public enum NodeStatus { Idle, Running, Success, Failure }

/// Types de variables définis par l'utilisateur (slide 8).
public enum VarType { Int, Float, Bool, String, Wuid, Vector, NpcRef, FoodOrder }
[Serializable] public struct FoodOrder { public int customerId; public string dish; public int price; public override string ToString() => $"Commande({dish}, {price} sous, client #{customerId})"; }

public sealed class Blackboard
{
    public readonly Dictionary<string, (VarType t, object v)> vars = new Dictionary<string, (VarType, object)>();
    public void Set(string n, VarType t, object v) => vars[n] = (t, v);
    public T Get<T>(string n, T def = default) => vars.TryGetValue(n, out var x) && x.v is T tv ? tv : def;
    public WObj Obj(string n) => WObj.Get(Get(n, -1));
    public string Dump()
    {
        var sb = new StringBuilder();
        foreach (var kv in vars)
        {
            object v = kv.Value.v;
            string s = v is int id && kv.Value.t == VarType.Wuid ? (WObj.Get(id) ? WObj.Get(id).label + " #" + id : "invalide") : v is Npc n ? n.displayName : v?.ToString();
            sb.Append($"{kv.Key} : {kv.Value.t} = {s}\n");
        }
        return sb.ToString();
    }
}

/// Collecteur d'état requis (slides 41-52). Les décorateurs empilent des éléments,
/// un décorateur plus profond écrase le même élément (ex. MainDroite cuillère -> fourchette).
public sealed class RequiredStateCollector
{
    public sealed class Entry { public El el; public Elem val; public MNode src; }
    public readonly List<Entry> stack = new List<Entry>();
    public void Push(El e, Elem v, MNode src) => stack.Add(new Entry { el = e, val = v, src = src });
    public void Pop(MNode src) => stack.RemoveAll(x => x.src == src);
    public RequiredState Collect()
    {
        var r = new RequiredState();
        foreach (var x in stack) r[x.el] = x.val;
        return r;
    }
    public bool Overridden(Entry e) { int i = stack.IndexOf(e); for (int j = i + 1; j < stack.Count; j++) if (stack[j].el == e.el) return true; return false; }
    public void Clear() => stack.Clear();
}

public sealed class MbtCtx
{
    public Npc npc;
    public Blackboard bb = new Blackboard();
    public RequiredStateCollector collector => npc.collector;
}

public abstract class MNode
{
    public string title;
    public string Info = "";
    public readonly List<MNode> kids = new List<MNode>();
    public NodeStatus status = NodeStatus.Idle;
    public bool visited;
    public virtual string Kind => GetType().Name.Replace("Node", "");

    public NodeStatus Tick(MbtCtx c)
    {
        if (status != NodeStatus.Running) { status = NodeStatus.Running; visited = true; OnEnter(c); }
        var r = OnTick(c);
        if (r != NodeStatus.Running) { status = r; OnExit(c); }
        return r;
    }
    public void Abort(MbtCtx c)
    {
        if (status != NodeStatus.Running) return;
        foreach (var k in kids) k.Abort(c);
        OnAbort(c);
        OnExit(c);
        status = NodeStatus.Failure;
    }
    public void ResetTree() { status = NodeStatus.Idle; visited = false; foreach (var k in kids) k.ResetTree(); }
    protected virtual void OnEnter(MbtCtx c) { }
    protected abstract NodeStatus OnTick(MbtCtx c);
    protected virtual void OnExit(MbtCtx c) { }
    protected virtual void OnAbort(MbtCtx c) { }
    public MNode Add(params MNode[] n) { kids.AddRange(n); return this; }
}

// ---------------------------------------------------------------- composites
public sealed class SequenceNode : MNode
{
    int i;
    public SequenceNode(string t = "Sequence") { title = t; }
    protected override void OnEnter(MbtCtx c) { i = 0; foreach (var k in kids) k.ResetTree(); }
    protected override NodeStatus OnTick(MbtCtx c)
    {
        while (i < kids.Count)
        {
            var r = kids[i].Tick(c);
            if (r == NodeStatus.Running) return r;
            if (r == NodeStatus.Failure) return r;
            i++;
        }
        return NodeStatus.Success;
    }
}
public sealed class SelectorNode : MNode
{
    int i;
    public SelectorNode(string t = "Selector") { title = t; }
    protected override void OnEnter(MbtCtx c) { i = 0; foreach (var k in kids) k.ResetTree(); }
    protected override NodeStatus OnTick(MbtCtx c)
    {
        while (i < kids.Count)
        {
            var r = kids[i].Tick(c);
            if (r == NodeStatus.Running) return r;
            if (r == NodeStatus.Success) return r;
            i++;
        }
        return NodeStatus.Failure;
    }
}
/// Répète l'enfant (count < 0 = infini) ; s'arrête si `until` devient vrai.
public sealed class LoopNode : MNode
{
    readonly int count; int n; readonly Func<MbtCtx, bool> until;
    public LoopNode(int count = -1, Func<MbtCtx, bool> until = null, string t = "Loop") { this.count = count; this.until = until; title = t; }
    protected override void OnEnter(MbtCtx c) { n = 0; }
    protected override NodeStatus OnTick(MbtCtx c)
    {
        if (until != null && until(c)) { kids[0].Abort(c); return NodeStatus.Success; }
        var r = kids[0].Tick(c);
        if (r == NodeStatus.Running) return r;
        if (r == NodeStatus.Failure) return r;
        n++;
        if (count >= 0 && n >= count) return NodeStatus.Success;
        kids[0].ResetTree();
        return NodeStatus.Running;
    }
}

// ---------------------------------------------------------------- feuilles génériques
public sealed class WaitNode : MNode
{
    readonly float dur; float t0;
    public WaitNode(float d) { dur = d; title = $"Attendre {d:0.#} s"; }
    protected override void OnEnter(MbtCtx c) { t0 = Time.time; }
    protected override NodeStatus OnTick(MbtCtx c) => Time.time - t0 >= dur ? NodeStatus.Success : NodeStatus.Running;
}
public sealed class CondNode : MNode
{
    readonly Func<MbtCtx, bool> f;
    public CondNode(string t, Func<MbtCtx, bool> f) { title = "? " + t; this.f = f; }
    protected override NodeStatus OnTick(MbtCtx c) => f(c) ? NodeStatus.Success : NodeStatus.Failure;
}
public sealed class DoNode : MNode
{
    readonly Action<MbtCtx> f;
    public DoNode(string t, Action<MbtCtx> f) { title = t; this.f = f; }
    protected override NodeStatus OnTick(MbtCtx c) { f(c); return NodeStatus.Success; }
}
public sealed class FuncNode : MNode
{
    readonly Func<MbtCtx, NodeStatus> f; readonly Action<MbtCtx> enter;
    public FuncNode(string t, Func<MbtCtx, NodeStatus> f, Action<MbtCtx> enter = null) { title = t; this.f = f; this.enter = enter; }
    protected override void OnEnter(MbtCtx c) { enter?.Invoke(c); }
    protected override NodeStatus OnTick(MbtCtx c) => f(c);
}
public sealed class SayNode : MNode
{
    readonly Func<MbtCtx, string> txt;
    public SayNode(string t) { title = $"Dire « {t} »"; txt = _ => t; }
    public SayNode(string label, Func<MbtCtx, string> f) { title = label; txt = f; }
    protected override NodeStatus OnTick(MbtCtx c) { c.npc.Say(txt(c)); return NodeStatus.Success; }
}
public sealed class SetVarNode : MNode
{
    readonly string n; readonly VarType t; readonly Func<MbtCtx, object> v;
    public SetVarNode(string n, VarType t, Func<MbtCtx, object> v) { this.n = n; this.t = t; this.v = v; title = $"Variable {n} ({t})"; }
    protected override NodeStatus OnTick(MbtCtx c) { c.bb.Set(n, t, v(c)); return NodeStatus.Success; }
}

/// Déplacement longue distance (slide 14 "Long distance move").
/// Si la posture empêche de marcher (assis, allongé, unstance, mini-jeu), on demande d'abord un état "debout" :
/// le PNJ est resté dans l'état du comportement précédent (slide 25) et la transition est planifiée.
public sealed class MoveToNode : MNode
{
    readonly Func<MbtCtx, Vector3?> where; readonly bool run; readonly float stopDist;
    bool transition, transDone, transOk; int ticket;
    public MoveToNode(string t, Func<MbtCtx, Vector3?> w, bool run = false, float stop = 0.6f) { title = "Aller à " + t; where = w; this.run = run; stopDist = stop; }
    public override string Kind => "MoveTo";
    protected override void OnEnter(MbtCtx c)
    {
        transition = c.npc.StanceBlocksWalking;
        if (transition)
        {
            transDone = false;
            var r = new RequiredState();
            var st = c.npc.state[El.Stance].v;
            if (st == "assis" || st == "allonge") r[El.Stance] = Els.Default(El.Stance);
            r[El.Unstance] = Els.Default(El.Unstance); r[El.Minigame] = Els.Default(El.Minigame);
            Info = "transition : se mettre en marche";
            ticket = c.npc.RequestState(r, run ? Urgency.Fast : Urgency.Default, "MoveTo (transition)", ok => { transDone = true; transOk = ok; });
            return;
        }
        var p = where(c); if (p.HasValue) c.npc.MoveTo(p.Value, run, stopDist);
    }
    protected override NodeStatus OnTick(MbtCtx c)
    {
        if (transition)
        {
            if (!transDone) return NodeStatus.Running;
            if (!transOk) return NodeStatus.Failure;
            transition = false;
            var p0 = where(c); if (!p0.HasValue) return NodeStatus.Failure;
            c.npc.MoveTo(p0.Value, run, stopDist);
        }
        if (!where(c).HasValue) return NodeStatus.Failure;
        if (c.npc.StanceBlocksWalking) return NodeStatus.Failure;
        return c.npc.Arrived ? NodeStatus.Success : NodeStatus.Running;
    }
    protected override void OnAbort(MbtCtx c) { if (transition) c.npc.CancelRequest(ticket); c.npc.StopMoving(); }
}

/// Sélection d'un smart object (slide 14 "Table selection") avec réservation.
public sealed class SelectSoNode : MNode
{
    readonly SoKind kind; readonly string var; readonly Func<MbtCtx, WObj, bool> filter; readonly bool reserve;
    public SelectSoNode(SoKind k, string var, Func<MbtCtx, WObj, bool> filter = null, bool reserve = true, string t = null)
    { kind = k; this.var = var; this.filter = filter; this.reserve = reserve; title = t ?? $"Choisir {k} → {var}"; }
    protected override NodeStatus OnTick(MbtCtx c)
    {
        var cur = c.bb.Obj(var);
        if (cur && cur.so == kind && (cur.reservedBy == null || cur.reservedBy == c.npc) && (filter == null || filter(c, cur))) return NodeStatus.Success;
        WObj best = null; float bd = 1e9f;
        foreach (var o in WObj.AllObjs)
        {
            if (o.so != kind) continue;
            if (o.reservedBy != null && o.reservedBy != c.npc) continue;
            if (o.user != null && o.user != c.npc) continue;
            if (filter != null && !filter(c, o)) continue;
            float d = Vector3.Distance(o.transform.position, c.npc.transform.position);
            if (d < bd) { bd = d; best = o; }
        }
        if (!best) { Info = "aucun libre"; return NodeStatus.Failure; }
        if (reserve) c.npc.Reserve(best);
        c.bb.Set(var, VarType.Wuid, best.wuid);
        Info = best.label;
        return NodeStatus.Success;
    }
}

/// Envoi de message à un autre PNJ ou à un objet (slide 8).
public sealed class SendMsgNode : MNode
{
    readonly Func<MbtCtx, object> to; readonly string msg; readonly Func<MbtCtx, object> payload;
    public SendMsgNode(string label, Func<MbtCtx, object> to, string msg, Func<MbtCtx, object> payload = null) { title = $"Envoyer « {msg} » → {label}"; this.to = to; this.msg = msg; this.payload = payload; }
    protected override NodeStatus OnTick(MbtCtx c)
    {
        var t = to(c);
        if (t is Npc n && n && !n.dead) { n.Receive(new NpcMsg { type = msg, from = c.npc, payload = payload?.Invoke(c) }); return NodeStatus.Success; }
        if (t is WObj o && o) { o.OnMessage(msg, c.npc); return NodeStatus.Success; }
        Info = "destinataire absent";
        return NodeStatus.Failure;
    }
}
public sealed class WaitMsgNode : MNode
{
    readonly string msg, var; readonly float timeout; float t0;
    public WaitMsgNode(string msg, string var = null, float timeout = -1) { this.msg = msg; this.var = var; this.timeout = timeout; title = $"Attendre message « {msg} »" + (timeout > 0 ? $" ({timeout:0}s)" : ""); }
    protected override void OnEnter(MbtCtx c) { t0 = Time.time; }
    protected override NodeStatus OnTick(MbtCtx c)
    {
        var m = c.npc.TakeMsg(msg);
        if (m != null)
        {
            if (var != null)
            {
                if (m.payload is FoodOrder fo) c.bb.Set(var, VarType.FoodOrder, fo);
                c.bb.Set(var + "_from", VarType.NpcRef, m.from);
            }
            return NodeStatus.Success;
        }
        if (timeout > 0 && Time.time - t0 > timeout) { Info = "délai dépassé"; return NodeStatus.Failure; }
        return NodeStatus.Running;
    }
}

/// Sous-arbre = appel de fonction (slide 8).
public sealed class SubTreeNode : MNode
{
    readonly string name; readonly Action<MbtCtx> args;
    public SubTreeNode(string name, Action<MbtCtx> args = null) { this.name = name; this.args = args; title = "Sous-arbre : " + name; }
    protected override void OnEnter(MbtCtx c)
    {
        kids.Clear();
        args?.Invoke(c);
        kids.Add(Trees.Build(name, c.npc));
    }
    protected override NodeStatus OnTick(MbtCtx c) => kids[0].Tick(c);
}

// ---------------------------------------------------------------- décorateurs d'état requis (slides 39-52)
public class ElementDecoratorNode : MNode
{
    protected readonly El el; protected readonly Func<MbtCtx, Elem> val;
    public ElementDecoratorNode(El el, Func<MbtCtx, Elem> val, string t) { this.el = el; this.val = val; title = t; }
    public override string Kind => el == El.Stance ? "StanceDecorator" : Els.IsHand(el) ? "HandDecorator" : "ElementDecorator";
    protected override void OnEnter(MbtCtx c)
    {
        var v = val(c);
        Info = $"{Els.Fr(el)} = {v}";
        c.collector.Push(el, v, this);
    }
    protected override NodeStatus OnTick(MbtCtx c) => kids[0].Tick(c);
    protected override void OnExit(MbtCtx c) { c.collector.Pop(this); }
}
public static class Deco
{
    public static ElementDecoratorNode Stance(string soVar, string stance) =>
        new ElementDecoratorNode(El.Stance, c => new Elem(stance, soVar == null ? Els.Invalid : c.bb.Get(soVar, -1)), $"StanceDecorator ({stance}, so={soVar ?? "-"})");
    public static ElementDecoratorNode Hand(string itemVar, El hand) =>
        new ElementDecoratorNode(hand, c => { var o = c.bb.Obj(itemVar); return o ? new Elem(o.label, o.wuid) : Els.Default(hand); },
            $"HandDecorator (item={itemVar}, {(hand == El.LeftHand ? "main gauche" : "main droite")})");
    public static ElementDecoratorNode EmptyHand(El hand) =>
        new ElementDecoratorNode(hand, c => Els.Default(hand), $"HandDecorator (vide, {(hand == El.LeftHand ? "main gauche" : "main droite")})");
    public static ElementDecoratorNode Element(El e, string v, string soVar = null) =>
        new ElementDecoratorNode(e, c => new Elem(v, soVar == null ? Els.Invalid : c.bb.Get(soVar, -1)), $"ElementDecorator ({Els.Fr(e)} = {v})");
    public static ElementDecoratorNode Element(El e, Func<MbtCtx, Elem> f, string label) => new ElementDecoratorNode(e, f, label);
}

/// Nœud AnimAction : récupère l'état collecté, DÉCLENCHE la recherche d'état (slide 47),
/// exécute les actions trouvées puis joue l'animation.
public sealed class AnimActionNode : MNode
{
    readonly string action; readonly float dur; readonly Urgency urg; readonly Func<MbtCtx, bool> until;
    enum Ph { Search, Anim }
    Ph ph; float t0; int ticket; bool done, ok;
    public string lastPlan = "";
    public AnimActionNode(string action, float dur = 2f, Urgency urg = Urgency.Default, Func<MbtCtx, bool> until = null)
    { this.action = action; this.dur = dur; this.urg = urg; this.until = until; title = $"AnimAction (action = {action})"; }
    public override string Kind => "AnimAction";
    protected override void OnEnter(MbtCtx c)
    {
        ph = Ph.Search; done = false; ok = false;
        var req = c.collector.Collect();
        ticket = c.npc.RequestState(req, urg, title, r => { done = true; ok = r; });
        lastPlan = c.npc.lastSearch != null ? c.npc.lastSearch.ToString() : "";
        Info = "recherche : " + lastPlan;
    }
    protected override NodeStatus OnTick(MbtCtx c)
    {
        if (ph == Ph.Search)
        {
            if (!done) return NodeStatus.Running;
            if (!ok) { Info = "échec : " + lastPlan; return NodeStatus.Failure; }
            ph = Ph.Anim; t0 = Time.time;
            c.npc.PlayAnim(action, dur < 0 ? 9999 : dur);
            Info = "joue " + action;
        }
        if (until != null && until(c)) { c.npc.PlayAnim("", 0); return NodeStatus.Success; }
        if (dur >= 0 && Time.time - t0 >= dur) { c.npc.PlayAnim("", 0); return NodeStatus.Success; }
        return NodeStatus.Running;
    }
    protected override void OnAbort(MbtCtx c) { c.npc.CancelRequest(ticket); c.npc.PlayAnim("", 0); }
}

// ---------------------------------------------------------------- style KCD1 (slide 13) pour comparaison
/// Dans KCD (1), l'état du PNJ était inconnu hors de son MBT : In – Loop – Out (nettoyage).
/// Les transitions entre comportements étaient impossibles : il faut d'abord exécuter le "Out".
public sealed class Kcd1PlayAnimationNode : MNode
{
    readonly string anim; readonly float dur; readonly Action<Npc> onDone; float t0;
    public Kcd1PlayAnimationNode(string anim, float dur, Action<Npc> onDone = null) { this.anim = anim; this.dur = dur; this.onDone = onDone; title = $"PlayAnimation ({anim})"; }
    public override string Kind => "PlayAnimation";
    protected override void OnEnter(MbtCtx c) { t0 = Time.time; c.npc.PlayAnim(anim, dur < 0 ? 9999 : dur); }
    protected override NodeStatus OnTick(MbtCtx c)
    {
        if (dur >= 0 && Time.time - t0 >= dur) { onDone?.Invoke(c.npc); return NodeStatus.Success; }
        return NodeStatus.Running;
    }
}

/// Planification GOAP (exemple faim, slides 23-24) qui exécute chaque action GOAP par un sous-arbre MBT :
/// "GOAP et MBT fonctionnent ensemble" (slide 73).
public sealed class GoapHungerNode : MNode
{
    Goap.Plan plan; int step; MbtCtx ctx; int version;
    readonly HashSet<string> failed = new HashSet<string>();
    public GoapHungerNode() { title = "GOAP : ne plus avoir faim"; }
    public override string Kind => "GOAP";
    protected override void OnEnter(MbtCtx c) { ctx = c; failed.Clear(); Replan(c); }
    void Replan(MbtCtx c)
    {
        version = c.npc.goapVersion;
        plan = Goap.Solve(c.npc, failed);
        c.npc.goapPlan = plan;
        step = 0; kids.Clear();
        if (plan != null && plan.actions.Count > 0) { kids.Add(Trees.Build(plan.actions[0].tree, c.npc)); Info = plan.ToString(); }
        else Info = "aucun plan GOAP";
    }
    protected override NodeStatus OnTick(MbtCtx c)
    {
        if (!c.npc.goapWorld.hungry) return NodeStatus.Success;
        if (plan == null || kids.Count == 0) { c.npc.goapRetryAt = Time.time + 20f; return NodeStatus.Failure; }
        if (version != c.npc.goapVersion)
        {
            // le monde GOAP a changé (ex. le joueur a donné des ingrédients) -> replanification immédiate
            kids[0].Abort(c); c.collector.Clear();
            GameLog.Add($"{c.npc.displayName} (GOAP) : le monde a changé → replanification");
            Replan(c); return NodeStatus.Running;
        }
        var r = kids[0].Tick(c);
        if (r == NodeStatus.Running) return r;
        var a = plan.actions[0];
        if (r == NodeStatus.Success) { c.npc.goapWorld = a.eff(c.npc.goapWorld); GameLog.Add($"{c.npc.displayName} (GOAP) : {a.name} terminé"); }
        else { failed.Add(a.name); GameLog.Add($"{c.npc.displayName} (GOAP) : {a.name} a échoué → replanification"); }
        Replan(c);
        return NodeStatus.Running;
    }
}

public sealed class MbtRun
{
    public string name;
    public MNode root;
    public MbtCtx ctx;
    public NodeStatus result = NodeStatus.Running;
    public float started;
}
