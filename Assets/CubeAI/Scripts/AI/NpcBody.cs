using System.Collections.Generic;
using UnityEngine;

/// Corps humanoïde (Quaternius) : choix du clip selon l'état logique, IK, tenues.
/// Touche K : bascule PNJ humanoïdes <-> cubes (l'IA est strictement la même).
public partial class Npc
{
    public static bool ModelMode = true;
    public NpcAvatar avatar;
    public string modelPath = "";
    Transform cubeAnchorL, cubeAnchorR, cubeBelt;
    readonly List<(Renderer r, Material[] mats)> outfitMats = new List<(Renderer, Material[])>();
    string outfitShown = "";
    float hitAnimUntil;

    public float bodyScale = 1;
    public void ApplyBodyColor() { if (bodyR) bodyR.sharedMaterial = Mats.Get(color); }
    /// Taille selon l'âge (enfants plus petits, anciens un peu voûtés).
    public void UpdateAgeScale()
    {
        ageScale = age < 2 ? 0.45f : age < 16 ? Mathf.Lerp(0.5f, 0.95f, (age - 2) / 14f) : age > 70 ? 0.96f : 1f;
        if (!avatar && body) body.localScale = Vector3.one * ageScale;
        FitCollider();
    }
    /// Boîte de collision adaptée au corps affiché (cube 1 m ou humanoïde ~1,75 m × âge).
    void FitCollider()
    {
        var bc = GetComponent<BoxCollider>(); if (!bc) return;
        bool m = ModelMode && avatar;
        float h = m ? 1.78f * bodyScale * ageScale : 1.0f * (avatar ? 1 : ageScale);
        float w = m ? 0.62f * Mathf.Max(0.7f, ageScale) : 0.8f;
        bc.size = new Vector3(w, h, w); bc.center = new Vector3(0, h / 2, 0);
    }
    public void SetBody(string path, float scale)
    {
        modelPath = path; bodyScale = scale;
        if (cubeAnchorL == null) { cubeAnchorL = handL; cubeAnchorR = handR; cubeBelt = belt; }
        if (avatar) Destroy(avatar.gameObject);
        avatar = NpcAvatar.Create(path, body, scale);
        if (!avatar) return;
        outfitMats.Clear();
        foreach (var r in avatar.GetComponentsInChildren<Renderer>()) outfitMats.Add((r, r.sharedMaterials));
        ApplyModelMode();
    }

    public void ApplyModelMode()
    {
        bool m = ModelMode && avatar;
        foreach (var r in body.GetComponentsInChildren<Renderer>(true))
        {
            bool isModel = avatar && r.transform.IsChildOf(avatar.transform);
            bool heldItem = r.GetComponentInParent<WObj>() != null && r.GetComponentInParent<WObj>().transform != transform;
            if (heldItem) continue;
            if (!isModel) r.enabled = !m;
        }
        if (avatar) avatar.gameObject.SetActive(m);
        var nl = m ? avatar.anchorL : cubeAnchorL; var nr = m ? avatar.anchorR : cubeAnchorR; var nb = m ? avatar.beltAnchor : cubeBelt;
        Move(handL, nl); Move(handR, nr); Move(belt, nb);
        handL = nl; handR = nr; belt = nb;
        FitCollider();
    }
    static void Move(Transform from, Transform to)
    {
        if (!from || !to || from == to) return;
        var kids = new List<Transform>(); foreach (Transform k in from) kids.Add(k);
        foreach (var k in kids) k.SetParent(to, false);
    }

    /// Tenue : vêtements normaux, chemise de nuit (sous-vêtements) ou armure (teintes appliquées aux matériaux non-peau).
    void UpdateOutfit()
    {
        var eq = state[El.Equipment].v;
        if (eq == outfitShown || !avatar) return;
        outfitShown = eq;
        foreach (var (r, mats) in outfitMats)
        {
            if (!r) continue;
            var ms = (Material[])mats.Clone();
            if (eq != "vetements" && eq != "aucun")
                for (int i = 0; i < ms.Length; i++)
                {
                    var n = ms[i] ? ms[i].name : "";
                    if (n.Contains("Skin") || n.Contains("Hair") || n.Contains("Eye") || n.Contains("Moustache")) continue;
                    ms[i] = eq == "armure" ? Mats.Get(new Color(0.55f, 0.57f, 0.62f)) : Mats.Get(new Color(0.9f, 0.88f, 0.8f));
                }
            r.sharedMaterials = ms;
        }
    }

