using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// v0.6.0 : déplacements sans file indienne (destinations réparties, voies personnelles, évitement local, formation de groupe)
/// et évaluation du rapport de force avant d'engager un combat. Mesures pour le smoke test.
public partial class HGTribute
{
    // ---------------- mesures
    public static float MoveSamples, FileSamples, File3Samples, GroupMoveSamples, GroupFileSamples;
    public static int Avoids, AvoidCount, EngageTotal, EngageBad, EngageNecessaryLow, Retreats, AvoidShots;
    public static readonly int[] OddsHist = new int[10];
    public static string LastFileLog = "";
    HGTribute engageFoe; float engageT = -99;

    /// Rapport de force estimé (0..1) contre l'adversaire et son groupe, environnement compris.
    public float odds = 0.5f; public string oddsDetail = "", oddsFoe = ""; public bool oddsNecessity;
    float oddsT = -99; HGTribute oddsTarget; public float oddsCheckT; int zoneStuck;

    static float CombatPower(HGTribute t)
    {
        float w = t.weapon == HGWeapon.Fists ? 3.2f : t.weapon.dmg * (t.weapon.ranged ? 1.3f : 1.1f);
        float skill = 0.55f + 0.45f * (t.weapon.ranged ? t.sk.ranged : t.sk.melee);
        float cond = (0.25f + 0.75f * t.hp / 100f) * (t.stamina < 25 ? 0.75f : 1f) * (t.Down ? 0.5f : 1f) * (1f - 0.2f * Mathf.Clamp01(t.bleeding));
        return w * skill * cond * (0.75f + 0.4f * t.sk.Power);
    }

    public bool IsFoe(HGTribute o) => o != this && o.alive && (alliance == null || o.alliance != alliance);

    /// Sélectionne la meilleure proie chassable : privilégie un adversaire contre lequel les chances sont >= OddsMin.
    public HGTribute BestPrey(bool endgame)
    {
        float maxR = endgame ? 300f : 60f;
        HGTribute bestGood = null; float bestGoodD = float.MaxValue;
        HGTribute bestAny = null; float bestAnyD = float.MaxValue;
        foreach (var o in game.tributes)
        {
            if (!IsFoe(o) || (o == spared && game.time < spareUntil)) continue;
            float d = Dist(o.transform.position);
            if (d > maxR || (!endgame && !game.CanSee(this, o, VisionRange + 12f) && o != knownEnemy)) continue;
            float p = EstimateOdds(o, out _, out _, out _);
            if ((p >= OddsMin || Necessity(o) != null) && d < bestGoodD) { bestGoodD = d; bestGood = o; }
            if (d < bestAnyD) { bestAnyD = d; bestAny = o; }
        }
        return bestGood ?? bestAny;
    }

    /// Chances de victoire si l'on engage « foe » : force de notre camp (alliés à portée) contre le groupe adverse complet,
    /// modulée par le terrain (hauteur, couvert, pente, ravin/eau, feu, zone, piège, portée, nuit, embuscade).
    public float EstimateOdds(HGTribute foe, out string detail, out int nUs, out int nThem)
    {
        nUs = 1; nThem = 1;
        if (foe == null) { detail = ""; return 0.5f; }
        float us = CombatPower(this), them = CombatPower(foe);
        var fp = foe.transform.position;
        foreach (var o in game.tributes)
        {
            if (o == this || o == foe || !o.alive) continue;
            float dMe = Dist(o.transform.position), dFoe = Vector3.Distance(o.transform.position, fp);
            if (alliance != null && o.alliance == alliance) { if (dMe < 16 || dFoe < 14) { us += CombatPower(o) * 0.85f; nUs++; } }
            else if (foe.alliance != null && o.alliance == foe.alliance) { if (dFoe < 16 || dMe < 12) { them += CombatPower(o) * 0.85f; nThem++; } }
            else if (dMe < 9 && dFoe < 9 && (o.target == this || o.lastAttacker == this)) { them += CombatPower(o) * 0.6f; nThem++; }
        }
        float env = 1f; var notes = new List<string>();
        float dh = transform.position.y - fp.y;
        if (Mathf.Abs(dh) > 0.6f) { env *= 1f + Mathf.Clamp(dh, -4, 4) * 0.07f; notes.Add(dh > 0 ? "hauteur +" : "en contrebas"); }
        if (cover != null && Dist(cover.pos) < 3f || hidden) { env *= 1.1f; notes.Add("couvert"); }
        if (HGArena.Slope(pos.x, pos.z) > 0.5f) env *= 0.95f;
        if (HGArena.InRavine(pos)) { env *= 0.92f; notes.Add("ravin"); }
        if (game.FireNear(pos, 7)) { env *= 0.8f; notes.Add("feu"); }
        if (!game.InZone(pos, 0)) { env *= 0.85f; notes.Add("hors zone"); }
        float df = Dist(fp);
        if (weapon.ranged && !foe.weapon.ranged && df > 4) { env *= 1.15f; notes.Add("portée"); }
        if (!weapon.ranged && foe.weapon.ranged && df > 4) { env *= 0.85f; notes.Add("sous le tir"); }
        var trap = MyTrap(); if (trap != null && Vector3.Distance(trap.pos, fp) < 6) { env *= 1.15f; notes.Add("piège"); }
        if (hidden && game.CanSee(this, foe, VisionRange) && !game.CanSee(foe, this, foe.VisionRange)) { env *= 1.2f; notes.Add("embuscade"); }
        if (game.Night) env *= 1f;
        us *= env;
        float p = us / Mathf.Max(0.01f, us + them);
        // avantage numérique amplifié
        p = 1f / (1f + Mathf.Pow((1f - p) / Mathf.Max(0.01f, p), 1.25f));
        detail = $"{nUs} contre {nThem}" + (notes.Count > 0 ? " · " + string.Join(", ", notes) : "");
        return Mathf.Clamp01(p);
    }

