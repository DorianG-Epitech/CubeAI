using System.Linq;
using UnityEngine;

/// v2 : emplois du temps étendus, utilités des besoins et des émotions, messages sociaux.
public partial class Npc
{
    int lastMealSlot = -1, lastMassDay = -1, lastPrayDay = -1;
    public float nextChatAt;

    /// Emploi du temps v2 (retourne null = emploi du temps historique des slides).
    string LifeSchedule()
    {
        float h = DayNight.Hour;
        if (v2 && !Life.Enabled) return "Rester";
        if (!Life.Enabled) return null;
        bool night = h >= 21 || h < 6;
        bool sunday = Calendar.IsSunday;
        switch (role)
        {
            case Role.Priest: return night ? "Dormir" : sunday && h >= 8.75f && h < 11 ? "Messe" : "Prêtre";
            case Role.Healer: return night ? "Dormir" : h >= 7 && h < 19 ? "Guérisseuse" : "Temps libre";
            case Role.Merchant: return h >= 22 || h < 6 ? "Dormir" : h >= 7 && h < 18 && !sunday ? "Marchand" : "Temps libre";
            case Role.Baker: return h >= 21 || h < 5 ? "Dormir" : h < 11 ? "Boulangère" : h >= 13 && h < 17 ? "Ménage" : "Temps libre";
            case Role.Woodcutter: return night ? "Dormir" : h >= 7 && h < 17 && !sunday ? "Bûcheron" : "Temps libre";
            case Role.Homemaker: return night ? "Dormir" : (h >= 7 && h < 12) || (h >= 14 && h < 18) ? "Ménage" : "Temps libre";
            case Role.Child: return h >= 20 || h < 7 ? "Dormir" : "Jouer";
            case Role.Beggar: return h >= 20 || h < 6 ? "Dormir" : "Mendier";
            case Role.Waitress: return h >= 23 || h < 7 ? "Dormir" : h >= 10 ? "Serveuse" : "Temps libre";
            case Role.Customer: return h >= 23 || h < 7 ? "Dormir" : h >= 8 && h < 17 && !sunday ? "Champs" : "Client taverne";
            case Role.Sleeper: return h >= 20 || h < 6 ? "Dormir" : h < 9 ? "Vaisselle" : h < 18 ? "Ménage" : "Temps libre";
            case Role.Villager: return night ? "Dormir" : (h >= 8 && h < 12) || (h >= 14 && h < 17) ? "Pêcher" : "Flâner";
            case Role.Farmer: return h >= 6 && h < 7.5f ? "Traire" : null;
            case Role.Kcd1: case Role.Kcd2: return night && bed ? "Dormir" : null;
            case Role.Guard: return h >= 14 && h < 15 ? "Entraînement" : null;
        }
        return null;
    }

    static float MealSlot(float h) => h >= 7 && h < 8 ? 0 : h >= 12 && h < 13 ? 1 : h >= 19 && h < 20 ? 2 : -1;
    bool GuardRole => role == Role.Guard || role == Role.WallGuard || role == Role.Bandit;