    /// Teinte des vêtements (différencie deux PNJ qui partagent le même modèle).
    public void TintClothes(Color tint)
    {
        if (!avatar || tint == Color.white) return;
        for (int i = 0; i < outfitMats.Count; i++)
        {
            var (r, mats) = outfitMats[i];
            var ms = (Material[])mats.Clone();
            for (int j = 0; j < ms.Length; j++)
            {
                var n = ms[j] ? ms[j].name : "";
                if (!ms[j] || n.Contains("Skin") || n.Contains("Eye") || n.Contains("Hair")) continue;
                var m = new Material(ms[j]); m.color = ms[j].color * tint; ms[j] = m;
            }
            outfitMats[i] = (r, ms); r.sharedMaterials = ms;
        }
        outfitShown = "";
    }
    bool HoldsKind(El h, ItemKind k) { var o = WObj.Get(state[h].id); return o && o.item == k; }
    bool HoldsWeaponRight { get { var o = WObj.Get(state[El.RightHand].id); return o && o.cat == ItemCat.Weapon; } }

    /// Choix de l'animation à partir de l'état logique (posture, unstance, fragment d'action, combat).
    void UpdateAvatar()
    {
        UpdateOutfit();
        var av = avatar;
        float t = Time.time - animT0;
        bool playing = !string.IsNullOrEmpty(anim) && t < animDur;
        string a = playing ? anim : (unstanceData != null ? unstanceData.Loop : "");
        if (state[El.Combat].v != "aucun" && !playing) a = combatAnim;
        if (state[El.Minigame].v != "aucun" && !playing) a = state[El.Minigame].v == "arc" ? "BowLoop" : "RockLoop";
        if (string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(idleActivity)) a = idleActivity;
        bool moving = !Arrived && path != null;
        bool talking = Speech != null || talkingTo != null;
        Vector3 lp = Vector3.zero; Quaternion lr = Quaternion.identity;
        string clip = "Idle_Loop"; bool rep = false;
        av.rhW = av.lhW = 0;
        Vector3 F = transform.forward, R = transform.right, U = Vector3.up;
        Vector3 mouth = av.head ? av.head.position + F * 0.12f - U * 0.05f : transform.position + U * 1.5f;
        float osc = Mathf.Sin(Time.time * 2.6f);

        if (dead) { clip = "Death01"; }
        else switch (pose)
        {
            case "allonge":
                clip = "Idle_Loop"; lp = new Vector3(0, 0.58f, 0.85f); lr = Quaternion.Euler(-90, 0, 0); break;
            case "assis":
                clip = talking || a.Contains("Dice") || a.Contains("Talk") ? "Sitting_Talking_Loop" : "Sitting_Idle_Loop";
                lp = new Vector3(0, SitLift, SitBack);
                if (a.Contains("SleepOnTable")) { lr = Quaternion.Euler(28, 0, 0); }
                else if (a.Contains("Shitty")) { lr = Quaternion.Euler(-10, 0, 5); }
                if (a.Contains("Eat") || a.Contains("Drink")) { av.rhW = 0.5f + 0.5f * Mathf.Max(0, osc); av.rhTarget = mouth + R * 0.05f; }
                if (a.Contains("Pluck") || a.Contains("Schumacher") || a.Contains("Read") || a.Contains("Sew") || a.Contains("Milk") || a.Contains("Write") || a.Contains("Peel"))
                {
                    var lap = transform.position + U * (0.75f + SitLift) + F * 0.38f;
                    av.lhW = av.rhW = 0.85f; av.lhTarget = lap - R * 0.12f; av.rhTarget = lap + R * 0.12f + U * (a.Contains("Read") ? 0.05f : 0.06f * osc);
                }
                break;
            case "cheval": clip = "Driving_Loop"; lp = new Vector3(0, 0.95f, -0.15f); break;
            case "charrette": clip = "Driving_Loop"; lp = new Vector3(0, 0.55f, 0.35f); break;
            case "accroupi": clip = moving ? "Crouch_Fwd_Loop" : "Crouch_Idle_Loop"; break;
            case "agenouille":
                clip = "Fixing_Kneeling";
                if (a.Contains("Pray"))
                {
                    var c = transform.position + U * 1.05f + F * 0.28f;
                    av.lhW = av.rhW = 1; av.lhTarget = c - R * 0.02f; av.rhTarget = c + R * 0.02f;
                }
                break;
            case "appuye": clip = talking ? "Idle_Talking_Loop" : "Idle_Loop"; lr = Quaternion.Euler(-7, 0, 0); lp = new Vector3(0, 0, -0.05f); break;
            default:
                if (moving) clip = running ? (threat != null && behavior == "Fuite" ? "Sprint_Loop" : "Jog_Fwd_Loop") : "Walk_Loop";
                else if (a.Contains("Attack")) { clip = HoldsWeaponRight ? "Sword_Attack" : "Punch_Jab"; rep = true; }
                else if (a.Contains("Block") || a.Contains("Ready") || a.Contains("Combat")) clip = "Sword_Idle";
                else if (a.Contains("Hit")) clip = "Hit_Chest";
                else if (a.Contains("Bow") || a.Contains("Shoot")) clip = "Spell_Simple_Idle_Loop";
                else if (a.Contains("Rock")) { clip = "Punch_Cross"; rep = true; }
                else if (a.Contains("Forg") || a.Contains("Chop") || a.Contains("Hammer") || a.Contains("Scythe") || a.Contains("Reap")) { clip = "Sword_Attack"; rep = true; }
                else if (a.Contains("Pick") || a.Contains("Place") || a.Contains("Store") || a.Contains("Drop") || a.Contains("Take") || a.Contains("Give") || a.Contains("Feed")) { clip = "PickUp_Table"; rep = true; }
                else if (a.Contains("Dress") || a.Contains("Armor") || a.Contains("Draw") || a.Contains("Holster") || a.Contains("Swap") || a.Contains("Tie") || a.Contains("Wipe") || a.Contains("Knead") || a.Contains("Serve")) { clip = "Interact"; rep = true; }
                else if (a.Contains("Tapping") || a.Contains("Pulling") || a.Contains("Sweep") || a.Contains("Push") || a.Contains("Wash")) clip = "Push_Loop";
                else if (a.Contains("Cook") || a.Contains("Stir") || a.Contains("Fish") || a.Contains("Warm") || a.Contains("Bless")) clip = "Spell_Simple_Idle_Loop";
                else if (a.Contains("Dance")) clip = "Dance_Loop";
                else if (a.Contains("Panic") || a.Contains("Haggle") || a.Contains("Preach") || a.Contains("Wave") || a.Contains("Beg") || a.Contains("Talk") || talking) clip = "Idle_Talking_Loop";
                else if (a.Contains("Eat") || a.Contains("Drink")) { clip = "Idle_Loop"; av.rhW = 0.5f + 0.5f * Mathf.Max(0, osc); av.rhTarget = mouth + R * 0.05f; }
                else if (torch && state[El.LeftHand].id == torch.wuid) clip = "Idle_Torch_Loop";
                if (a.Contains("Wave") && !moving) { av.rhW = 1; av.rhTarget = transform.position + U * (1.9f + 0.1f * osc) + R * 0.35f + F * 0.2f; }
                break;
        }
        if (Time.time < hitAnimUntil && !dead) clip = pose == "debout" ? "Hit_Chest" : clip;
        av.Play(clip, rep);
        // regard : le joueur s'il parle avec nous / s'il est proche et nous regarde ; sinon l'interlocuteur
        Vector3? look = null;
        if (talkingTo) look = talkingTo.EyePos;
        else if (chatPartner && chatPartner != this) look = chatPartner.Eye + Vector3.up * 0.55f;
        else if (seesPlayer && PlayerCtl.I && Vector3.Distance(PlayerCtl.I.transform.position, transform.position) < 5) look = PlayerCtl.I.EyePos;
        else if (threat != null) look = TargetPos(threat) + Vector3.up * 1.5f;
        av.lookAt = look; av.lookW = Mathf.MoveTowards(av.lookW, look.HasValue && !dead && pose != "allonge" ? 1 : 0, Time.deltaTime * 2.5f);
        body.localPosition = Vector3.Lerp(body.localPosition, lp, 10 * Time.deltaTime);
        body.localRotation = Quaternion.Slerp(body.localRotation, lr, 8 * Time.deltaTime);
        body.localScale = Vector3.one;
        av.transform.localScale = av.baseScale * bodyScale * ageScale;
        if (a.Contains("Carry") && pose == "debout") { av.lhW = av.rhW = 0.9f; var c0 = transform.position + U * 1.1f * ageScale + F * 0.4f; av.lhTarget = c0 - R * 0.2f; av.rhTarget = c0 + R * 0.2f; }
        // marche : vitesse d'animation calée sur la vitesse réelle (anciens plus lents)
        av.anim.speed = moving ? Mathf.Clamp(Speed() / (running ? 3.6f : 1.6f), 0.6f, 1.6f) : 1f;
    }
    public static float SitLift = 0.0f, SitBack = -0.18f;
}