    /// Extrême nécessité : seul cas où l'on engage un combat estimé perdu.
    public string Necessity(HGTribute foe)
    {
        if (game.alive <= 2) return "finale";
        if (game.finale && game.time > game.dayLength * 6.5f) return "finale des Juges";
        if (foe && thirst > 90 && foe.water > 0) return "soif critique";
        if (foe && hunger > 92 && foe.food > 0) return "faim critique";
        if (!game.InZone(pos, 0) && game.zoneRadius < 14) return "zone qui se ferme";
        if (game.FireNear(pos, 6)) return "acculé par le feu";
        if (foe && lastAttacker == foe && game.time - lastHitT < 5 && Dist(foe.transform.position) < 4.5f)
        {
            // acculé : pas de fuite possible (bord de zone, pente forte derrière, ou encerclé)
            var away = pos - foe.transform.position; away.y = 0; var back = pos + away.normalized * 6;
            bool blocked = !game.InZone(back, 0) || HGArena.Slope(back.x, back.z) > 0.9f;
            int around = game.tributes.Count(o => IsFoe(o) && Dist(o.transform.position) < 6);
            if (blocked || around >= 3 || exhausted) return "acculé";
        }
        return null;
    }

    public const float OddsMin = 0.42f;

    void RefreshOdds()
    {
        var foe = cThreat && cThreat.alive ? cThreat : knownEnemy && knownEnemy.alive ? knownEnemy : null;
        if (target && target.alive && IsFoe(target)) foe = target;
        oddsTarget = foe;
        if (!foe) { odds = 0.5f; oddsDetail = ""; oddsFoe = ""; return; }
        odds = EstimateOdds(foe, out oddsDetail, out _, out _);
        oddsFoe = F(foe); oddsNecessity = Necessity(foe) != null;
    }

    /// Modificateur d'utilité d'un but offensif : les chances estimées pèsent dans le choix (pas un simple if).
    float OddsMod(HGTribute foe, float weight)
    {
        if (foe == null || !foe.alive) return 0;
        float p = EstimateOdds(foe, out _, out _, out _);
        float m = (p - 0.5f) * weight;
        if (p < OddsMin) { var nec = Necessity(foe); m -= (OddsMin - p) * (nec != null ? -weight * 0.9f : 5f); }
        return m;
    }

    /// Surcoût d'une action d'attaque quand le rapport de force est défavorable (0 si favorable ou extrême nécessité).
    public float AttackRisk()
    {
        var foe = cTarget && cTarget.alive ? cTarget : null;
        if (foe == null) return 0;
        float p = EstimateOdds(foe, out _, out _, out _);
        if (p >= 0.5f) return 0;
        float r = (0.5f - p) * 14f + (p < OddsMin ? (OddsMin - p) * 30f : 0);
        if (p < OddsMin && Necessity(foe) != null) r *= 0.15f;
        return r;
    }

    // ---------------- engagements (mesure)
    void NoteEngagement(HGTribute t)
    {
        if (t == engageFoe && game.time - engageT < 8) { engageT = game.time; return; }
        engageFoe = t; engageT = game.time;
        if (t.target == this || t.lastAttacker == this && game.time - t.lastHitT < 6) return; // riposte : on ne choisit pas
        float p = EstimateOdds(t, out var det, out _, out _);
        EngageTotal++; OddsHist[Mathf.Clamp((int)(p * 10), 0, 9)]++;
        bool nec = Necessity(t) != null;
        if (p < OddsMin) { if (nec) EngageNecessaryLow++; else { EngageBad++; if (EngageBad <= 12) Debug.Log($"[HGODDS] engagement défavorable {tName} → {t.tName} chances {p * 100:0} % ({det}) but={goalName} act={actionName} t={game.time:0}s"); } }
    }

    // ---------------- files indiennes (mesure)
    public static void MeasureFiles(HGGame g, float dt)
    {
        var mv = g.tributes.Where(t => t.alive && t.vel > 0.6f && !t.Down && !t.hidden).ToList();
        foreach (var a in mv)
        {
            MoveSamples += dt;
            var fa = a.transform.forward; fa.y = 0; fa.Normalize();
            HGTribute ahead = null;
            bool fighting = g.FightNear(a.transform.position, 5);
            foreach (var b in mv)
            {
                if (b == a || b == a.target || b.target == a) continue;
                var off = b.transform.position - a.transform.position; off.y = 0; float m = off.magnitude;
                if (m < 0.4f || m > 3.2f) continue;
                var fb = b.transform.forward; fb.y = 0;
                if (Vector3.Dot(fa, fb.normalized) < 0.6f) continue;
                float along = Vector3.Dot(off, fa); if (along < 0.35f) continue;
                float lat = (off - fa * along).magnitude; if (lat > 1.0f) continue;
                ahead = b; break;
            }
            if (ahead == null || fighting) continue;
            FileSamples += dt;
            bool grp = a.alliance != null && ahead.alliance == a.alliance;
            if (grp) { GroupMoveSamples += dt; GroupFileSamples += dt; }
            // troisième de la file ?
            var fb2 = ahead.transform.forward; fb2.y = 0; fb2.Normalize();
            foreach (var c in mv)
            {
                if (c == a || c == ahead) continue;
                var off = c.transform.position - ahead.transform.position; off.y = 0; float m = off.magnitude;
                if (m < 0.4f || m > 3.2f) continue;
                float along = Vector3.Dot(off, fb2); if (along < 0.35f) continue;
                if ((off - fb2 * along).magnitude > 1.0f) continue;
                File3Samples += dt; break;
            }
        }
    }
}
