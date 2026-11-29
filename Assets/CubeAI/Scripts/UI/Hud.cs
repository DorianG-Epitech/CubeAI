using System.Linq;
using UnityEngine;

/// Interface : viseur, invites d'interaction, vie, barre d'objets, bulles de dialogue, fenêtre de dialogue, aide, menu debug.
public class Hud : MonoBehaviour
{
    public static Hud I;
    public static bool ShowHelp = true;
    static float flashUntil;
    GUIStyle label, small, bubble, box, title, rich, button;
    Texture2D white;
    public static void Flash() { flashUntil = Time.time + 0.25f; }
    static readonly System.Collections.Generic.List<(Vector3 p, string t, float until)> floats = new System.Collections.Generic.List<(Vector3, string, float)>();
    /// Texte flottant (cris d'animaux, sons...).
    public static void Float(Vector3 p, string t) { floats.Add((p, t, Time.time + 2.5f)); if (floats.Count > 30) floats.RemoveAt(0); }
    public static bool ShowInspect;

    void Awake() { I = this; }

    void Styles()
    {
        if (label != null) return;
        white = Texture2D.whiteTexture;
        label = new GUIStyle(GUI.skin.label) { fontSize = 16, richText = true }; label.normal.textColor = Color.white;
        small = new GUIStyle(label) { fontSize = 12 };
        rich = new GUIStyle(label) { fontSize = 13, wordWrap = true };
        title = new GUIStyle(label) { fontSize = 18, fontStyle = FontStyle.Bold };
        bubble = new GUIStyle(GUI.skin.box) { fontSize = 13, wordWrap = true, alignment = TextAnchor.MiddleCenter, richText = true };
        bubble.normal.textColor = Color.black; bubble.normal.background = MakeTex(new Color(1, 1, 1, 0.92f));
        box = new GUIStyle(GUI.skin.box); box.normal.background = MakeTex(new Color(0, 0, 0, 0.72f));
        button = new GUIStyle(GUI.skin.button) { fontSize = 14, alignment = TextAnchor.MiddleLeft, wordWrap = true };
    }
    public static Texture2D MakeTex(Color c) { var t = new Texture2D(1, 1); t.SetPixel(0, 0, c); t.Apply(); return t; }
    public GUIStyle Box { get { Styles(); return box; } }
    public GUIStyle Rich { get { Styles(); return rich; } }
    public GUIStyle Small { get { Styles(); return small; } }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.F1)) ShowHelp = !ShowHelp;
        if (Input.GetKeyDown(KeyCode.M)) PlayerCtl.MenuOpen = !PlayerCtl.MenuOpen;
        if (Input.GetKeyDown(KeyCode.N)) DayNight.SetHour(DayNight.IsNight ? 8f : 21.5f);
        if (Input.GetKeyDown(KeyCode.T)) DayNight.Speed = DayNight.Speed < 2 ? 10 : DayNight.Speed < 20 ? 60 : 1;
        if (Input.GetKeyDown(KeyCode.F5)) SaveLoad.Save();
        if (Input.GetKeyDown(KeyCode.F9)) SaveLoad.Load();
        if (Input.GetKeyDown(KeyCode.P)) StateSearch.UsePriority = !StateSearch.UsePriority;
        if (Input.GetKeyDown(KeyCode.O)) StateSearch.UseSelection = !StateSearch.UseSelection;
        if (Input.GetKeyDown(KeyCode.K)) { Npc.ModelMode = !Npc.ModelMode; foreach (var n in Npc.All) n.ApplyModelMode(); GameLog.Add(Npc.ModelMode ? "PNJ : humanoïdes Quaternius" : "PNJ : cubes"); }
        if (Input.GetKeyDown(KeyCode.F7)) WorldBuilder.ToggleRoofs();
        if (Input.GetKeyDown(KeyCode.I)) ShowInspect = !ShowInspect;
    }

    void OnGUI()
    {
        Styles();
        var p = PlayerCtl.I;
        var cam = Camera.main;
        float W = Screen.width, H = Screen.height;
        if (Time.time < flashUntil) { GUI.color = new Color(1, 0, 0, 0.25f); GUI.DrawTexture(new Rect(0, 0, W, H), white); GUI.color = Color.white; }

        // panneaux et bulles au-dessus des têtes
        foreach (var s in WorldBuilder.Signs) WorldLabel(cam, s.pos, s.text, 30, small, true);
        foreach (var n in Npc.All)
        {
            if (!n || !n.gameObject.activeInHierarchy) continue;
            var head = n.Eye + Vector3.up * 0.75f;
            float d = Vector3.Distance(cam.transform.position, head);
            if (d > 32) continue;
            var sp = cam.WorldToScreenPoint(head);
            if (sp.z < 0) continue;
            var y = H - sp.y;
            var hpTxt = n.dead ? " [mort]" : n.health < n.maxHealth ? $" ({n.health:0} PV)" : "";
            var nameRect = new Rect(sp.x - 90, y - 4, 180, 20);
            GUI.Label(nameRect, $"<b>{n.displayName}</b>{hpTxt}", Center(small));
            var sp2 = n.Speech;
            if (sp2 != null)
            {
                var size = bubble.CalcHeight(new GUIContent(sp2), 220);
                GUI.Box(new Rect(sp.x - 110, y - 10 - size - 4, 220, size + 6), sp2, bubble);
            }
        }
        floats.RemoveAll(f => Time.time > f.until);
        foreach (var f in floats)
        {
            var sp = cam.WorldToScreenPoint(f.p); if (sp.z < 0 || sp.z > 30) continue;
            GUI.Label(new Rect(sp.x - 80, H - sp.y - 10, 160, 22), $"<i>{f.t}</i>", Center(small));
        }
        if (p && p.Bubbled != null) GUI.Box(new Rect(W / 2 - 100, H - 190, 200, 28), "Toi : " + p.Bubbled, bubble);

        if (!p) return;
        // viseur + invite
        GUI.Label(new Rect(W / 2 - 10, H / 2 - 12, 20, 24), "+", Center(title));
        if (!string.IsNullOrEmpty(p.prompt)) GUI.Label(new Rect(W / 2 - 300, H / 2 + 26, 600, 24), p.prompt, Center(label));
        // vie
        GUI.Box(new Rect(20, H - 46, 220, 22), "", box);
        GUI.color = new Color(0.85f, 0.15f, 0.15f); GUI.DrawTexture(new Rect(23, H - 43, 214 * Mathf.Clamp01(p.health / 100f), 16), white); GUI.color = Color.white;
        GUI.Label(new Rect(28, H - 46, 220, 22), $"PV {p.health:0}" + (p.crouching ? "  (accroupi)" : p.running ? "  (course)" : ""), small);
        if (!p.alive) GUI.Label(new Rect(0, H / 2 - 60, W, 40), "<b>Tu es mort... réapparition</b>", Center(title));
        // barre d'objets
        float bw = 92;
        for (int i = 0; i < 6; i++)
        {
            var r = new Rect(W / 2 - 3 * bw + i * bw, H - 52, bw - 4, 40);
            GUI.Box(r, "", box);
            if (i == p.sel) { GUI.color = new Color(1, 0.85f, 0.2f); GUI.DrawTexture(new Rect(r.x, r.y, r.width, 3), white); GUI.color = Color.white; }
            GUI.Label(new Rect(r.x + 4, r.y + 2, r.width - 6, r.height), $"<b>{i + 1}</b> {(p.slots[i] ? p.slots[i].label : "")}", small);
        }
        // horloge
        GUI.Label(new Rect(W / 2 - 300, 6, 600, 24), $"{Calendar.DateFr} – {DayNight.Clock} {(DayNight.IsNight ? "(nuit)" : "(jour)")} – {Weather.Fr(Weather.State)}, {Calendar.Temperature:0}°C – vitesse x{DayNight.Speed:0}", Center(label));
        var rep = Rumors.PlayerReputation;
        GUI.Label(new Rect(250, H - 46, 420, 22), $"Bourse : <b>{p.money}</b> sous · Réputation : <b>{Rumors.ReputationFr(rep)}</b> ({rep:0})" + (p.wanted > 0 ? " · <color=#ff6060><b>RECHERCHÉ</b></color>" : ""), small);
        // journal
        var lines = GameLog.Lines.Skip(Mathf.Max(0, GameLog.Lines.Count - 7)).Select(l => l.msg);
        GUI.Label(new Rect(W - 470, H - 210, 460, 150), string.Join("\n", lines), small);

        if (ShowInspect) InspectPanel.Draw(box, rich);
        if (p.dialogNpc) DrawDialog(p);
        if (ShowHelp) DrawHelp();
        if (PlayerCtl.MenuOpen) DrawMenu();
    }

    static GUIStyle Center(GUIStyle s) => new GUIStyle(s) { alignment = TextAnchor.MiddleCenter };

    void WorldLabel(Camera cam, Vector3 pos, string text, float maxDist, GUIStyle st, bool boxed)
    {
        if (Vector3.Distance(cam.transform.position, pos) > maxDist) return;
        var sp = cam.WorldToScreenPoint(pos); if (sp.z < 0) return;
        var r = new Rect(sp.x - 130, Screen.height - sp.y - 10, 260, 20);
        if (boxed) GUI.Box(r, "", box);
        GUI.Label(r, text, Center(st));
    }

    void DrawDialog(PlayerCtl p)
    {
        var n = p.dialogNpc;
        float w = 640, h = 150 + p.options.Count * 30 + 40;
        var r = new Rect(Screen.width / 2 - w / 2, Screen.height - h - 70, w, h);
        GUI.Box(r, "", box);
        var m = n.PlayerMem;
        GUI.Label(new Rect(r.x + 12, r.y + 8, w - 24, 26), $"<b>{n.displayName}</b> <size=12>({n.pers.Mbti}, {n.MoodFr})  relation {m.relation:0} · agressions {m.aggressions} · cadeaux {m.gifts} · comportement : {n.behavior}</size>", label);
        GUI.Label(new Rect(r.x + 12, r.y + 36, w - 24, 100), p.dialogText, rich);
        float y = r.y + 140;
        for (int i = 0; i < p.options.Count; i++)
        {
            if (GUI.Button(new Rect(r.x + 12, y, w - 24, 26), $"{i + 1}. {p.options[i].text}", button)) p.Choose(p.options[i].id);
            y += 30;
        }
        GUI.SetNextControlName("free");
        p.freeText = GUI.TextField(new Rect(r.x + 12, y + 4, w - 120, 26), p.freeText);
        if (GUI.Button(new Rect(r.x + w - 102, y + 4, 90, 26), "Dire") || (Event.current.isKey && Event.current.keyCode == KeyCode.Return && GUI.GetNameOfFocusedControl() == "free")) p.SayFree(p.freeText);
    }

    void DrawHelp()
    {
        var r = new Rect(10, 40, 340, 380);
        GUI.Box(r, "", box);
        GUI.Label(new Rect(r.x + 10, r.y + 6, r.width - 20, r.height - 10),
            "<b>CubeAI – commandes</b>  (F1 masquer)\n" +
            "ZQSD/WASD bouger · Maj courir · Espace sauter\nCtrl/C s'accroupir · souris regarder\n" +
            "E parler / ramasser · F donner l'objet tenu\nClic G attaquer (arc = tirer) · Clic D lancer\nG lâcher · 1-6 / molette choisir · H crier\n" +
            "\n<b>Debug IA</b>\nTab overlay · F2 cônes de perception · F3 chemins\nF4 étiquettes · F6 page du panneau · V choisir le PNJ visé\n[ ] PNJ précédent/suivant · P priorité A* · O sélection d'actions\n" +
            "F5 sauvegarder · F9 charger (actions instantanées)\nN jour/nuit · T vitesse du temps · M menu scénarios\n<b>v2</b> I fiche du PNJ (personnalité, famille...)\nK humanoïdes/cubes · F7 toits · J vêtements de noble", small);
    }

    Vector2 menuScroll;
    void DrawMenu()
    {
        var r = new Rect(Screen.width / 2 - 220, 50, 440, 680);
        GUI.Box(r, "", box);
        GUI.Label(new Rect(r.x + 10, r.y + 6, 400, 24), "<b>Menu scénarios (M pour fermer)</b>", label);
        float y = r.y + 36;
        bool B(string t) { var res = GUI.Button(new Rect(r.x + 10, y, r.width - 20, 28), t, button); y += 32; return res; }
        if (B(DayNight.IsNight ? "Passer au jour (8h)" : "Passer à la nuit (21h30)")) DayNight.SetHour(DayNight.IsNight ? 8f : 21.5f);
        if (B($"Vitesse du temps : x{DayNight.Speed:0} (changer)")) DayNight.Speed = DayNight.Speed < 2 ? 10 : DayNight.Speed < 20 ? 60 : 1;
        if (B($"Priorité des actions A* : {(StateSearch.UsePriority ? "ON" : "OFF")}")) StateSearch.UsePriority = !StateSearch.UsePriority;
        if (B($"Sélection d'actions : {(StateSearch.UseSelection ? "ON" : "OFF")}")) StateSearch.UseSelection = !StateSearch.UseSelection;
        if (B("Scénario slide 38 : Hana lâche son bol puis va se coucher")) Scenarios.DroppedBowl();
        if (B("Comparaison KCD1/KCD2 : alerte (interrompre les deux assis)")) Scenarios.AlarmComparison();
        if (B("Jan a très faim (100 %)")) Scenarios.Hungry();
        if (B("Faire venir les bandits")) WorldBuilder.SpawnBandits();
        if (B($"Météo : {Weather.Fr(Weather.State)} (changer)")) { var all = new[] { "soleil", "nuages", "pluie", "orage", "brouillard", "neige" }; Weather.Set(all[(System.Array.IndexOf(all, Weather.State) + 1) % all.Length]); }
        if (B($"Saison : {Calendar.SeasonFr} (passer à la suivante)")) { DayNight.Day += 3 - (DayNight.Day - 1) % 3; }
        if (B("Ressusciter tous les villageois")) WorldBuilder.ResurrectAll();
        if (B($"Vie du village (besoins, familles...) : {(Life.Enabled ? "ON" : "OFF")}")) Life.Enabled = !Life.Enabled;
        if (B("Sauvegarder (F5)")) SaveLoad.Save();
        if (B("Charger (F9) – recherche instantanée")) SaveLoad.Load();
        if (B("Réinitialiser les statistiques de recherche")) { var s = StateSearch.Stats; s.requests = s.immediate = s.failures = s.fallbacks = s.searches = s.maxSelected = s.maxSteps = 0; s.sumSelected = s.sumSteps = 0; }
        if (B("Fermer")) PlayerCtl.MenuOpen = false;
    }
}
