using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum Role { Villager, Innkeeper, Farmer, Smith, Guard, WallGuard, Rider, Sleeper, Customer, Kcd1, Kcd2, Bandit,
    Priest, Healer, Merchant, Baker, Woodcutter, Homemaker, Child, Beggar, Waitress }

public sealed class NpcMsg { public string type; public Npc from; public object payload; public float t; }

public sealed class Memory
{
    public float lastSeen = -999, lastAggression = -999, lastGreet = -999;
    public Vector3 lastPos;
    public int aggressions, gifts, talks, insults;
    public float relation;
    public bool seenNow;
}

/// PNJ cube. Partie "corps" : visuels, postures, déplacement, exécution des plans d'état.
public partial class Npc : MonoBehaviour
{
    public static readonly List<Npc> All = new List<Npc>();

    public string displayName;
    public Role role;
    public Color color;
    public float bravery = 0.3f, friendliness = 0.6f;
    public string tag2 = "";

    // ---- état (slides 26-33) : stocké hors des MBT
    public NpcState state = new NpcState();
    public readonly List<WObj> owned = new List<WObj>();
    public WObj homeStash, bed, workSo, torch;
    public Vector3 homePos;

    public float health = 100, maxHealth = 100;
    public bool dead; float deadAt;

    // ---- besoins / GOAP
    public float hunger, hungerRate = 0.6f; // %/minute de jeu
    public int cookCost = 2, orderCost = 3;
    public GWorld goapWorld;
    public Goap.Plan goapPlan;
    public int goapVersion;

    public readonly RequiredStateCollector collector = new RequiredStateCollector();

    // ---- visuels
    Transform body, handL, handR, belt; GameObject band, helmet, mouth; Renderer bodyR;
    readonly List<GameObject> unstanceProps = new List<GameObject>();
    public UnstanceData unstanceData;
    string pose = "debout"; WObj poseSo;
    Vector3 bodyBaseL, handLBase, handRBase;

    // ---- déplacement
    List<Vector3> path; int pathIdx; public bool Arrived = true; bool running; float stopDist = 0.5f; Vector3 moveTarget; float moveStart;
    public List<Vector3> CurrentPath => path != null && !Arrived ? path.Skip(pathIdx).ToList() : null;

    // ---- parole / animation
    public string speech; float speechUntil;
    public string anim = ""; float animT0, animDur;
    readonly List<NpcMsg> inbox = new List<NpcMsg>();

    public Transform HandAnchor(El h) => h == El.LeftHand ? handL : handR;
    public Vector3 Eye => transform.position + Vector3.up * EyeH;
    float EyeH
    {
        get
        {
            bool m = avatar && ModelMode; float k = m ? ageScale : 1;
            switch (pose)
            {
                case "cheval": return m ? 2.4f : 1.9f;
                case "assis": return m ? 1.25f * k : 1.1f;
                case "allonge": return m ? 0.75f : 0.9f;
                case "accroupi": return m ? 1.0f * k : 0.6f;
                case "agenouille": return m ? 1.15f * k : 0.6f;
                default: return m ? 1.62f * k : 0.9f;
            }
        }
    }
    public float ageScale = 1;
    public bool StanceBlocksWalking => state[El.Stance].v == "assis" || state[El.Stance].v == "allonge" || state[El.Stance].v == "agenouille" || state[El.Stance].v == "appuye" || state[El.Unstance].v != "aucun" || state[El.Minigame].v != "aucun";

