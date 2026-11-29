using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Contrôleur FPS : marcher, courir, sauter, s'accroupir, regarder, parler, ramasser, porter, lancer, lâcher, donner, attaquer.
public class PlayerCtl : MonoBehaviour
{
    public static PlayerCtl I;
    public static float lastCrime = -999;
    public static readonly HashSet<Npc> crimeWitnessedBy = new HashSet<Npc>();
    public static bool MenuOpen;
    public static bool CamOverride; // test automatique : caméra libre

    CharacterController cc;
    public Transform cam; Transform holdAnchor;
    public float yaw, pitch;
    Vector3 vel;
    public bool crouching, running, alive = true;
    public float health = 100;
    public int money = 12;          // sous
    public int wanted;              // amende due (crimes vus par des témoins)
    public string outfit = "paysan";
    float nextTrespass;
    public readonly WObj[] slots = new WObj[6];
    public int sel;
    public float lastSwing = -9;
    float deadAt; public Vector3 spawn;
    public string prompt = "";
    public string bubble; float bubbleUntil;
    float eye = 1.6f;
    float swingAnim;

    // dialogue
    public Npc dialogNpc;
    public string dialogText = "";
    public List<Npc.Opt> options = new List<Npc.Opt>();
    public string freeText = "";

    public Vector3 EyePos => cam.position;
    public WObj Selected => slots[sel];
    public bool HoldingWeapon => Selected && Selected.cat == ItemCat.Weapon;
    public bool HoldsLight => Selected && Selected.item == ItemKind.Torch;
    public static bool InputLocked => MenuOpen || (I && I.dialogNpc);

    public static PlayerCtl Create(Vector3 pos, float yaw)
    {
        var go = new GameObject("Joueur"); go.layer = Layers.Player;
        go.transform.position = pos;
        var p = go.AddComponent<PlayerCtl>();
        p.cc = go.AddComponent<CharacterController>();
        p.cc.height = 1.8f; p.cc.radius = 0.32f; p.cc.center = new Vector3(0, 0.9f, 0); p.cc.stepOffset = 0.4f; p.cc.slopeLimit = 50;
        p.cam = Camera.main.transform;
        p.cam.SetParent(go.transform, false); p.cam.localPosition = new Vector3(0, 1.6f, 0); p.cam.localRotation = Quaternion.identity;
        p.holdAnchor = new GameObject("Prise").transform; p.holdAnchor.SetParent(p.cam, false); p.holdAnchor.localPosition = new Vector3(0.38f, -0.32f, 0.62f);
        p.yaw = yaw; p.spawn = pos;
        I = p;
        return p;
    }

    public void Teleport(Vector3 p) { cc.enabled = false; transform.position = p; cc.enabled = true; vel = Vector3.zero; }
    public void LookAt(Vector3 target)
    {
        var d = target - EyePos;
        yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        pitch = -Mathf.Asin(Mathf.Clamp(d.normalized.y, -1, 1)) * Mathf.Rad2Deg;
        ApplyLook();
    }
    void ApplyLook() { transform.rotation = Quaternion.Euler(0, yaw, 0); if (!CamOverride) cam.localRotation = Quaternion.Euler(pitch, 0, 0); }

