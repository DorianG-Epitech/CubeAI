using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

/// Boucle 24/7 pour le live TikTok vertical 9:16 :
/// Lobby (inscriptions !join) → Partie (caméra auto, cadeaux = sponsors, likes/votes) → Victoire + Hall of Fame → Lobby.
public class HGLive : MonoBehaviour
{
    public static bool PendingLiveMode;
    public enum LivePhase { Lobby, Match, Victory }

    public LivePhase Phase { get; private set; } = LivePhase.Lobby;
    public HGGame Game { get; private set; }
    public HGLiveConfig Config { get; private set; }
    public HGLiveDirector Director { get; private set; }
    public HGLiveBridge Bridge { get; private set; }
    public HGLiveUI UI { get; private set; }

    public float PhaseTimer { get; private set; }
    public int MatchNumber { get; private set; }
    public HGTribute LastWinner { get; private set; }
    public bool SimEnabled { get; set; }
    public bool LiveSmoke { get; private set; }
    public int LikesMeter { get; private set; }
    public int TotalJoins { get; private set; }
    public int TotalGifts { get; private set; }

    // Vote des spectateurs pour le prochain événement des Juges
    public bool VoteOpen { get; private set; }
    public float VoteTimer { get; private set; }
    public int VoteFeast, VoteFire, VoteFog;
    readonly HashSet<string> voters = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    // Inscriptions spectateurs
    public class ViewerJoin { public string handle; public int district; public HGArchetype? arch; }
    public readonly List<ViewerJoin> CurrentViewers = new List<ViewerJoin>();
    readonly List<ViewerJoin> nextMatchQueue = new List<ViewerJoin>();
    readonly Dictionary<string, float> userCooldown = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);

    // Bandeau & toasts live
    public string AlertTitle = "", AlertSub = "";
    public Color AlertColor = new Color(1f, 0.82f, 0.25f);
    public float AlertTimer;
    public readonly List<string> LiveFeed = new List<string>();

    // Simulateur hors-ligne + smoke test live
    float nextSimT, nextVoteOpenT, fpsAccum;
    int fpsFrames;
    public float AvgFps { get; private set; } = 60f;
    int smokeGamesTarget = 3, smokeGamesDone;
    bool shotLobby, shotCombat, shotSponsor, shotVictory;
    string smokeShotDir = "/workspace/cubeai/smoke/hg/v070/";
    readonly List<string> smokeReport = new List<string>();
    float smokeStartMemMb;
    static readonly string[] FakeUsers = { "lucas_94", "ines_tv", "enzo_gg", "chloe_bzh", "theo_44", "maya_off", "hugo_fps", "lea_kpop", "nathan_x", "camille_r", "sacha_01", "zoe_live", "max_pro", "nina_dz", "tom_bzh", "clara_v", "adam_69", "jade_yt", "youssef_m", "manon_l", "paul_35", "sarah_k", "leo_porto", "amelie_s" };
    int fakeIdx;

    public void Attach(HGGame g)
    {
        Game = g;
        Config = HGLiveConfig.Load();
        var args = Environment.GetCommandLineArgs();
        LiveSmoke = args.Contains("-hgLiveSmoke");
        SimEnabled = Config.offlineSimulator || LiveSmoke || args.Contains("-hgLiveSim");
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-hgLivePort" && int.TryParse(args[i + 1], out var p)) Config.udpPort = p;

        if (LiveSmoke)
        {
            Directory.CreateDirectory(smokeShotDir);
            HGSmoke.Hook();
            Screen.SetResolution(1080, 1920, false);
            Config.lobbySeconds = 5f;
            Config.victorySeconds = 3f;
            Config.matchSpeed = 8f;
            smokeStartMemMb = GC.GetTotalMemory(false) / (1024f * 1024f);
        }
        else
        {
            Screen.SetResolution(1080, 1920, false);
        }

        Director = gameObject.AddComponent<HGLiveDirector>();
        Director.Init(Game, this);
        UI = gameObject.AddComponent<HGLiveUI>();
        UI.Init(Game, this, Director);

        Bridge = new HGLiveBridge(Config.udpPort);
        Bridge.Start();

        Game.OnDeathEvent += OnDeath;
        Game.OnMatchEndEvent += OnMatchEnd;
        Game.OnSponsorEvent += OnSponsor;
        Game.OnJudgesEvent += OnJudges;

        StartLobby();
    }

    void OnDestroy()
    {
        Bridge?.Dispose();
    }

    void StartLobby()
    {
        MatchNumber++;
        Phase = LivePhase.Lobby;
        PhaseTimer = Config.lobbySeconds;
        LastWinner = null;
        CurrentViewers.Clear();
        LiveFeed.Clear();
        VoteOpen = false;
        ResetMatchCounters();

        // Nettoyage mémoire entre parties (24/7)
        if (MatchNumber > 1)
        {
            Resources.UnloadUnusedAssets();
            GC.Collect();
        }

        HGBiome nextBiome = (HGBiome)((MatchNumber - 1) % 5);
        Time.timeScale = 1f;
        Game.NewMatch(nextBiome);
        Game.running = false; // figé sur les plateformes pendant le lobby
        Game.countdown = 5f;

        // Applique les spectateurs inscrits en file d'attente pendant la partie précédente
        var queued = new List<ViewerJoin>(nextMatchQueue);
        nextMatchQueue.Clear();
        foreach (var q in queued) AssignViewerToLobby(q);

        PushFeed($"Lobby #{MatchNumber} ouvert — Arène : {Game.biome.nom}");
        ShowAlert($"LOBBY #{MatchNumber} — {Game.biome.nom.ToUpper()}", "Commente !join pour entrer dans l'arène !", new Color(0.25f, 0.85f, 1f), 5f);
        nextSimT = Time.unscaledTime + 0.4f;
    }

    void ResetMatchCounters()
    {
        HGTribute.MoveSamples = HGTribute.FileSamples = HGTribute.File3Samples = 0;
        HGTribute.EngageTotal = HGTribute.EngageBad = HGTribute.EngageNecessaryLow = 0;
        HGTribute.IdleNearFight = 0; HGTribute.Repositions = 0; HGTribute.RunAnimFrames = 0;
        Array.Clear(HGTribute.OddsHist, 0, HGTribute.OddsHist.Length);
    }

    void StartMatch()
    {
        Phase = LivePhase.Match;
        Game.running = true;
        Game.Speed = Config.matchSpeed;
        nextVoteOpenT = Time.unscaledTime + (LiveSmoke ? 6f : 75f);
        PushFeed($"Départ de la partie #{MatchNumber} ({CurrentViewers.Count} spectateurs, {24 - CurrentViewers.Count} bots)");
        ShowAlert("GONG ! C'EST PARTI !", $"{CurrentViewers.Count} spectateurs dans l'arène {Game.biome.nom}", new Color(1f, 0.78f, 0.2f), 4f);
    }

    void OnMatchEnd(HGTribute winner)
    {
        if (Phase == LivePhase.Victory) return;
        Phase = LivePhase.Victory;
        PhaseTimer = Config.victorySeconds;
        LastWinner = winner;
        Time.timeScale = 1f;

        HGLiveHallOfFame.RecordMatch(Game.tributes, winner);
        string wName = winner ? winner.tName : "?";
        ShowAlert($"VAINQUEUR : {wName}", $"District {winner?.district} · {winner?.kills} kills · {Game.biome.nom}", new Color(1f, 0.85f, 0.2f), Config.victorySeconds);
        PushFeed($"{wName} remporte la partie #{MatchNumber} ({winner?.kills} kills) !");

        // Métriques par partie pour le suivi 24/7
        int combat = Game.Placements.Count(p => p.rank > 1 && !string.IsNullOrEmpty(p.killer));
        int dead = Game.Placements.Count(p => p.rank > 1);
        float filePct = HGTribute.MoveSamples > 0 ? 100f * HGTribute.FileSamples / HGTribute.MoveSamples : 0;
        float badPct = HGTribute.EngageTotal > 0 ? 100f * HGTribute.EngageBad / HGTribute.EngageTotal : 0;
        float memMb = GC.GetTotalMemory(false) / (1024f * 1024f);
        string line = $"[HGLIVE] PARTIE #{MatchNumber} biome={Game.biome.id} vainqueur={wName} durée={Game.time:0}s combat={combat}/{dead}({(dead > 0 ? 100f * combat / dead : 0):0}%) file={filePct:0.0}% badOdds={HGTribute.EngageBad}/{HGTribute.EngageTotal}({badPct:0.0}%) idle={HGTribute.IdleNearFight:0.00}s joins={CurrentViewers.Count} mem={memMb:0.0}Mo fps={AvgFps:0}";
        Debug.Log(line);
        smokeReport.Add(line);

        if (LiveSmoke)
        {
            smokeGamesDone++;
            if (!shotVictory) { shotVictory = true; StartCoroutine(CaptureAfter("v070_04_live_victory_hof", 0.6f)); }
        }
    }

    System.Collections.IEnumerator CaptureAfter(string name, float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        ScreenCapture.CaptureScreenshot(smokeShotDir + name + ".png");
        Debug.Log("[HGLIVE] capture " + name);
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        fpsAccum += dt; fpsFrames++;
        if (fpsAccum >= 1f) { AvgFps = fpsFrames / fpsAccum; fpsAccum = 0; fpsFrames = 0; }
        if (AlertTimer > 0) AlertTimer -= dt;

        // Raccourcis clavier (test / contrôle régie)
        if (Input.GetKeyDown(KeyCode.F9)) { SimEnabled = !SimEnabled; ShowAlert(SimEnabled ? "SIMULATEUR ACTIVÉ" : "SIMULATEUR COUPÉ", "Mode test hors-ligne", Color.cyan, 2.5f); }
        if (Input.GetKeyDown(KeyCode.M)) HGAudio.Ensure().ToggleMute();
        if (Input.GetKeyDown(KeyCode.J)) HandleChat(NextFakeUser(), "!join");
        if (Input.GetKeyDown(KeyCode.G)) HandleGift(NextFakeUser(), "Rose", 5, 1);
        if (Input.GetKeyDown(KeyCode.H)) HandleGift(NextFakeUser(), "Galaxy", 120, 1);
        if (Input.GetKeyDown(KeyCode.L)) HandleLike(NextFakeUser(), 100);
        if (Input.GetKeyDown(KeyCode.V)) OpenVote();
        if (Input.GetKeyDown(KeyCode.N) && Phase == LivePhase.Lobby) PhaseTimer = 0.1f;

        // Vide la file des événements reçus du pont UDP TikTok
        int guard = 0;
        while (Bridge != null && guard++ < 32 && Bridge.TryDequeue(out var ev))
            ProcessEvent(ev);

        // Simulateur hors-ligne
        if (SimEnabled && Time.unscaledTime >= nextSimT) TickSimulator();

        // Machine à états de la boucle 24/7
        if (Phase == LivePhase.Lobby)
        {
            PhaseTimer -= dt;
            if (LiveSmoke && !shotLobby && PhaseTimer < Config.lobbySeconds - 2.2f)
            {
                shotLobby = true;
                StartCoroutine(CaptureAfter("v070_01_live_lobby", 0.1f));
            }
            if (PhaseTimer <= 0) StartMatch();
        }
        else if (Phase == LivePhase.Match)
        {
            if (VoteOpen)
            {
                VoteTimer -= dt;
                if (VoteTimer <= 0) CloseVote();
            }
            else if (Time.unscaledTime >= nextVoteOpenT && Game.alive > 4)
            {
                OpenVote();
                nextVoteOpenT = Time.unscaledTime + (LiveSmoke ? 25f : 110f);
            }
            if (LiveSmoke && !shotCombat && Game.time > 20f && Game.FightNear(Director.CurrentFocus ? Director.CurrentFocus.transform.position : Vector3.zero, 12f))
            {
                shotCombat = true;
                StartCoroutine(CaptureAfter("v070_02_live_combat_director", 0.1f));
            }
        }
        else if (Phase == LivePhase.Victory)
        {
            PhaseTimer -= dt;
            if (PhaseTimer <= 0)
            {
                if (LiveSmoke && smokeGamesDone >= smokeGamesTarget) FinishLiveSmoke();
                else StartLobby();
            }
        }
    }

    void FinishLiveSmoke()
    {
        float endMemMb = GC.GetTotalMemory(true) / (1024f * 1024f);
        HGSmoke.Check("live : >= 3 parties consécutives jouées", smokeGamesDone >= 3, $"{smokeGamesDone} parties");
        HGSmoke.Check("live : inscriptions !join traitées", TotalJoins >= 10, $"{TotalJoins} joins");
        HGSmoke.Check("live : cadeaux sponsors traités", TotalGifts >= 3, $"{TotalGifts} cadeaux");
        HGSmoke.Check("live : Hall of Fame persisté", HGLiveHallOfFame.Data.totalGames >= 3, $"{HGLiveHallOfFame.Data.totalGames} parties, {HGLiveHallOfFame.Data.entries.Count} entrées");
        HGSmoke.Check("live : pas de fuite mémoire majeure (< +80 Mo)", endMemMb - smokeStartMemMb < 80f, $"début {smokeStartMemMb:0.0} Mo → fin {endMemMb:0.0} Mo");
        HGSmoke.Check("live : aucune erreur console", HGSmoke.errors == 0, HGSmoke.errors + " erreurs");
        Debug.Log($"[HGLIVE] SMOKE TERMINÉ {HGSmoke.pass} PASS / {HGSmoke.fail} FAIL — mem {smokeStartMemMb:0.0}→{endMemMb:0.0} Mo, fps {AvgFps:0}");
        Application.Quit(HGSmoke.fail == 0 ? 0 : 1);
    }

    void ProcessEvent(HGLiveEvent ev)
    {
        string user = SanitizeUser(ev.user);
        switch (ev.type)
        {
            case "chat": HandleChat(user, ev.comment ?? ""); break;
            case "gift": HandleGift(user, ev.giftName ?? "Cadeau", Mathf.Max(1, ev.diamonds), Mathf.Max(1, ev.count)); break;
            case "like": HandleLike(user, Mathf.Max(1, ev.count)); break;
            case "follow": HandleFollow(user); break;
            case "share": HandleShare(user); break;
        }
    }

    public static string SanitizeUser(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "@anonyme";
        raw = raw.Trim().TrimStart('@');
        var sb = new StringBuilder(17);
        sb.Append('@');
        foreach (char c in raw)
        {
            if (sb.Length >= 16) break;
            if (char.IsLetterOrDigit(c) || c == '_' || c == '.' || c == '-') sb.Append(c);
        }
        return sb.Length <= 1 ? "@spectateur" : sb.ToString();
    }

    bool RateLimited(string user, float sec = 1.5f)
    {
        if (userCooldown.TryGetValue(user, out var last) && Time.unscaledTime - last < sec) return true;
        userCooldown[user] = Time.unscaledTime;
        return false;
    }

    public void HandleChat(string user, string comment)
    {
        if (string.IsNullOrWhiteSpace(comment)) return;
        string txt = comment.Trim();
        if (txt.StartsWith("!join", StringComparison.OrdinalIgnoreCase))
        {
            if (RateLimited(user, 2f)) return;
            var parts = txt.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            int dist = 0; HGArchetype? arch = null;
            for (int i = 1; i < parts.Length; i++)
            {
                if (int.TryParse(parts[i], out var d) && d >= 1 && d <= 12) dist = d;
                else
                {
                    string p = parts[i].ToLowerInvariant();
                    if (p.StartsWith("car")) arch = HGArchetype.Carriere;
                    else if (p.StartsWith("arc") || p.StartsWith("chas") || p.StartsWith("strat")) arch = HGArchetype.Stratege;
                    else if (p.StartsWith("ass")) arch = HGArchetype.Assassin;
                    else if (p.StartsWith("soi")) arch = HGArchetype.Soigneur;
                    else if (p.StartsWith("str")) arch = HGArchetype.Stratege;
                    else if (p.StartsWith("sur")) arch = HGArchetype.Survivant;
                }
            }
            var j = new ViewerJoin { handle = user, district = dist, arch = arch };
            if (Phase == LivePhase.Lobby) AssignViewerToLobby(j);
            else
            {
                if (!nextMatchQueue.Any(x => string.Equals(x.handle, user, StringComparison.OrdinalIgnoreCase)) && nextMatchQueue.Count < 24)
                {
                    nextMatchQueue.Add(j);
                    TotalJoins++;
                    PushFeed($"{user} inscrit pour la prochaine partie !");
                }
            }
        }
        else if (txt.StartsWith("!vote", StringComparison.OrdinalIgnoreCase))
        {
            if (!VoteOpen || !voters.Add(user)) return;
            string low = txt.ToLowerInvariant();
            if (low.Contains("feu") || low.Contains("inc")) VoteFire++;
            else if (low.Contains("fest")) VoteFeast++;
            else if (low.Contains("brou")) VoteFog++;
        }
        else if (txt.StartsWith("!stats", StringComparison.OrdinalIgnoreCase))
        {
            if (RateLimited(user, 4f)) return;
            var e = HGLiveHallOfFame.Find(user);
            PushFeed(e != null ? $"Stats {user} : {e.wins} victoires, {e.kills} kills ({e.games} parties)" : $"Stats {user} : aucune partie terminée");
        }
    }

    void AssignViewerToLobby(ViewerJoin j)
    {
        if (CurrentViewers.Any(x => string.Equals(x.handle, j.handle, StringComparison.OrdinalIgnoreCase))) return;
        if (CurrentViewers.Count >= 24) return;
        var slot = Game.tributes.FirstOrDefault(t => t && !t.isViewer);
        if (!slot) return;
        slot.isViewer = true;
        slot.viewerHandle = j.handle;
        slot.tName = j.handle;
        if (j.district >= 1 && j.district <= 12) slot.district = j.district;
        if (j.arch.HasValue) { slot.arch = j.arch.Value; slot.sk = HGSkills.Roll(j.arch.Value, new System.Random(j.handle.GetHashCode())); }
        slot.gameObject.name = $"{slot.tName} (D{slot.district})";
        HGVfx.AttachRing(slot.transform, new Color(0.2f, 0.9f, 1f));
        CurrentViewers.Add(j);
        TotalJoins++;
        HGAudio.Ensure().Play("join", 0.5f);
        PushFeed($"{j.handle} rejoint l'arène (D{slot.district}) !");
    }

    public void HandleGift(string user, string giftName, int diamonds, int count)
    {
        int totalDiamonds = diamonds * count;
        int tier = totalDiamonds >= Config.tier3Diamonds ? 3 : totalDiamonds >= Config.tier2Diamonds ? 2 : 1;
        TotalGifts++;
        if (Phase != LivePhase.Match)
        {
            PushFeed($"[SPONSOR] {user} envoie {giftName} ({totalDiamonds} diam.) — merci !");
            return;
        }
        // Cible : propre tribut du donateur > tribut spectateur en détresse > tribut vivant le plus en détresse
        var target = Game.tributes.FirstOrDefault(t => t && t.alive && t.isViewer && string.Equals(t.viewerHandle, user, StringComparison.OrdinalIgnoreCase));
        if (!target) target = Game.tributes.Where(t => t && t.alive && t.isViewer).OrderBy(t => t.hp - t.thirst * 0.4f - t.hunger * 0.3f).FirstOrDefault();
        if (!target) target = Game.tributes.Where(t => t && t.alive).OrderBy(t => t.hp - t.thirst * 0.4f - t.hunger * 0.3f).FirstOrDefault();
        if (!target) return;

        Game.SpawnSponsorCrate(target, tier, user);
        string item = tier >= 3 ? "COLIS VIP (Arme + Soin max)" : tier == 2 ? "ARME + KIT" : "VIVRES + SOIN";
        ShowAlert($"[SPONSOR] SPONSOR {user}", $"{giftName} ({totalDiamonds} diam.) → {item} pour {target.tName} !", tier >= 3 ? new Color(1f, 0.82f, 0.15f) : new Color(0.35f, 0.85f, 1f), 4.5f);
        PushFeed($"[SPONSOR] {user} ({giftName}) sponsorise {target.tName} ({item}) !");
        Director.FocusMoment(target, 4f, 9f);
        if (tier >= 3 && Game.alive > 4) Game.TriggerJudgesEvent(0); // gros cadeau : déclenche aussi un festin !
        if (LiveSmoke && !shotSponsor) { shotSponsor = true; StartCoroutine(CaptureAfter("v070_03_live_sponsor_banner", 0.35f)); }
    }

    public void HandleLike(string user, int count)
    {
        LikesMeter += count;
        if (LikesMeter >= Config.likesPerEvent)
        {
            LikesMeter -= Config.likesPerEvent;
            if (Phase == LivePhase.Match && Game.alive > 2)
            {
                var target = Game.tributes.Where(t => t && t.alive).OrderBy(t => t.hp).FirstOrDefault();
                if (target) Game.SpawnSponsorCrate(target, 1, "la communauté ❤️");
                ShowAlert("OBJECTIF LIKES ATTEINT !", "Parachute communautaire largué dans l'arène !", new Color(1f, 0.35f, 0.55f), 4f);
            }
        }
    }

    public void HandleFollow(string user)
    {
        PushFeed($"Merci {user} pour le follow !");
        if (Phase == LivePhase.Match)
        {
            var t = Game.tributes.FirstOrDefault(x => x && x.alive && x.isViewer && string.Equals(x.viewerHandle, user, StringComparison.OrdinalIgnoreCase));
            if (t) t.stamina = Mathf.Min(100, t.stamina + 25);
        }
    }

    public void HandleShare(string user) => PushFeed($"Merci {user} pour le partage !");

    void OpenVote()
    {
        if (Phase != LivePhase.Match || VoteOpen) return;
        VoteOpen = true;
        VoteTimer = LiveSmoke ? 5f : 25f;
        VoteFeast = VoteFire = VoteFog = 0;
        voters.Clear();
        ShowAlert("[VOTE] VOTE DES SPECTATEURS", "Commente !vote festin · !vote feu · !vote brouillard", new Color(0.85f, 0.5f, 1f), 4f);
    }

    void CloseVote()
    {
        VoteOpen = false;
        int kind = 0; string label = "FESTIN";
        if (VoteFire > VoteFeast && VoteFire >= VoteFog) { kind = 1; label = "MUR DE FEU"; }
        else if (VoteFog > VoteFeast && VoteFog > VoteFire) { kind = 2; label = "BROUILLARD"; }
        if (VoteFeast + VoteFire + VoteFog > 0)
        {
            PushFeed($"[VOTE] Résultat du vote : {label} !");
            Game.TriggerJudgesEvent(kind);
        }
    }

    void OnDeath(HGTribute victim, HGTribute killer)
    {
        string by = killer ? $" par {killer.tName}" : $" ({victim.deathCause})";
        ShowAlert($"CANON : {victim.tName} (D{victim.district})", $"Éliminé{by} · {Game.alive} restants", new Color(1f, 0.35f, 0.3f), 3.8f);
        PushFeed($"{victim.tName} éliminé{by}");
        if (killer && killer.alive) Director.FocusMoment(killer, 3.5f, 9f);
    }

    void OnSponsor(HGTribute target, string gifter, int tier)
    {
        if (string.IsNullOrEmpty(gifter))
        {
            ShowAlert("PARACHUTE SPONSOR", $"Largué pour {target.tName} (D{target.district})", new Color(0.85f, 0.92f, 1f), 3.5f);
            Director.FocusMoment(target, 3.5f, 9.5f);
        }
    }

    void OnJudges(string what, Vector3 pos)
    {
        ShowAlert($"LES JUGES : {what.ToUpper()}", "L'arène réagit !", new Color(1f, 0.55f, 0.15f), 4f);
        Director.FocusWorldPoint(pos, 3.5f, 18f);
    }

    void ShowAlert(string title, string sub, Color col, float dur)
    {
        AlertTitle = title; AlertSub = sub; AlertColor = col; AlertTimer = dur;
    }

    void PushFeed(string line)
    {
        LiveFeed.Insert(0, line);
        if (LiveFeed.Count > 12) LiveFeed.RemoveAt(LiveFeed.Count - 1);
    }

    string NextFakeUser() => "@" + FakeUsers[fakeIdx++ % FakeUsers.Length];

    void TickSimulator()
    {
        if (Phase == LivePhase.Lobby)
        {
            nextSimT = Time.unscaledTime + (LiveSmoke ? 0.25f : 2.2f);
            if (CurrentViewers.Count < 14) HandleChat(NextFakeUser(), "!join");
        }
        else if (Phase == LivePhase.Match)
        {
            nextSimT = Time.unscaledTime + (LiveSmoke ? 1.8f : 12f);
            float r = UnityEngine.Random.value;
            if (VoteOpen && r < 0.55f)
            {
                string[] opts = { "!vote festin", "!vote feu", "!vote brouillard" };
                HandleChat(NextFakeUser(), opts[UnityEngine.Random.Range(0, opts.Length)]);
            }
            else if (r < 0.45f)
            {
                int roll = UnityEngine.Random.Range(0, 10);
                if (roll >= 8) HandleGift(NextFakeUser(), "Galaxy", 120, 1);
                else if (roll >= 4) HandleGift(NextFakeUser(), "Doughnut", 30, 1);
                else HandleGift(NextFakeUser(), "Rose", 5, 1);
            }
            else if (r < 0.8f) HandleLike(NextFakeUser(), UnityEngine.Random.Range(25, 90));
            else HandleFollow(NextFakeUser());
        }
        else nextSimT = Time.unscaledTime + 1f;
    }
}