    public static Npc Create(string name, Role role, Color col, Vector3 pos, float yaw = 0)
    {
        var go = new GameObject("PNJ " + name);
        go.layer = Layers.Npc;
        go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0, yaw, 0);
        var n = go.AddComponent<Npc>();
        n.displayName = name; n.role = role; n.color = col; n.homePos = pos;
        n.BuildVisual();
        All.Add(n);
        return n;
    }
    void OnDestroy() { All.Remove(this); }

    void BuildVisual()
    {
        var bc = gameObject.AddComponent<BoxCollider>(); bc.size = new Vector3(0.8f, 1.0f, 0.8f); bc.center = new Vector3(0, 0.5f, 0);
        var rb = gameObject.AddComponent<Rigidbody>(); rb.isKinematic = true;
        body = new GameObject("Body").transform; body.SetParent(transform, false);
        var cube = Shape.Box(body, new Vector3(0, 0.5f, 0), new Vector3(0.75f, 0.9f, 0.75f), color, false, Layers.Npc, "cube");
        bodyR = cube.GetComponent<Renderer>();
        // yeux (indicateur de direction)
        foreach (var sx in new[] { -0.16f, 0.16f })
        {
            Shape.Box(body, new Vector3(sx, 0.72f, 0.38f), new Vector3(0.16f, 0.16f, 0.03f), Color.white, false, Layers.Npc, "oeil");
            Shape.Box(body, new Vector3(sx, 0.71f, 0.395f), new Vector3(0.07f, 0.08f, 0.02f), new Color(0.05f, 0.05f, 0.08f), false, Layers.Npc, "pupille");
        }
        mouth = Shape.Box(body, new Vector3(0, 0.52f, 0.38f), new Vector3(0.24f, 0.05f, 0.03f), new Color(0.25f, 0.08f, 0.08f), false, Layers.Npc, "bouche");
        band = Shape.Box(body, new Vector3(0, 0.3f, 0), new Vector3(0.79f, 0.32f, 0.79f), Color.Lerp(color, Color.black, 0.45f), false, Layers.Npc, "vetements");
        helmet = Shape.Box(body, new Vector3(0, 0.98f, 0), new Vector3(0.8f, 0.14f, 0.8f), new Color(0.6f, 0.62f, 0.66f), false, Layers.Npc, "casque");
        helmet.SetActive(false);
        handL = MakeHand(-0.5f); handR = MakeHand(0.5f);
        handLBase = handL.localPosition; handRBase = handR.localPosition;
        belt = new GameObject("Ceinture").transform; belt.SetParent(body, false); belt.localPosition = new Vector3(0.42f, 0.25f, -0.12f);
        bodyBaseL = Vector3.zero;
    }
    Transform MakeHand(float x)
    {
        var h = new GameObject(x < 0 ? "MainG" : "MainD").transform; h.SetParent(body, false); h.localPosition = new Vector3(x, 0.42f, 0.12f);
        Shape.Box(h, Vector3.zero, Vector3.one * 0.17f, Color.Lerp(color, Color.white, 0.35f), false, Layers.Npc, "main");
        var anchor = new GameObject("Prise").transform; anchor.SetParent(h, false); anchor.localPosition = new Vector3(0, 0, 0.12f);
        return anchor;
    }

    public void GiveOwned(WObj item)
    {
        if (!owned.Contains(item)) owned.Add(item);
        item.owner = this; item.holsterable = true;
        if (item.item == ItemKind.Torch) torch = item;
        if (!state.Holds(item.wuid)) HolsterItem(item, El.RightHand);
    }

    // ================================================================== effets physiques des actions
    public void ApplyStance(string to, WObj so)
    {
        var prev = WObj.Get(state[El.Stance].id);
        Vector3 standPos = transform.position;
        if (prev)
        {
            if (prev.user == this) prev.user = null;
            if (prev.so == SoKind.Horse || prev.so == SoKind.Cart)
            {
                prev.transform.SetParent(null, true);
                var side = transform.position + transform.right * 1.3f; side.y = Nav.HeightAt(side);
                prev.transform.position = new Vector3(prev.transform.position.x, Nav.HeightAt(prev.transform.position), prev.transform.position.z);
                standPos = side;
            }
            else standPos = prev.ApproachPos;
            if (prev.reservedBy == this && prev.so != SoKind.Horse) prev.reservedBy = null;
        }
        switch (to)
        {
            case "assis":
            case "allonge":
            case "agenouille":
            case "appuye":
                if (!so) break;
                so.user = this;
                var sp = so.SeatPos;
                transform.position = new Vector3(sp.x, so.transform.position.y, sp.z);
                transform.rotation = Quaternion.Euler(0, so.transform.eulerAngles.y + so.seatYaw, 0);
                break;
            case "cheval":
            case "charrette":
                so.user = this; so.reservedBy = this;
                transform.position = so.transform.position;
                transform.rotation = so.transform.rotation;
                so.transform.SetParent(transform, true);
                so.transform.localPosition = to == "cheval" ? Vector3.zero : new Vector3(0, 0, -0.4f);
                so.transform.localRotation = Quaternion.identity;
                break;
            default:
                if (state[El.Stance].v != "debout" && state[El.Stance].v != "accroupi") { standPos.y = Nav.HeightAt(standPos); transform.position = standPos; }
                break;
        }
        pose = to; poseSo = so;
    }

    public void TakeInHand(WObj o, El h)
    {
        if (!o) return;
        if (o.holder is PlayerCtl p) p.ForceRelease(o);
        o.AttachTo(HandAnchor(h), this);
        if (o.item == ItemKind.Torch && o.lightSrc) o.lightSrc.enabled = true;
    }
    public void PlaceHome(WObj o, El h)
    {
        if (o.hasHome) o.PutHome(); else o.PlaceAt(transform.position + transform.forward * 0.6f + Vector3.up * 0.05f, transform.rotation);
        if (o.item == ItemKind.Torch && o.lightSrc) o.lightSrc.enabled = false;
    }
    public void SetAside(WObj o, El h)
    {
        var p = transform.position + transform.forward * 0.7f + transform.right * (h == El.LeftHand ? -0.3f : 0.3f);
        p.y = Nav.HeightAt(p) + 0.06f;
        o.PlaceAt(p, Quaternion.Euler(0, UnityEngine.Random.Range(0, 360), 0));
    }
    public void HolsterItem(WObj o, El h)
    {
        o.Holster(belt, this);
        int i = owned.IndexOf(o);
        o.transform.localPosition = new Vector3(0, 0, -0.12f * Mathf.Max(0, i));
        if (o.item == ItemKind.Torch && o.lightSrc) o.lightSrc.enabled = false;
    }
    public void StashItem(WObj o, El h, WObj stash) { o.Stash(stash); o.owner = null; o.holsterable = false; }
    public void SetEquipment(string v)
    {
        band.SetActive(v != "sous-vetements");
        band.GetComponent<Renderer>().sharedMaterial = Mats.Get(v == "armure" ? new Color(0.55f, 0.57f, 0.62f) : Color.Lerp(color, Color.black, 0.45f));
        helmet.SetActive(v == "armure");
    }
    WObj minigameSo;
    public void SetMinigame(string g, WObj b)
    {
        if (minigameSo && minigameSo.user == this) minigameSo.user = null;
        minigameSo = g == "aucun" ? null : b;
        if (b && g != "aucun") { b.user = this; transform.rotation = Quaternion.LookRotation(b.transform.forward); }
    }
    public void ReturnHorse(WObj horse)
    {
        horse.transform.SetParent(null, true);
        horse.transform.SetPositionAndRotation(horse.homePos, horse.homeRot);
        horse.reservedBy = null; horse.user = null;
    }
    /// KCD (1) : la posture "assis" n'existe que dans l'arbre — l'élément Posture reste "debout" (état inconnu hors du MBT).
    public void Kcd1Sit(bool sit, WObj bench)
    {
        kcd1Sitting = sit;
        if (sit && bench) { bench.user = this; var sp = bench.SeatPos; transform.position = new Vector3(sp.x, bench.transform.position.y, sp.z); transform.rotation = Quaternion.Euler(0, bench.transform.eulerAngles.y + bench.seatYaw, 0); pose = "assis"; kcd1Bench = bench; }
        else { if (kcd1Bench) { if (kcd1Bench.user == this) kcd1Bench.user = null; var a = kcd1Bench.ApproachPos; a.y = Nav.HeightAt(a); transform.position = a; } pose = "debout"; kcd1Bench = null; }
    }
    WObj kcd1Bench;
    public string combatMode = "aucun";
    public void SetCombatMode(string m) { combatMode = m; combatState = m == "aucun" ? "-" : "Sélection d'arme"; }

    public void ApplyUnstance(UnstanceData u, WObj so, bool enter)
    {
        foreach (var p in unstanceProps) if (p) Destroy(p);
        unstanceProps.Clear();
        if (enter)
        {
            unstanceData = u;
            if (u.Stance == "debout") { so.user = this; var a = so.ApproachPos; transform.position = new Vector3(a.x, Nav.HeightAt(a), a.z); transform.rotation = Quaternion.LookRotation(Flat(so.transform.position - transform.position)); }
            if (u.LeftItem != ItemKind.None) unstanceProps.Add(WorldBuilder.PropVisual(u.LeftItem, handL));
            if (u.RightItem != ItemKind.None) unstanceProps.Add(WorldBuilder.PropVisual(u.RightItem, handR));
        }
        else
        {
            if (u.Stance == "debout" && so.user == this) so.user = null;
            unstanceData = null;
        }
    }
    public static Vector3 Flat(Vector3 v) { v.y = 0; return v.sqrMagnitude < 1e-4f ? Vector3.forward : v.normalized; }

    readonly List<WObj> reservations = new List<WObj>();
    public void Reserve(WObj o)
    {
        if (o.so != SoKind.Horse && o.so != SoKind.Cart)
        {
            foreach (var r in reservations) if (r && r.reservedBy == this && r != o && r.user != this) r.reservedBy = null;
            reservations.Clear();
        }
        o.reservedBy = this; reservations.Add(o);
    }

    // ================================================================== déplacement
    public void MoveTo(Vector3 p, bool run = false, float stop = 0.5f)
    {
        running = run; stopDist = stop; moveTarget = p; moveStart = Time.time;
        if (Vector3.Distance(Flat2(transform.position), Flat2(p)) <= stop) { Arrived = true; path = null; return; }
        path = Nav.FindPath(transform.position, p); pathIdx = 0; Arrived = false;
    }
    public void StopMoving() { Arrived = true; path = null; }
    static Vector3 Flat2(Vector3 v) => new Vector3(v.x, 0, v.z);
    float Speed()
    {
        var st = state[El.Stance].v;
        if (st == "cheval") return 6.5f;
        if (st == "charrette") return 3.5f;
        if (st == "accroupi") return 1.3f;
        float s = running ? 4.6f : 2.3f;
        if (health < 30) s *= 0.7f;
        s *= LifeSpeedFactor;
        return s;
    }
    void UpdateMove()
    {
        if (Arrived || path == null) return;
        if (StanceBlocksWalking) { StopMoving(); return; }
        if (pathIdx >= path.Count) { Arrived = true; return; }
        var tgt = path[pathIdx];
        var d = Flat2(tgt) - Flat2(transform.position);
        float step = Speed() * Time.deltaTime;
        if (d.magnitude <= step + 0.05f)
        {
            transform.position = new Vector3(tgt.x, transform.position.y, tgt.z);
            pathIdx++;
            if (pathIdx >= path.Count || Vector3.Distance(Flat2(transform.position), Flat2(moveTarget)) <= stopDist) { Arrived = true; path = null; }
        }
        else
        {
            transform.position += d.normalized * step;
            var look = Quaternion.LookRotation(d.normalized);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, look, 540 * Time.deltaTime);
        }
        var p = transform.position; p.y = Mathf.Lerp(p.y, Nav.HeightAt(p), 12 * Time.deltaTime); transform.position = p;
        if (Time.time - moveStart > 45f && !Arrived)
        {
            // coincé : on téléporte (filet de sécurité)
            var t = moveTarget; t.y = Nav.HeightAt(t); transform.position = t; Arrived = true; path = null;
            GameLog.Add($"{displayName} était bloqué → téléporté");
        }
    }
    public void FaceTowards(Vector3 p)
    {
        if (StanceBlocksWalking && pose != "debout") return;
        var d = Flat(p - transform.position);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), 360 * Time.deltaTime);
    }

    // ================================================================== parole / messages
    public void Say(string s, float dur = 3.5f) { speech = s; speechUntil = Time.time + dur; }
    public string Speech => Time.time < speechUntil ? speech : null;
    public void Receive(NpcMsg m) { m.t = Time.time; inbox.Add(m); OnMessage(m); }
    public NpcMsg TakeMsg(string type)
    {
        var m = inbox.FirstOrDefault(x => x.type == type);
        if (m != null) inbox.Remove(m);
        return m;
    }
    public IEnumerable<NpcMsg> Inbox => inbox;

    public void PlayAnim(string a, float dur) { anim = a ?? ""; animT0 = Time.time; animDur = dur; }

    // ================================================================== exécution des requêtes d'état
    public StateSearch.Result lastSearch;
    public RequiredState lastRequired;
    public string lastReason = "";
    public Urgency lastUrgency;
    public List<GAction> plan = new List<GAction>();
    public int planIdx;
    public string execStatus = "inactif";
    public int replans;
    int ticketCounter, activeTicket; Action<bool> activeCb; Coroutine co; RequiredState baseReq;
    bool torchWanted;
    public readonly List<string> searchHistory = new List<string>();

    public int RequestState(RequiredState req, Urgency u, string reason, Action<bool> cb)
    {
        if (co != null) { StopCoroutine(co); co = null; var old = activeCb; activeCb = null; old?.Invoke(false); StopMoving(); }
        int t = ++ticketCounter;
        activeTicket = t; activeCb = cb; baseReq = req; lastReason = reason; lastUrgency = u;
        co = StartCoroutine(Exec(t));
        return t;
    }
    public void CancelRequest(int t)
    {
        if (t != activeTicket) return;
        if (co != null) StopCoroutine(co);
        co = null; activeCb = null; activeTicket = 0; StopMoving();
        execStatus = "annulé"; plan = new List<GAction>();
    }
    public bool Busy => co != null;

    RequiredState Augment(RequiredState r, Urgency u)
    {
        var q = r.Clone();
        if (u == Urgency.Default || u == Urgency.Slow)
        {
            // obligations : remettre en place les objets mis de côté (slide 33/38), ranger les objets confisqués, sortir du combat
            if (!q.Has(El.ItemSetAside)) q[El.ItemSetAside] = Els.Default(El.ItemSetAside);
            if (!q.Has(El.ItemsToReturn)) q[El.ItemsToReturn] = Els.Default(El.ItemsToReturn);
            if (!q.Has(El.Combat)) q[El.Combat] = Els.Default(El.Combat);
        }
        if (!q.Has(El.HorseUsage) && q.Has(El.Stance) && q.req[El.Stance].v == "allonge") q[El.HorseUsage] = Els.Default(El.HorseUsage);
        // Question ouverte (slide 72) : torches tirées automatiquement dehors la nuit
        torchWanted = TorchWanted(q);
        if (torch && !q.Has(El.LeftHand) && u != Urgency.Instant && !dead)
        {
            if (torchWanted) q[El.LeftHand] = new Elem(torch.label, torch.wuid);
            else if (state[El.LeftHand].id == torch.wuid) q[El.LeftHand] = Els.Default(El.LeftHand);
        }
        return q;
    }
    public bool TorchWanted(RequiredState q) => torch && DayNight.IsNight && IsOutside && !(q != null && q.Has(El.Stance) && q.req[El.Stance].v == "allonge") && state[El.Stance].v != "allonge";
    public bool IsOutside => !WorldBuilder.IsInterior(transform.position);

    static float Mult(Urgency u) => u == Urgency.Slow ? 1.5f : u == Urgency.Fast ? 0.6f : u == Urgency.Instant ? 0 : 1;
    public GAction CurAction => co != null && plan != null && planIdx < plan.Count ? plan[planIdx] : null;

    IEnumerator Exec(int ticket)
    {
        int attempts = 0;
        while (true)
        {
            var req = Augment(baseReq, lastUrgency);
            lastRequired = req;
            var res = StateSearch.Search(this, state, req, lastUrgency);
            lastSearch = res; plan = res.plan; planIdx = 0;
            searchHistory.Add($"[{DayNight.Clock}] {lastReason} ({lastUrgency}) : {res}");
            if (searchHistory.Count > 12) searchHistory.RemoveAt(0);
            if (!res.ok) { execStatus = "échec : " + res.error; Finish(ticket, false); yield break; }
            if (res.immediate) { execStatus = "état déjà atteint"; Finish(ticket, true); yield break; }
            bool torchAtPlan = torchWanted;
            bool needReplan = false;
            for (planIdx = 0; planIdx < plan.Count; planIdx++)
            {
                var a = plan[planIdx];
                if (!a.pre(state)) { needReplan = true; execStatus = "préconditions changées → replanification"; break; }
                Vector3? dest = a.walkPos ?? (a.target ? a.target.ApproachPos : (Vector3?)null);
                if (dest.HasValue)
                {
                    if (lastUrgency == Urgency.Instant) { var d = dest.Value; d.y = Nav.HeightAt(d); transform.position = d; }
                    else if (!StanceBlocksWalking)
                    {
                        execStatus = "marche vers " + (a.target ? a.target.label : "la place d'origine");
                        MoveTo(dest.Value, lastUrgency == Urgency.Fast, 0.45f);
                        while (!Arrived) { if (dead) yield break; yield return null; }
                        if (a.target) FaceTowards(a.target.transform.position);
                    }
                }
                if (!a.pre(state)) { needReplan = true; break; }
                float dur = a.duration * Mult(lastUrgency);
                execStatus = $"{a.name} [{a.fragment}]";
                if (dur > 0) { PlayAnim(a.fragment, dur); yield return new WaitForSeconds(dur); }
                if (dead) yield break;
                try { a.world(this); } catch (Exception e) { Debug.LogException(e); }
                state = a.Apply(state);
                // la condition de la torche a changé pendant l'exécution (slide 72)
                if (torch && TorchWanted(lastRequired) != torchAtPlan) { needReplan = true; execStatus = "condition de torche changée → replanification"; planIdx++; break; }
            }
            PlayAnim("", 0);
            if (!needReplan) { execStatus = "terminé"; Finish(ticket, true); yield break; }
            replans++;
            if (++attempts > 4) { execStatus = "abandon après replanifications"; Finish(ticket, false); yield break; }
            yield return null;
        }
    }
    void Finish(int ticket, bool ok)
    {
        co = null;
        if (ticket != activeTicket) return;
        var cb = activeCb; activeCb = null;
        cb?.Invoke(ok);
    }

    // ================================================================== événements d'état (hors planificateur)
    /// Transfert direct d'objet (don, service, confiscation) : événement qui modifie l'état.
    public bool ReceiveItemInHand(WObj o, El preferred, bool confiscated = false)
    {
        El h = preferred;
        if (state[h].v != "vide") h = h == El.LeftHand ? El.RightHand : El.LeftHand;
        if (state[h].v != "vide")
        {
            if (torch && state[El.LeftHand].id == torch.wuid) { HolsterItem(torch, El.LeftHand); state[El.LeftHand] = Els.Default(El.LeftHand); h = El.LeftHand; }
            else return false;
        }
        TakeInHand(o, h);
        state[h] = new Elem(o.label, o.wuid);
        if (confiscated) state[El.ItemsToReturn] = new Elem("objet", o.wuid);
        return true;
    }
    public void ReleaseFromHand(WObj o)
    {
        foreach (var h in new[] { El.LeftHand, El.RightHand }) if (state[h].id == o.wuid) state[h] = Els.Default(h);
    }

    // ================================================================== animation procédurale & pose
    void UpdatePose()
    {
        if (avatar && ModelMode) { UpdateAvatar(); return; }
        Vector3 lp = Vector3.zero; Quaternion lr = Quaternion.identity; Vector3 ls = Vector3.one;
        switch (pose)
        {
            case "assis": lp = new Vector3(0, 0.28f, 0); ls = new Vector3(1, 0.88f, 1); break;
            case "allonge": lp = new Vector3(0, 0.62f, -0.1f); lr = Quaternion.Euler(-90, 0, 0); break;
            case "cheval": lp = new Vector3(0, 1.05f, 0); break;
            case "charrette": lp = new Vector3(0, 0.55f, 0.35f); break;
            case "accroupi": ls = new Vector3(1.05f, 0.62f, 1.05f); break;
            case "agenouille": ls = new Vector3(1.05f, 0.7f, 1.05f); lp = new Vector3(0, 0, 0.1f); break;
            case "appuye": lr = Quaternion.Euler(-8, 0, 0); break;
        }
        if (dead) { lp = new Vector3(0, 0.38f, 0); lr = Quaternion.Euler(0, 0, 90); }
        float t = Time.time - animT0;
        bool playing = !string.IsNullOrEmpty(anim) && t < animDur;
        Vector3 hl = handLBase, hr = handRBase;
        string a = playing ? anim : (unstanceData != null ? unstanceData.Loop : "");
        if (state[El.Combat].v != "aucun" && !playing) a = combatAnim;
        if (state[El.Minigame].v != "aucun" && !playing) a = state[El.Minigame].v == "arc" ? "BowLoop" : "RockLoop";
        if (!string.IsNullOrEmpty(a))
        {
            float s = Mathf.Sin(Time.time * 8f);
            if (a.Contains("Eat") || a.Contains("Drink")) { hr = handRBase + new Vector3(-0.3f, 0.25f, 0.25f) * Mathf.Abs(Mathf.Sin(Time.time * 3)); }
            else if (a.Contains("Pluck") || a.Contains("Schumacher") || a.Contains("Forg") || a.Contains("Cook") || a.Contains("Tap") || a.Contains("Pull") || a.Contains("Wipe") || a.Contains("Haggle"))
            { hr = handRBase + new Vector3(-0.1f, 0.15f + 0.12f * s, 0.15f); hl = handLBase + new Vector3(0.1f, 0.1f, 0.15f); }
            else if (a.Contains("Sleep") || a.Contains("SleepOnTable")) { ls *= 1 + 0.03f * Mathf.Sin(Time.time * 1.5f); }
            else if (a.Contains("Pick") || a.Contains("Place") || a.Contains("Drop") || a.Contains("Store")) { lr *= Quaternion.Euler(35 * Mathf.Sin(Mathf.Clamp01(t / Mathf.Max(0.01f, animDur)) * Mathf.PI), 0, 0); hr += new Vector3(0, -0.15f, 0.2f); hl += new Vector3(0, -0.15f, 0.2f); }
            else if (a.Contains("Draw") || a.Contains("Holster") || a.Contains("Swap")) { hr = handRBase + new Vector3(0, 0.25f, 0.1f); }
            else if (a.Contains("Dress") || a.Contains("Armor")) { lr *= Quaternion.Euler(0, Time.time * 360 % 360, 0); }
            else if (a.Contains("Attack")) { hr = handRBase + new Vector3(-0.15f, 0.2f * s, 0.35f); }
            else if (a.Contains("Block")) { hr = handRBase + new Vector3(-0.3f, 0.35f, 0.25f); hl = handLBase + new Vector3(0.3f, 0.35f, 0.25f); }
            else if (a.Contains("Bow") || a.Contains("Shoot")) { hr = handRBase + new Vector3(-0.2f, 0.25f, 0.35f); hl = handLBase + new Vector3(0.2f, 0.25f, 0.45f); }
            else if (a.Contains("Rock")) { hr = handRBase + new Vector3(0, 0.45f * Mathf.Abs(s), 0.1f); }
            else if (a.Contains("Panic") || a.Contains("Wave")) { hr = handRBase + new Vector3(0, 0.4f + 0.1f * s, 0); hl = handLBase + new Vector3(0, 0.4f - 0.1f * s, 0); }
            else if (a.Contains("Hit")) { lr *= Quaternion.Euler(-20 * Mathf.Sin(t * 12), 0, 0); }
            else if (a.Contains("SitDown") || a.Contains("StandUp") || a.Contains("LieDown") || a.Contains("Mount") || a.Contains("Board") || a.Contains("Jump")) { ls = Vector3.Lerp(ls, new Vector3(1.1f, 0.8f, 1.1f), Mathf.Sin(Mathf.Clamp01(t / Mathf.Max(0.01f, animDur)) * Mathf.PI)); }
            else if (a.Contains("Shitty")) { lr *= Quaternion.Euler(12, 0, 6); }
            else if (a.Contains("Talk")) { lp += new Vector3(0, 0.03f * Mathf.Abs(s), 0); }
            else if (a == "Sit" || a == "Sitting") { }
            else lp += new Vector3(0, 0.02f * Mathf.Abs(s), 0);
        }
        if (!Arrived && path != null && pose == "debout") lp += new Vector3(0, 0.06f * Mathf.Abs(Mathf.Sin(Time.time * (running ? 14 : 9))), 0);
        body.localPosition = Vector3.Lerp(body.localPosition, lp, 14 * Time.deltaTime);
        body.localRotation = Quaternion.Slerp(body.localRotation, lr, 12 * Time.deltaTime);
        body.localScale = Vector3.Lerp(body.localScale, ls, 12 * Time.deltaTime);
        handL.parent.localPosition = Vector3.Lerp(handL.parent.localPosition, hl, 14 * Time.deltaTime);
        handR.parent.localPosition = Vector3.Lerp(handR.parent.localPosition, hr, 14 * Time.deltaTime);
        // humeur sur la bouche
        float mood = Mood;
        mouth.transform.localScale = new Vector3(0.24f, mood < -0.3f ? 0.12f : 0.05f, 0.03f);
        mouth.transform.localRotation = Quaternion.Euler(0, 0, mood > 0.4f ? 0 : 0);
    }
    public float Mood => Mathf.Clamp((PlayerMem.relation / 100f) - (hunger > 80 ? 0.4f : 0) - (threat != null ? 0.6f : 0), -1, 1);

    void Update()
    {
        if (dead)
        {
            UpdatePose();
            if (Time.time - deadAt > 75f || (DayNight.Hour > 6 && DayNight.Hour < 7 && Time.time - deadAt > 10)) Respawn();
            return;
        }
        UpdateMove();
        UpdatePose();
        UpdateBrain();
    }
}