    void Update()
    {
        if (!alive)
        {
            if (Time.time - deadAt > 4) Respawn();
            return;
        }
        Cursor.lockState = InputLocked || Smoke.Active ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = InputLocked;
        if (dialogNpc)
        {
            if (!dialogNpc || dialogNpc.dead || Vector3.Distance(dialogNpc.transform.position, transform.position) > 6) CloseDialog();
            else if (Input.GetKeyDown(KeyCode.Escape)) CloseDialog();
            else for (int i = 0; i < options.Count && i < 9; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i)) Choose(options[i].id);
        }
        if (!InputLocked && !Smoke.Active)
        {
            yaw += Input.GetAxis("Mouse X") * 2.2f;
            pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * 2.2f, -85, 85);
        }
        ApplyLook();
        Move();
        UpdateHeld();
        if (InputLocked) { prompt = ""; return; }
        Interact();
        if (Smoke.Active) return;
        for (int i = 0; i < 6; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i)) Select(i);
        float wh = Input.GetAxis("Mouse ScrollWheel");
        if (wh > 0.01f) Select((sel + 5) % 6); else if (wh < -0.01f) Select((sel + 1) % 6);
        if (Input.GetMouseButtonDown(0)) Attack();
        if (Input.GetMouseButtonDown(1)) Throw();
        if (Input.GetKeyDown(KeyCode.G)) DropSelected();
        if (Input.GetKeyDown(KeyCode.H)) Shout();
        if (Input.GetKeyDown(KeyCode.J)) { outfit = outfit == "paysan" ? "noble" : "paysan"; Bubble(outfit == "noble" ? "(habits de noble)" : "(habits de paysan)"); }
    }

    public float inputX, inputZ; public bool inputRun, inputJump, inputCrouch; // utilisable par le test automatique
    void Move()
    {
        float x = inputX, z = inputZ; bool run = inputRun, jump = inputJump, crouch = inputCrouch;
        if (!InputLocked && !Smoke.Active)
        {
            x = Input.GetAxisRaw("Horizontal"); z = Input.GetAxisRaw("Vertical");
            run = Input.GetKey(KeyCode.LeftShift); jump = Input.GetKeyDown(KeyCode.Space);
            crouch = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C);
        }
        inputJump = false;
        crouching = crouch;
        running = run && !crouch;
        eye = Mathf.Lerp(eye, crouching ? 1.0f : 1.6f, 12 * Time.deltaTime);
        if (!CamOverride) cam.localPosition = new Vector3(0, eye, 0);
        cc.height = crouching ? 1.2f : 1.8f; cc.center = new Vector3(0, cc.height / 2, 0);
        float speed = crouching ? 1.8f : running ? 7f : 4.2f;
        var wish = (transform.right * x + transform.forward * z);
        if (wish.sqrMagnitude > 1) wish.Normalize();
        var hv = wish * speed;
        if (cc.isGrounded) { vel.y = -1f; if (jump && !crouching) vel.y = 5.2f; }
        vel.y += Physics.gravity.y * Time.deltaTime;
        cc.Move(new Vector3(hv.x, vel.y, hv.z) * Time.deltaTime);
        if (running && hv.sqrMagnitude > 1 && Time.frameCount % 30 == 0) Noise.Emit(transform.position, 6, this, "pas");
        if (transform.position.y < -20) Teleport(spawn);
    }

    void UpdateHeld()
    {
        for (int i = 0; i < 6; i++)
        {
            var o = slots[i]; if (!o) continue;
            bool show = i == sel;
            if (o.gameObject.activeSelf != show) o.gameObject.SetActive(show);
        }
        swingAnim = Mathf.MoveTowards(swingAnim, 0, Time.deltaTime * 4);
        holdAnchor.localRotation = Quaternion.Euler(-70 * Mathf.Sin(swingAnim * Mathf.PI), 0, 0);
        var s = Selected;
        if (s && s.lightSrc) s.lightSrc.enabled = s.item == ItemKind.Torch;
    }

    public void Select(int i) { sel = i; }

    // ------------------------------------------------------------------ interaction
    public RaycastHit? LookHit(float dist)
    {
        var hits = Physics.RaycastAll(cam.position, cam.forward, dist, ~(1 << Layers.Player), QueryTriggerInteraction.Ignore);
        if (hits.Length == 0) return null;
        var h = hits.OrderBy(x => x.distance).First();
        return h;
    }
    public Npc LookNpc(float dist = 3.2f) { var h = LookHit(dist); return h.HasValue ? h.Value.collider.GetComponentInParent<Npc>() : null; }
    public WObj LookObj(float dist = 3.2f) { var h = LookHit(dist); return h.HasValue ? h.Value.collider.GetComponentInParent<WObj>() : null; }

    void Interact()
    {
        prompt = "";
        var n = LookNpc();
        if (n && !n.dead)
        {
            prompt = $"[E] Parler à {n.displayName}" + (Selected ? $"   [F] Donner {Selected.label}" : "") + "   [Clic G] Frapper";
            if (!Smoke.Active)
            {
                if (Input.GetKeyDown(KeyCode.E)) OpenDialog(n);
                if (Input.GetKeyDown(KeyCode.F) && Selected) n.Say(n.ReceiveGift(this), 5);
            }
            return;
        }
        var o = LookObj();
        if (o && o.IsItem && !(o.holder is Npc))
        {
            prompt = $"[E] Ramasser {o.label}";
            if (!Smoke.Active && Input.GetKeyDown(KeyCode.E)) Pickup(o);
            return;
        }
        if (o && (o.so == SoKind.Stash || o.so == SoKind.GuardStash))
        {
            var inside = WObj.AllObjs.Where(i => i.IsItem && ReferenceEquals(i.holder, o)).ToList();
            prompt = inside.Count > 0 ? $"[E] Prendre {inside[0].label} dans {o.label}" : $"{o.label} (vide)";
            if (!Smoke.Active && inside.Count > 0 && Input.GetKeyDown(KeyCode.E)) Pickup(inside[0]);
        }
    }

    public bool Pickup(WObj o)
    {
        if (!o || !o.IsItem || o.holder is Npc) return false;
        int slot = slots[sel] == null ? sel : System.Array.FindIndex(slots, s => s == null);
        if (slot < 0) { Bubble("Inventaire plein !"); return false; }
        if (o.holder is WObj stash)
        {
            if (stash.so == SoKind.GuardStash)
            {
                var witnesses = Npc.All.Where(n => !n.dead && (n.role == Role.Guard || n.role == Role.WallGuard) && n.seesPlayer).ToList();
                foreach (var w in witnesses) { crimeWitnessedBy.Add(w); w.Say("Voleur ! Repose ça !"); }
                if (witnesses.Count > 0) lastCrime = Time.time;
            }
        }
        // v2 : vol à l'étal ou dans une maison (si quelqu'un le voit)
        if (Life.Enabled && (o.shop || (o.family != null && !(o.holder is WObj ws && ws.so == SoKind.GuardStash))))
        {
            var victim = o.shop ? o.shop : o.family.Alive.FirstOrDefault();
            var wit = Npc.All.Where(n => n && !n.dead && n.role != Role.Bandit && n.seesPlayer && Vector3.Distance(n.transform.position, transform.position) < 16).ToList();
            o.stolenFrom = victim;
            if (wit.Count > 0)
            {
                int fine = Mathf.Max(3, (o.price > 0 ? o.price : Economy.Price(o.item)) * 2);
                wanted += fine;
                foreach (var w in wit) { w.PlayerMem.relation -= w == victim ? 30 : 15; w.Bark(w == victim ? "Au voleur ! C'est à moi, ça !" : "Au voleur ! Gardes !"); w.anger = Mathf.Min(1, w.anger + 0.5f); }
                Npc.PlayerDeed("vol", $"a volé {o.label}" + (victim ? $" à {victim.displayName}" : ""), -0.7f, victim, 16);
                GameLog.Add($"[CRIME] Vol de {o.label} vu par {string.Join(", ", wit.Select(w => w.displayName))} : amende {fine} sous.");
                if (wit.Any(w => w.role == Role.Guard || w.role == Role.WallGuard)) { foreach (var g in wit.Where(w => w.role == Role.Guard)) g.Say("Halte, voleur !"); }
            }
            o.shop = null; o.family = null; o.price = 0;
        }
        // un PNJ qui avait mis cet objet de côté l'oublie (il ne peut plus le remettre en place)
        foreach (var n in Npc.All)
            if (n.state[El.ItemSetAside].id == o.wuid) { n.state[El.ItemSetAside] = Els.Default(El.ItemSetAside); n.Say($"Hé ! C'est mon {o.label} !"); n.PlayerMem.relation -= 5; }
        if (o.owner) { o.owner.owned.Remove(o); if (o.owner.torch == o) o.owner.torch = null; o.owner = null; o.holsterable = false; }
        o.AttachTo(holdAnchor, this);
        if (o.item == ItemKind.Sword || o.item == ItemKind.Club || o.item == ItemKind.Torch) o.transform.localRotation = Quaternion.Euler(60, 0, 0);
        slots[slot] = o; sel = slot;
        GameLog.Add($"Joueur ramasse {o.label}");
        return true;
    }
    public void ForceRelease(WObj o)
    {
        for (int i = 0; i < 6; i++) if (slots[i] == o) slots[i] = null;
        if (o && ReferenceEquals(o.holder, this)) o.holder = null;
    }
    public void Consume(WObj o)
    {
        ForceRelease(o);
        o.transform.SetParent(null); o.gameObject.SetActive(false);
        WorldBuilder.Recycle(o);
    }

    public void OpenDialog(Npc n)
    {
        dialogNpc = n; n.talkingTo = this;
        dialogText = n.Answer(1, this);
        options = n.DialogueOptions(this);
        freeText = "";
    }
    public void Choose(int id)
    {
        if (!dialogNpc) return;
        if (id == 0) { dialogNpc.Say(dialogNpc.Answer(0, this)); CloseDialog(); return; }
        dialogText = dialogNpc.Answer(id, this);
        options = dialogNpc ? dialogNpc.DialogueOptions(this) : new List<Npc.Opt>();
        if (id == 8 || (id == 7 && dialogNpc.threat != null)) CloseDialog();
    }
    public void SayFree(string text)
    {
        if (!dialogNpc || string.IsNullOrWhiteSpace(text)) return;
        Bubble(text);
        dialogText = $"Toi : « {text} »\n{dialogNpc.displayName} : {dialogNpc.Answer(text, this)}";
        freeText = "";
    }
    public void ClearCrimes() { wanted = 0; crimeWitnessedBy.Clear(); lastCrime = -999; foreach (var n in Npc.All) if (n.role == Role.Guard || n.role == Role.WallGuard) { n.PlayerMem.lastAggression = -999; if (ReferenceEquals(n.threat, this)) n.threat = null; } }
    public void ReturnStolen(Npc guard)
    {
        for (int i = 0; i < 6; i++)
        {
            var s = slots[i];
            if (!s || !s.stolenFrom) continue;
            ForceRelease(s);
            var v = s.stolenFrom; s.stolenFrom = null;
            if (v && v.homeStash) s.Stash(v.homeStash); else { s.gameObject.SetActive(false); WorldBuilder.Recycle(s); }
            GameLog.Add($"[LOI] {s.label} rendu à {(v ? v.displayName : "son propriétaire")}.");
        }
    }
    /// Intrusion de nuit : avertissement puis délit si on reste.
    public void Trespass(Npc owner)
    {
        if (Time.time < nextTrespass) return;
        nextTrespass = Time.time + 12;
        owner.PlayerMem.relation -= 8; owner.fear = Mathf.Min(1, owner.fear + 0.3f);
        if (owner.PlayerMem.relation < -20) { wanted += 5; Npc.PlayerDeed("intrusion", $"s'est introduit chez les {owner.family?.name} en pleine nuit", -0.5f, owner); }
    }
    public void CloseDialog() { if (dialogNpc) dialogNpc.talkingTo = null; dialogNpc = null; }

    // ------------------------------------------------------------------ combat
    public void Attack()
    {
        if (Time.time - lastSwing < 0.45f) return;
        lastSwing = Time.time; swingAnim = 1;
        var s = Selected;
        if (s && s.item == ItemKind.Bow)
        {
            Projectile.Fire(cam.position + cam.forward * 0.6f, cam.position + cam.forward * 40, this, 20, false);
            Noise.Emit(transform.position, 6, this, "tir");
            return;
        }
        float dmg = s ? Items.Damage(s.item) : 7;
        var h = LookHit(2.5f);
        if (!h.HasValue) return;
        var n = h.Value.collider.GetComponentInParent<Npc>();
        if (n) { n.OnHit(this, dmg, s ? s.label : "poing"); Noise.Emit(transform.position, 10, this, "coup"); return; }
        var o = h.Value.collider.GetComponentInParent<WObj>();
        if (o && o.IsItem && o.holder == null && o.rb) { o.Drop(o.transform.position, cam.forward * 4 + Vector3.up * 2); }
    }
    public void Throw()
    {
        var s = Selected; if (!s) return;
        ForceRelease(s);
        s.Drop(cam.position + cam.forward * 0.7f, cam.forward * 15 + Vector3.up * 1.5f, this, Items.Damage(s.item) * 0.6f + 6);
        Noise.Emit(transform.position, 5, this, "lancer");
        GameLog.Add($"Joueur lance {s.label}");
    }
    public void DropSelected()
    {
        var s = Selected; if (!s) return;
        ForceRelease(s);
        s.Drop(cam.position + cam.forward * 0.8f, cam.forward * 1.5f);
    }
    public void Shout() { Bubble("Hé ho !"); Noise.Emit(transform.position, 18, this, "cri du joueur"); }
    public void Bubble(string s) { bubble = s; bubbleUntil = Time.time + 2.5f; }
    public string Bubbled => Time.time < bubbleUntil ? bubble : null;

    public void TakeDamage(float d, Npc from)
    {
        if (!alive) return;
        health -= d;
        Hud.Flash();
        if (health <= 0)
        {
            alive = false; deadAt = Time.time; health = 0;
            CloseDialog();
            GameLog.Add("[MORT] Le joueur est mort" + (from ? $" (tué par {from.displayName})" : ""));
            foreach (var n in Npc.All) if (ReferenceEquals(n.threat, this)) n.threat = null;
        }
    }
    void Respawn() { alive = true; health = 100; Teleport(spawn); GameLog.Add("Le joueur réapparaît"); }
}
