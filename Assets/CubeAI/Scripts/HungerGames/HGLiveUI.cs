using System.Linq;
using UnityEngine;

/// Interface verticale 9:16 (1080×1920) conçue pour un live TikTok :
/// gros noms lisibles sur téléphone, zone de chat TikTok dégagée en bas,
/// lobby !join, bandeau dramatique, classement, votes/likes, victoire + Hall of Fame.
public class HGLiveUI : MonoBehaviour
{
    HGGame game;
    HGLive live;
    HGLiveDirector director;
    GUIStyle stTitle, stBig, stMed, stSmall, stCenter, stBub;

    public void Init(HGGame g, HGLive l, HGLiveDirector d) { game = g; live = l; director = d; }

    void EnsureStyles(float s)
    {
        if (stTitle == null)
        {
            stTitle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            stBig = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, wordWrap = true };
            stMed = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, wordWrap = true };
            stSmall = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Normal, alignment = TextAnchor.UpperLeft, wordWrap = true };
            stCenter = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            stBub = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Overflow };
        }
        stTitle.fontSize = Mathf.RoundToInt(42 * s);
        stBig.fontSize = Mathf.RoundToInt(30 * s);
        stMed.fontSize = Mathf.RoundToInt(23 * s);
        stSmall.fontSize = Mathf.RoundToInt(19 * s);
        stCenter.fontSize = Mathf.RoundToInt(24 * s);
        stTitle.normal.textColor = Color.white;
        stBig.normal.textColor = Color.white;
        stMed.normal.textColor = new Color(0.95f, 0.96f, 1f);
        stSmall.normal.textColor = new Color(0.86f, 0.89f, 0.96f);
        stCenter.normal.textColor = Color.white;
    }

    static void Box(Rect r, Color bg, Color accent)
    {
        var old = GUI.color;
        GUI.color = bg; GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = accent; GUI.DrawTexture(new Rect(r.x, r.y, r.width, Mathf.Max(3f, r.height * 0.03f)), Texture2D.whiteTexture);
        GUI.color = old;
    }

    void OnGUI()
    {
        if (!game || !live) return;
        float W = Screen.width, H = Screen.height;
        float s = Mathf.Min(W / 1080f, H / 1920f);
        EnsureStyles(s);

        if (live.Phase == HGLive.LivePhase.Match) DrawOverheadNames(s);

        // Barre supérieure (toujours visible)
        DrawTopBar(W, s);

        if (live.Phase == HGLive.LivePhase.Lobby) DrawLobby(W, H, s);
        else if (live.Phase == HGLive.LivePhase.Match) DrawMatchHud(W, H, s);
        else DrawVictory(W, H, s);
    }

    void DrawTopBar(float W, float s)
    {
        float pad = 20 * s, barH = 112 * s;
        Box(new Rect(pad, pad, W - pad * 2, barH), new Color(0.05f, 0.06f, 0.1f, 0.86f), new Color(1f, 0.25f, 0.35f, 0.95f));
        stBig.normal.textColor = new Color(1f, 0.86f, 0.3f);
        GUI.Label(new Rect(pad + 18 * s, pad + 10 * s, W * 0.6f, 40 * s), $"HUNGER GAMES LIVE #{live.MatchNumber}", stBig);
        stBig.normal.textColor = Color.white;

        string status = live.Bridge != null && live.Bridge.Connected ? "● TIKTOK LIVE" : live.SimEnabled ? "● SIMU LIVE" : "○ HORS-LIGNE";
        stMed.alignment = TextAnchor.MiddleRight;
        stMed.normal.textColor = live.Bridge != null && live.Bridge.Connected ? new Color(0.3f, 1f, 0.45f) : new Color(1f, 0.82f, 0.3f);
        GUI.Label(new Rect(W - pad - 300 * s, pad + 12 * s, 280 * s, 36 * s), status, stMed);
        stMed.alignment = TextAnchor.MiddleLeft;
        stMed.normal.textColor = Color.white;

        string sub = live.Phase == HGLive.LivePhase.Lobby
            ? $"Arène : {game.biome.nom}  ·  Inscrits : {live.CurrentViewers.Count}/24  ·  Départ : {Mathf.CeilToInt(live.PhaseTimer)} s"
            : $"Jour {game.Day} · {game.biome.nom}  ·  {game.alive}/24 EN VIE  ·  Zone {game.zoneRadius:0} m";
        GUI.Label(new Rect(pad + 18 * s, pad + 56 * s, W - pad * 2 - 36 * s, 40 * s), sub, stMed);
    }

    void DrawLobby(float W, float H, float s)
    {
        float pad = 24 * s;
        // Grand appel à l'action central
        Rect cta = new Rect(pad, 170 * s, W - pad * 2, 230 * s);
        Box(cta, new Color(0.06f, 0.09f, 0.16f, 0.9f), new Color(0.2f, 0.9f, 1f, 1f));
        stTitle.normal.textColor = new Color(0.3f, 0.95f, 1f);
        GUI.Label(new Rect(cta.x + 16 * s, cta.y + 18 * s, cta.width - 32 * s, 60 * s), "COMMENTE !join POUR JOUER !", stTitle);
        stCenter.normal.textColor = Color.white;
        GUI.Label(new Rect(cta.x + 16 * s, cta.y + 84 * s, cta.width - 32 * s, 50 * s), $"Départ automatique dans {Mathf.CeilToInt(live.PhaseTimer)} secondes", stCenter);
        stSmall.alignment = TextAnchor.MiddleCenter;
        GUI.Label(new Rect(cta.x + 16 * s, cta.y + 140 * s, cta.width - 32 * s, 70 * s), "Options : !join 1..12 (district) · !join archer / carriere / assassin\nCadeaux TikTok = Parachutes Sponsors largués dans l'arène !", stSmall);
        stSmall.alignment = TextAnchor.UpperLeft;

        // Liste des spectateurs inscrits
        Rect listR = new Rect(pad, 430 * s, W - pad * 2, 540 * s);
        Box(listR, new Color(0.05f, 0.06f, 0.1f, 0.84f), new Color(1f, 0.82f, 0.25f, 0.9f));
        GUI.Label(new Rect(listR.x + 18 * s, listR.y + 14 * s, listR.width - 36 * s, 40 * s), $"SPECTATEURS DANS L'ARÈNE ({live.CurrentViewers.Count} / 24)", stBig);
        int col = 0, row = 0;
        foreach (var v in live.CurrentViewers.Take(18))
        {
            float cx = listR.x + 20 * s + col * ((listR.width - 40 * s) * 0.5f);
            float cy = listR.y + 68 * s + row * 48 * s;
            stMed.normal.textColor = new Color(0.4f, 0.95f, 1f);
            GUI.Label(new Rect(cx, cy, (listR.width - 50 * s) * 0.5f, 40 * s), $"• {v.handle}{(v.district > 0 ? $" (D{v.district})" : "")}", stMed);
            col++; if (col >= 2) { col = 0; row++; }
        }
        stMed.normal.textColor = Color.white;

        // Légende cadeaux au-dessus de la zone chat TikTok
        DrawGiftLegend(new Rect(pad, H - 410 * s, W - pad * 2, 130 * s), s);
    }

    void DrawMatchHud(float W, float H, float s)
    {
        float pad = 20 * s;

        // Bandeau dramatique (canon, sponsor, Juges, vote)
        if (live.AlertTimer > 0 && !string.IsNullOrEmpty(live.AlertTitle))
        {
            Rect ab = new Rect(pad, 148 * s, W - pad * 2, 128 * s);
            Box(ab, new Color(0.06f, 0.06f, 0.1f, 0.92f), live.AlertColor);
            stTitle.fontSize = Mathf.RoundToInt(32 * s);
            stTitle.normal.textColor = live.AlertColor;
            GUI.Label(new Rect(ab.x + 14 * s, ab.y + 12 * s, ab.width - 28 * s, 48 * s), live.AlertTitle, stTitle);
            stCenter.normal.textColor = Color.white;
            GUI.Label(new Rect(ab.x + 14 * s, ab.y + 64 * s, ab.width - 28 * s, 50 * s), live.AlertSub, stCenter);
            stTitle.fontSize = Mathf.RoundToInt(42 * s);
        }

        // Décompte sur les plateformes
        if (game.countdown > 0)
        {
            stTitle.fontSize = Mathf.RoundToInt(96 * s);
            stTitle.normal.textColor = new Color(1f, 0.85f, 0.25f);
            GUI.Label(new Rect(0, H * 0.36f, W, 130 * s), Mathf.CeilToInt(game.countdown).ToString(), stTitle);
            stTitle.fontSize = Mathf.RoundToInt(42 * s);
        }

        // Top 5 vivants (haut gauche)
        float topY = 294 * s;
        Rect lb = new Rect(pad, topY, 410 * s, 230 * s);
        Box(lb, new Color(0.04f, 0.05f, 0.09f, 0.78f), new Color(1f, 0.82f, 0.25f, 0.85f));
        GUI.Label(new Rect(lb.x + 12 * s, lb.y + 8 * s, lb.width - 24 * s, 30 * s), "TOP SURVIVANTS", stMed);
        var topAlive = game.tributes.Where(t => t && t.alive).OrderByDescending(t => t.kills).ThenByDescending(t => t.hp).Take(5).ToList();
        for (int i = 0; i < topAlive.Count; i++)
        {
            var t = topAlive[i];
            stSmall.normal.textColor = t.isViewer ? new Color(0.35f, 0.95f, 1f) : Color.white;
            string nm = t.tName.Length > 15 ? t.tName.Substring(0, 15) + "…" : t.tName;
            GUI.Label(new Rect(lb.x + 12 * s, lb.y + (44 + i * 34) * s, lb.width - 24 * s, 32 * s), $"{i + 1}. {nm} · {t.kills}kills · {t.hp:0}PV", stSmall);
        }
        stSmall.normal.textColor = new Color(0.86f, 0.89f, 0.96f);

        // Jauge de Likes + Vote actif (haut droite)
        Rect meter = new Rect(W - pad - 410 * s, topY, 410 * s, live.VoteOpen ? 230 * s : 112 * s);
        Box(meter, new Color(0.04f, 0.05f, 0.09f, 0.78f), new Color(1f, 0.35f, 0.55f, 0.9f));
        GUI.Label(new Rect(meter.x + 12 * s, meter.y + 10 * s, meter.width - 24 * s, 32 * s), $"LIKES : {live.LikesMeter} / {live.Config.likesPerEvent}", stMed);
        float lk = Mathf.Clamp01(live.LikesMeter / (float)Mathf.Max(1, live.Config.likesPerEvent));
        var old = GUI.color;
        GUI.color = new Color(1, 1, 1, 0.16f); GUI.DrawTexture(new Rect(meter.x + 12 * s, meter.y + 52 * s, meter.width - 24 * s, 22 * s), Texture2D.whiteTexture);
        GUI.color = new Color(1f, 0.3f, 0.55f); GUI.DrawTexture(new Rect(meter.x + 12 * s, meter.y + 52 * s, (meter.width - 24 * s) * lk, 22 * s), Texture2D.whiteTexture);
        GUI.color = old;
        GUI.Label(new Rect(meter.x + 12 * s, meter.y + 78 * s, meter.width - 24 * s, 26 * s), "Objectif = Parachute communautaire", stSmall);
        if (live.VoteOpen)
        {
            GUI.Label(new Rect(meter.x + 12 * s, meter.y + 114 * s, meter.width - 24 * s, 30 * s), $"VOTE ({Mathf.CeilToInt(live.VoteTimer)}s) : !vote ...", stMed);
            GUI.Label(new Rect(meter.x + 12 * s, meter.y + 148 * s, meter.width - 24 * s, 72 * s), $"Festin : {live.VoteFeast}   ·   Feu : {live.VoteFire}\nBrouillard : {live.VoteFog}", stSmall);
        }

        // Kill feed compact (4 lignes)
        if (live.LiveFeed.Count > 0)
        {
            Rect kf = new Rect(pad, topY + 244 * s, 540 * s, 146 * s);
            Box(kf, new Color(0.04f, 0.05f, 0.09f, 0.72f), new Color(0.5f, 0.7f, 1f, 0.7f));
            for (int i = 0; i < Mathf.Min(4, live.LiveFeed.Count); i++)
                GUI.Label(new Rect(kf.x + 12 * s, kf.y + (10 + i * 32) * s, kf.width - 24 * s, 30 * s), live.LiveFeed[i], stSmall);
        }

        // Fiche du tribut suivi (placée au-dessus de la zone chat TikTok : H - 560*s)
        var f = director ? director.CurrentFocus : null;
        if (f && f.alive)
        {
            Rect card = new Rect(pad, H - 550 * s, W - pad * 2, 160 * s);
            Box(card, new Color(0.05f, 0.06f, 0.1f, 0.86f), f.isViewer ? new Color(0.25f, 0.95f, 1f) : new Color(1f, 0.82f, 0.25f));
            stBig.normal.textColor = f.isViewer ? new Color(0.35f, 0.95f, 1f) : Color.white;
            GUI.Label(new Rect(card.x + 16 * s, card.y + 12 * s, card.width - 32 * s, 40 * s), $"{f.tName}  ·  District {f.district}  ·  {f.kills} kills", stBig);
            stBig.normal.textColor = Color.white;
            string oddsTxt = f.oddsFoe != "" ? $"  ·  chances {f.odds * 100:0} % vs {f.oddsFoe}" : "";
            GUI.Label(new Rect(card.x + 16 * s, card.y + 56 * s, card.width - 32 * s, 34 * s), $"Arme : {f.weapon.name}  ·  {f.StateWord()}{oddsTxt}", stMed);
            // Barre PV
            float bw = card.width - 32 * s;
            GUI.color = new Color(1, 1, 1, 0.16f); GUI.DrawTexture(new Rect(card.x + 16 * s, card.y + 102 * s, bw, 20 * s), Texture2D.whiteTexture);
            GUI.color = Color.Lerp(new Color(0.95f, 0.2f, 0.15f), new Color(0.3f, 0.9f, 0.35f), f.hp / 100f);
            GUI.DrawTexture(new Rect(card.x + 16 * s, card.y + 102 * s, bw * Mathf.Clamp01(f.hp / 100f), 20 * s), Texture2D.whiteTexture);
            GUI.color = old;
            GUI.Label(new Rect(card.x + 16 * s, card.y + 126 * s, bw, 28 * s), $"PV {f.hp:0}  ·  Faim {f.hunger:0}  ·  Soif {f.thirst:0}  ·  But : {f.goalName}", stSmall);
        }

        // Légende compacte au-dessus de la zone de chat TikTok
        DrawGiftLegend(new Rect(pad, H - 375 * s, W - pad * 2, 108 * s), s);
    }

    void DrawGiftLegend(Rect r, float s)
    {
        Box(r, new Color(0.05f, 0.06f, 0.1f, 0.82f), new Color(0.3f, 0.9f, 0.6f, 0.9f));
        stCenter.fontSize = Mathf.RoundToInt(22 * s);
        stCenter.normal.textColor = new Color(1f, 0.9f, 0.45f);
        GUI.Label(new Rect(r.x + 12 * s, r.y + 10 * s, r.width - 24 * s, 36 * s), "Commente !join pour la prochaine partie", stCenter);
        stSmall.alignment = TextAnchor.MiddleCenter;
        GUI.Label(new Rect(r.x + 12 * s, r.y + 48 * s, r.width - 24 * s, 50 * s), $"Rose 1-{live.Config.tier2Diamonds - 1} diam. = Vivres+Soin  ·  Donut {live.Config.tier2Diamonds}+ diam. = Arme+Kit  ·  VIP {live.Config.tier3Diamonds}+ diam. = Colis VIP + Festin", stSmall);
        stSmall.alignment = TextAnchor.UpperLeft;
    }

    void DrawVictory(float W, float H, float s)
    {
        float pad = 28 * s;
        var v = live.LastWinner;
        Rect hero = new Rect(pad, 175 * s, W - pad * 2, 265 * s);
        Box(hero, new Color(0.06f, 0.07f, 0.12f, 0.92f), new Color(1f, 0.85f, 0.2f, 1f));
        stTitle.normal.textColor = new Color(1f, 0.88f, 0.25f);
        GUI.Label(new Rect(hero.x + 16 * s, hero.y + 18 * s, hero.width - 32 * s, 56 * s), "VAINQUEUR DES HUNGER GAMES", stTitle);
        stTitle.normal.textColor = v && v.isViewer ? new Color(0.35f, 0.95f, 1f) : Color.white;
        GUI.Label(new Rect(hero.x + 16 * s, hero.y + 84 * s, hero.width - 32 * s, 60 * s), v ? v.tName : "?", stTitle);
        stCenter.normal.textColor = Color.white;
        GUI.Label(new Rect(hero.x + 16 * s, hero.y + 150 * s, hero.width - 32 * s, 44 * s), v ? $"District {v.district}  ·  {v.kills} kills  ·  Arme : {v.weapon.name}" : "", stCenter);
        stSmall.alignment = TextAnchor.MiddleCenter;
        GUI.Label(new Rect(hero.x + 16 * s, hero.y + 204 * s, hero.width - 32 * s, 40 * s), $"Durée : {(int)(game.time / 60)} min {(int)game.time % 60:00} s  ·  Prochain lobby dans {Mathf.CeilToInt(live.PhaseTimer)} s", stSmall);
        stSmall.alignment = TextAnchor.UpperLeft;

        // Hall of Fame persistant
        Rect hof = new Rect(pad, 470 * s, W - pad * 2, 420 * s);
        Box(hof, new Color(0.05f, 0.06f, 0.1f, 0.88f), new Color(0.95f, 0.55f, 0.2f, 0.95f));
        GUI.Label(new Rect(hof.x + 20 * s, hof.y + 16 * s, hof.width - 40 * s, 42 * s), $"HALL OF FAME ({HGLiveHallOfFame.Data.totalGames} {(HGLiveHallOfFame.Data.totalGames > 1 ? "parties" : "partie")})", stBig);
        var top = HGLiveHallOfFame.Top(6);
        for (int i = 0; i < top.Count; i++)
        {
            var e = top[i];
            stMed.normal.textColor = e.isViewer ? new Color(0.35f, 0.95f, 1f) : Color.white;
            GUI.Label(new Rect(hof.x + 24 * s, hof.y + (72 + i * 54) * s, hof.width - 48 * s, 44 * s), $"{i + 1}. {e.name}  —  {e.wins} {(e.wins > 1 ? "victoires" : "victoire")}  ·  {e.kills} kills ({e.games} {(e.games > 1 ? "parties" : "partie")})", stMed);
        }
        stMed.normal.textColor = Color.white;
    }

    void DrawOverheadNames(float s)
    {
        var cam = Camera.main; if (!cam) return;
        var old = GUI.color;
        foreach (var t in game.tributes)
        {
            if (!t || !t.alive) continue;
            var hp = (t.head ? t.head.position : t.transform.position + Vector3.up * 1.7f) + Vector3.up * 0.45f;
            var sp = cam.WorldToScreenPoint(hp);
            if (sp.z < 1f || sp.z > 32f) continue;
            float w = 220 * s, h = 58 * s;
            float x = sp.x - w * 0.5f, y = Screen.height - sp.y - h;
            if (y < 140 * s || y > Screen.height - 560 * s) continue;
            GUI.color = new Color(0.04f, 0.05f, 0.09f, 0.8f);
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = t.isViewer ? new Color(0.25f, 0.95f, 1f) : Color.white;
            stBub.fontSize = Mathf.RoundToInt(20 * s);
            stBub.normal.textColor = t.isViewer ? new Color(0.35f, 0.95f, 1f) : Color.white;
            string nm = t.tName.Length > 14 ? t.tName.Substring(0, 14) : t.tName;
            GUI.Label(new Rect(x, y + 2 * s, w, 28 * s), $"{nm} · D{t.district}", stBub);
            GUI.color = new Color(1, 1, 1, 0.18f); GUI.DrawTexture(new Rect(x + 12 * s, y + 34 * s, w - 24 * s, 9 * s), Texture2D.whiteTexture);
            GUI.color = Color.Lerp(new Color(0.95f, 0.2f, 0.15f), new Color(0.3f, 0.9f, 0.35f), t.hp / 100f);
            GUI.DrawTexture(new Rect(x + 12 * s, y + 34 * s, (w - 24 * s) * Mathf.Clamp01(t.hp / 100f), 9 * s), Texture2D.whiteTexture);
            if (t.oddsFoe != "")
            {
                stBub.fontSize = Mathf.RoundToInt(14 * s);
                stBub.normal.textColor = t.odds < HGTribute.OddsMin ? new Color(1f, 0.55f, 0.35f) : new Color(0.65f, 1f, 0.65f);
                GUI.Label(new Rect(x, y + 43 * s, w, 16 * s), $"chances {t.odds * 100:0} %", stBub);
            }
        }
        GUI.color = old;
    }
}