    /// Utilités v2 : besoins, émotions, famille, météo, religion, loi.
    void LifeUtilities()
    {
        if (!Life.Enabled || role == Role.Bandit) return;
        float h = DayNight.Hour;
        bool night = h >= 21 || h < 6;
        bool sleeping = behavior == "Dormir" && state[El.Stance].v == "allonge";
        bool outdoors = !WorldBuilder.IsInterior(transform.position);
        void U(string b, float v) { if (!utility.TryGetValue(b, out var cur) || cur < v) utility[b] = v; }
        if (chatPartner && Time.time < chatUntil && chatPartner.behavior == "Bavarder" && !sleeping) U("Écouter", 91);
        if (role == Role.Guard && PlayerCtl.I && PlayerCtl.I.alive && PlayerCtl.I.wanted > 0 && !Hostile(PlayerCtl.I)) U("Arrêter", 82);
        if (sleeping) { if (Sick) U("Dormir", 80); return; }
        if (GuardRole) return;
        if (role == Role.Kcd1 || role == Role.Kcd2) { if (Calendar.IsSunday && h >= 8.75f && h < 11) U("Messe", 70); return; }
        if (thirst > 60) U("Boire", 40 + (thirst - 60) * 1.2f);
        if (dirt > 75 && !night) U("Se laver", 45 + (dirt - 75) * 0.8f);
        if (Sick && bed) U("Garder le lit", 66 + sickness * 10);
        var healer = WorldBuilder.Healer;
        if ((Sick || health < 55) && healer && healer != this && !healer.dead && goapWorld.money >= 4 && !night && h < 19) U("Se faire soigner", 72);
        if (fatigue > 92 && bed) U("Dormir", 76);
        if (mourning > 0.4f && !night && Random.value < 0.5f) U("Se recueillir", 54);
        if (sadness > 0.75f && !night) U("Pleurer", 52);
        float slot = MealSlot(h);
        if (family != null && slot >= 0 && (lastMealSlot != DayNight.Day * 3 + (int)slot || behavior == "Repas en famille") && role != Role.Merchant && role != Role.Waitress && role != Role.Innkeeper && WObj.AllObjs.Any(o => o.so == SoKind.Chair && o.family == family))
            U("Repas en famille", 63);
        if (Calendar.IsSunday && h >= 8.75f && h < 11 && (lastMassDay != DayNight.Day || behavior == "Messe") && (pers.Piety > 0.3f || role == Role.Priest || Child)) U("Messe", 70);
        if (!Calendar.IsSunday && h >= 6.5f && h < 7.5f && pers.Piety > 0.7f && (lastPrayDay != DayNight.Day || behavior == "Prier") && !Child) U("Prier", 56);
        if (Weather.Raining && outdoors && role != Role.Woodcutter) U("S'abriter", 58 + wet * 10);
        if (Calendar.Temperature < 4 && !night && (h < 9 || h > 17)) U("Se chauffer", 54);
        if (!night && loneliness > 40 && Time.time > nextChatAt)
        {
            float work = IsWorkBehavior(ScheduledBehavior()) ? 1.2f - pers.WorkEthic : 1;
            U("Bavarder", (30 + loneliness * 0.35f * (0.5f + pers.Sociability)) * work);
        }
        if (!Child && h >= 19 && h < 23 && boredom > 35 && goapWorld.money >= 2 && pers.E + drunk > 0.4f && role != Role.Priest) U("Soirée taverne", 52 + boredom * 0.15f);
        if (pers.O > 0.6f && boredom > 50 && !night && ScheduledBehavior() == "Temps libre") U("Lire", 51);
        if (!night || h < 22) foreach (var c in children) if (c && !c.dead && c.Child && h >= 20 && h < 22 && c.behavior != "Dormir") { U("Coucher les enfants", 60); break; }
    }

    bool LifeMessage(NpcMsg m)
    {
        switch (m.type)
        {
            case "Discuter":
            {
                inbox.Remove(m);
                var f = m.from;
                bool busy = threat != null || talkingTo || behavior == "Dormir" || behavior == "Combat" || behavior == "Fuite" || behavior == "Messe" || behavior == "Arrêter" || (chatPartner && chatPartner != f);
                if (busy || behaviorScore >= 70) { f.Receive(new NpcMsg { type = "Refus", from = this }); return true; }
                if (RelTo(f).friendship < -40 && pers.A < 0.5f) { Say("Laisse-moi tranquille."); f.Receive(new NpcMsg { type = "Refus", from = this }); return true; }
                chatPartner = f; chatUntil = Time.time + 40; forceThink = true;
                return true;
            }
            case "FinDiscussion":
                inbox.Remove(m);
                if (chatPartner == m.from) { chatPartner = null; forceThink = true; nextChatAt = Time.time + 30 + Random.value * 40; }
                return true;
            case "AuLit":
                inbox.Remove(m);
                forcedBehavior = "Dormir"; forcedUntil = Time.time + 120; forceThink = true; Say(pers.A > 0.5f ? "D'accord..." : "Oh non, pas déjà !");
                return true;
        }
        return false;
    }
}

public partial class Npc
{
    public void MarkMeal() { float s = MealSlot(DayNight.Hour); if (s >= 0) lastMealSlot = DayNight.Day * 3 + (int)s; }
    public void MarkMass() { lastMassDay = DayNight.Day; }
    public void MarkPray() { lastPrayDay = DayNight.Day; }
    static readonly string[] Unavailable = { "Dormir", "Combat", "Fuite", "Messe", "Arrêter", "Bavarder", "Écouter", "Discussion", "Créneau", "Guet", "Confisquer", "Garder le lit", "Assis (KCD1)", "Nettoyage KCD1 (Out)" };
    /// Choix de l'interlocuteur : proche, éveillé, disponible ; préférence pour les amis (et le conjoint).
    public Npc PickChatPartner()
    {
        return All.Where(n => n != this && n && !n.dead && n.gameObject.activeInHierarchy && n.role != Role.Bandit && n.threat == null && !n.talkingTo && !n.chatPartner
                              && !Unavailable.Contains(n.behavior) && n.behaviorScore < 70 && (!Child || n.Child || parents.Contains(n)) && (Child == n.Child || children.Contains(n) || parents.Contains(n))
                              && Vector3.Distance(n.transform.position, transform.position) < 28)
            .OrderByDescending(n => RelTo(n).friendship + (n == spouse ? 30 : 0) - Vector3.Distance(n.transform.position, transform.position) * 1.5f + Random.value * 25)
            .FirstOrDefault();
    }
    public Npc OtherKid() => All.FirstOrDefault(n => n != this && n && !n.dead && n.Child && n.gameObject.activeInHierarchy && n.behavior == "Jouer" && Vector3.Distance(n.transform.position, transform.position) < 30);
}
