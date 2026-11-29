using System.Collections.Generic;
using UnityEngine;

/// Animaux (Quaternius CC0 : vache, cochon, mouton, chevaux, âne, chien ; poules en cubes) :
/// errance dans l'enclos, broutage, fuite devant le joueur qui court ou brandit une arme, chien qui suit son maître.
public class Animal : MonoBehaviour
{
    public static readonly List<Animal> All = new List<Animal>();
    public string species, label;
    public Bounds pen;
    public Npc master;          // chien
    public bool mount;          // cheval (smart object) : animé selon sa vitesse, pas d'IA
    public float milk = 1;      // vache : lait disponible
    Animator anim; string cur = "";
    Vector3 target; float nextMove, speed = 0.8f, fleeUntil; Vector3 lastPos;
    bool hasWalk, hasRun, hasEat;
    public float health = 40; public bool dead;

    public static Animal Create(string species, string label, string model, Vector3 pos, Bounds pen, Vector3 box, Color col, float yaw = 0)
    {
        var go = new GameObject(label); go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0, yaw, 0);
        go.layer = Layers.Item;
        var a = go.AddComponent<Animal>(); a.species = species; a.label = label; a.pen = pen;
        var bc = go.AddComponent<BoxCollider>(); bc.size = box; bc.center = new Vector3(0, box.y / 2, 0); bc.isTrigger = true;
        a.Visual(model, box, col);
        All.Add(a);
        return a;
    }
    public void Visual(string model, Vector3 box, Color col)
    {
        // cube de secours (et poules)
        var cube = Shape.Box(transform, new Vector3(0, box.y * 0.55f, 0), new Vector3(box.x, box.y * 0.6f, box.z * 0.8f), col, false, Layers.Item, "corps");
        Shape.Box(transform, new Vector3(0, box.y * 0.85f, box.z * 0.45f), new Vector3(box.x * 0.6f, box.y * 0.35f, box.z * 0.3f), col * 0.9f, false, Layers.Item, "tête");
        if (species == "poule") Shape.Box(transform, new Vector3(0, box.y * 1.05f, box.z * 0.5f), new Vector3(0.05f, 0.08f, 0.08f), Color.red, false, Layers.Item, "crête");
        if (string.IsNullOrEmpty(model) || !Q.UseModels) return;
        var m = Q.Fit("Animals/" + model, transform, new Vector3(0, box.y / 2, 0), box, true, true);
        if (!m) return;
        Q.HideCubes(transform);
        anim = m.GetComponentInChildren<Animator>();
        if (!anim) { var mm = m.transform.GetChild(0).gameObject; anim = mm.AddComponent<Animator>(); }
        anim.runtimeAnimatorController = Resources.Load<RuntimeAnimatorController>("Q/Ctrl/" + model);
        anim.applyRootMotion = false;
        hasWalk = model != "Pig" && model != "Sheep"; hasRun = hasWalk; hasEat = model != "Cow" && hasWalk;
    }
    void OnDestroy() { All.Remove(this); }

    void Play(string s) { if (!anim || cur == s) return; cur = s; anim.CrossFadeInFixedTime(s, 0.25f); }

    void Update()
    {
        if (dead) return;
        if (mount)
        {
            float v = (transform.position - lastPos).magnitude / Mathf.Max(Time.deltaTime, 1e-4f); lastPos = transform.position;
            Play(v > 3.2f ? "Gallop" : v > 0.3f ? "Walk" : "Idle");
            return;
        }
        var p = PlayerCtl.I;
        // fuite : joueur qui court, accroupi tout près ou arme en main
        if (p && p.alive && Vector3.Distance(p.transform.position, transform.position) < (p.HoldingWeapon || p.running ? 4.5f : 1.6f) && species != "chien")
        {
            if (Time.time > fleeUntil) { if (species == "poule") Cluck("Cot cot CODEC !"); else if (species == "vache") Cluck("Meuuuh !"); else if (species == "cochon") Cluck("Groink !"); else if (species == "mouton") Cluck("Bêêê !"); }
            fleeUntil = Time.time + 3;
            var away = transform.position - p.transform.position; away.y = 0;
            target = ClampPen(transform.position + away.normalized * 5);
        }
        else if (master && !master.dead)
        {
            if (Vector3.Distance(master.transform.position, transform.position) > 3) target = master.transform.position - master.transform.forward * 1.2f + master.transform.right * 0.8f;
            if (Random.value < 0.0015f && master.seesPlayer) Cluck("Ouaf ! Ouaf !");
        }
        else if (Time.time > nextMove)
        {
            nextMove = Time.time + Random.Range(4f, 12f);
            if (Random.value < 0.55f) target = transform.position;
            else target = ClampPen(new Vector3(Random.Range(pen.min.x, pen.max.x), 0, Random.Range(pen.min.z, pen.max.z)));
        }
        var d = target - transform.position; d.y = 0;
        bool fleeing = Time.time < fleeUntil;
        float sp = fleeing ? (species == "poule" ? 2.8f : 3.5f) : master && d.magnitude > 6 ? 3.5f : speed;
        if (d.magnitude > 0.3f)
        {
            var step = d.normalized * Mathf.Min(d.magnitude, sp * Time.deltaTime);
            var np = transform.position + step;
            if (Nav.Ready && Nav.ToCell(np, out var x, out var z) && Nav.Walkable(x, z)) { np.y = Nav.HeightAt(np); transform.position = np; }
            else { target = transform.position; }
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d.normalized), Time.deltaTime * 4);
            Play(hasRun && sp > 2 ? (cur == "Run" || anim && HasState("Run") ? "Run" : "Gallop") : hasWalk ? "Walk" : "Idle");
            if (species == "poule") transform.GetChild(0).localPosition = new Vector3(0, 0.12f + Mathf.Abs(Mathf.Sin(Time.time * 14)) * 0.04f, 0);
        }
        else Play(hasEat && (Time.time % 20) < 9 ? "Eating" : "Idle");
    }
    bool HasState(string s) => anim && anim.HasState(0, Animator.StringToHash(s));
    Vector3 ClampPen(Vector3 v) => pen.size == Vector3.zero ? v : new Vector3(Mathf.Clamp(v.x, pen.min.x, pen.max.x), 0, Mathf.Clamp(v.z, pen.min.z, pen.max.z));
    float nextCluck;
    void Cluck(string s) { if (Time.time < nextCluck) return; nextCluck = Time.time + 4; Hud.Float(transform.position + Vector3.up * 1.4f, s); }
}
