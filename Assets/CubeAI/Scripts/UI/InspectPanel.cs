using System.Linq;
using UnityEngine;

/// Fiche d'un PNJ (touche I) : personnalité OCEAN/MBTI, besoins, émotions, humeur, famille, métier, relations, souvenirs, plan.
public static class InspectPanel
{
    static string Bar(float v01, int w = 10) { int n = Mathf.Clamp(Mathf.RoundToInt(v01 * w), 0, w); return "<color=#9fe870>" + new string('|', n * 2) + "</color><color=#555555>" + new string('|', (w - n) * 2) + "</color>"; }

    public static Npc Target()
    {
        if (DebugOverlay.Selected && DebugOverlay.Selected.gameObject.activeInHierarchy) return DebugOverlay.Selected;
        var p = PlayerCtl.I; if (!p) return null;
        return Npc.All.Where(n => n && n.gameObject.activeInHierarchy && Vector3.Distance(n.transform.position, p.transform.position) < 15)
            .OrderBy(n => Vector3.Angle(p.cam.forward, n.Eye - p.EyePos)).FirstOrDefault();
    }

    public static void Draw(GUIStyle box, GUIStyle rich)
    {
        var n = Target(); if (!n) return;
        var r = new Rect(Screen.width - 440, 40, 430, Mathf.Min(Screen.height - 80, 760));
        GUI.Box(r, "", box);
        var pe = n.pers;
        var sb = new System.Text.StringBuilder();
        sb.Append($"<size=16><b>{n.displayName}</b></size>  {(n.female ? "femme" : "homme")}, {n.age:0} ans — <i>{(n.job != "" ? n.job : n.role.ToString())}</i>\n");
        sb.Append($"<b>Personnalité</b> : {pe.Mbti} « {pe.MbtiName} » — {pe.Describe()}\n");
        sb.Append($"<size=11>O ouverture     {Bar(pe.O)} {pe.O:0.00}\nC conscience    {Bar(pe.C)} {pe.C:0.00}\nE extraversion  {Bar(pe.E)} {pe.E:0.00}\nA agréabilité   {Bar(pe.A)} {pe.A:0.00}\nN névrosisme    {Bar(pe.N)} {pe.N:0.00}</size>\n");
        sb.Append($"<size=11>courage {pe.Bravery:0.00} · agressivité {pe.Aggressiveness:0.00} · commérage {pe.Gossip:0.00} · ardeur au travail {pe.WorkEthic:0.00} · piété {pe.Piety:0.00}</size>\n");
        sb.Append($"<b>Humeur</b> : {n.MoodFr} ({n.MoodValue:+0.00;-0.00}) — émotion : {n.EmotionFr}\n");
        sb.Append($"<size=11>joie {Bar(n.joy, 6)} tristesse {Bar(n.sadness, 6)} colère {Bar(n.anger, 6)} peur {Bar(n.fear, 6)}</size>\n");
        sb.Append($"<b>Besoins</b> <size=11>(0 = satisfait)</size>\n<size=11>faim {Bar(n.hunger / 100, 8)} soif {Bar(n.thirst / 100, 8)} fatigue {Bar(n.fatigue / 100, 8)}\nsaleté {Bar(n.dirt / 100, 8)} solitude {Bar(n.loneliness / 100, 8)} ennui {Bar(n.boredom / 100, 8)}</size>\n");
        sb.Append($"<b>Santé</b> : {n.health:0}/{n.maxHealth:0} PV{(n.Sick ? " · malade" : "")}{(n.drunk > 0.2f ? $" · ivresse {n.drunk:0.00}" : "")}{(n.wet > 0.3f ? " · trempé" : "")}{(n.pregnant ? " · enceinte" : "")} — <b>Bourse</b> : {n.goapWorld.money} sous{(n.wage > 0 ? $" (salaire {n.wage}/jour)" : "")}\n");
        if (n.family != null)
        {
            sb.Append($"<b>Famille {n.family.name}</b> ({n.family.houseName}) : ");
            sb.Append(string.Join(", ", n.family.members.Where(m => m != n).Select(m => $"{m.displayName}{(n.rels.TryGetValue(m, out var rr) && rr.kin != "" ? $" ({rr.kin})" : "")}{(m.dead ? " †" : "")}")));
            sb.Append("\n");
        }
        if (n.parents.Count > 0 || n.children.Count > 0)
            sb.Append($"<size=11>parents : {string.Join(", ", n.parents.Select(x => x.displayName))} · enfants : {string.Join(", ", n.children.Select(x => x.displayName))}</size>\n");
        sb.Append($"<b>Comportement</b> : {n.behavior} ({n.behaviorScore:0}) — posture {n.state[El.Stance].v}, unstance {n.state[El.Unstance].v}\n");
        var top = n.utility.OrderByDescending(kv => kv.Value).Take(4).Select(kv => $"{kv.Key} {kv.Value:0}");
        sb.Append($"<size=11>utilités : {string.Join(" · ", top)}</size>\n");
        if (n.plan != null && n.plan.Count > 0) sb.Append($"<size=11>plan : {string.Join(" → ", n.plan.Take(5).Select(a => a.name))}</size>\n");
        sb.Append($"<b>Relations</b> <size=11>(joueur : {n.PlayerMem.relation:0})</size>\n<size=11>");
        foreach (var kv in n.rels.Where(k => k.Key).OrderByDescending(k => Mathf.Abs(k.Value.friendship) + k.Value.romance).Take(6))
            sb.Append($"{kv.Key.displayName} : {kv.Value.Label} (amitié {kv.Value.friendship:0}{(kv.Value.romance > 5 ? $", romance {kv.Value.romance:0}" : "")}{(kv.Value.kin != "" ? ", " + kv.Value.kin : "")})\n");
        sb.Append("</size>");
        if (n.memories.Count > 0) { sb.Append("<b>Souvenirs</b>\n<size=11>"); foreach (var m in n.memories.Skip(Mathf.Max(0, n.memories.Count - 4))) sb.Append($"j{m.day} {m.clock} — {m.text}\n"); sb.Append("</size>"); }
        sb.Append($"<size=11>rumeurs connues : {n.knownFacts.Count}" + (n.chatPartner ? $" · discute avec {n.chatPartner.displayName}" : "") + "</size>");
        GUI.Label(new Rect(r.x + 10, r.y + 6, r.width - 20, r.height - 10), sb.ToString(), rich);
    }
}
