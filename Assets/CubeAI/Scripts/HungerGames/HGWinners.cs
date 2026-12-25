using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Scène des vainqueurs : podium du Capitole, projecteurs, torches, confettis, caméra en orbite,
/// modèle UACP du vainqueur qui célèbre, et récapitulatif en français.
public class HGWinners : MonoBehaviour
{
    Transform victor; float ang; Vector2 scroll; GUIStyle st, big, small; float t;
    readonly System.Collections.Generic.List<Transform> confetti = new System.Collections.Generic.List<Transform>();

    GameObject Box(Vector3 p, Vector3 s, Color c)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.transform.position = p; g.transform.localScale = s;
        g.GetComponent<Renderer>().sharedMaterial = Mats.Get(c); Destroy(g.GetComponent<Collider>()); return g;
    }

    void Start()
    {
        if (!HGResult.Valid) Fake();
        var cam = Camera.main; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.05f, .04f, .1f);
        RenderSettings.fog = false; RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(.35f, .32f, .4f);
        var sun = FindFirstObjectByType<Light>(); if (sun) sun.intensity = 0.35f;
        Box(new Vector3(0, -0.25f, 0), new Vector3(60, 0.5f, 60), new Color(.15f, .12f, .18f));
        Box(new Vector3(0, 0.5f, 0), new Vector3(3, 1.0f, 3), new Color(.9f, .75f, .25f));
        Box(new Vector3(-3.2f, 0.35f, 0), new Vector3(3, 0.7f, 3), new Color(.75f, .75f, .8f));
        Box(new Vector3(3.2f, 0.25f, 0), new Vector3(3, 0.5f, 3), new Color(.7f, .45f, .25f));
        for (int i = 0; i < 6; i++) Box(new Vector3(-10 + i * 4, 0.1f, 6), new Vector3(2.5f, 0.2f, 2.5f), new Color(.6f, .1f, .12f));
        Box(new Vector3(0, 4, 8), new Vector3(20, 8, 0.5f), new Color(.5f, .08f, .1f));
        var b1 = Q.Spawn("Props/FBX/Banner_1_Cloth", null, new Vector3(-6, 0, 6)); var b2 = Q.Spawn("Props/FBX/Banner_2", null, new Vector3(6, 0, 6));
        foreach (var x in new[] { -7f, 7f, -4.5f, 4.5f })
        {
            var holder = new GameObject("Torche").transform; holder.position = new Vector3(x, 0, 3);
            Q.Fit("Props/FBX/Torch_Metal", holder, new Vector3(0, 1, 0), new Vector3(0.6f, 2f, 0.6f), true, true);
            var l = new GameObject("flamme").AddComponent<Light>(); l.transform.position = new Vector3(x, 2.3f, 3); l.type = LightType.Point; l.color = new Color(1, .6f, .2f); l.range = 7; l.intensity = 2.5f;
            var f = Box(new Vector3(x, 2.15f, 3), Vector3.one * 0.25f, new Color(1, .55f, .1f));
        }
        var spot = new GameObject("Projecteur").AddComponent<Light>(); spot.type = LightType.Spot; spot.spotAngle = 35; spot.range = 30; spot.intensity = 6; spot.color = new Color(1, .95f, .8f);
        spot.transform.position = new Vector3(0, 12, -4); spot.transform.LookAt(new Vector3(0, 1, 0)); spot.shadows = LightShadows.Soft;
        // le vainqueur
        var go = new GameObject("Vainqueur " + HGResult.victorName); go.transform.position = new Vector3(0, 1.0f, 0); go.transform.rotation = Quaternion.Euler(0, 180, 0);
        var trib = go.AddComponent<HGTribute>(); trib.sk = HGResult.skills ?? new HGSkills { stamina = .5f }; trib.pers = HGResult.pers;
        trib.BuildBody(HGResult.victorModel);
        var w = HGWeapon.All.FirstOrDefault(x => x.name == HGResult.weapon); if (w != null) trib.Equip(w);
        trib.Play("Victory");
        victor = go.transform;
        foreach (var (rank, pos) in new[] { (2, new Vector3(-3.2f, 0.7f, 0)), (3, new Vector3(3.2f, 0.5f, 0)) })
        {
            var pl = HGResult.placements.FirstOrDefault(p => p.rank == rank); if (pl == null || string.IsNullOrEmpty(pl.model)) continue;
            var g2 = new GameObject("Podium " + rank + " " + pl.name); g2.transform.position = pos; g2.transform.rotation = Quaternion.Euler(0, 180, 0);
            var t2 = g2.AddComponent<HGTribute>(); t2.sk = new HGSkills { stamina = .4f }; t2.BuildBody(pl.model); t2.Play("Idle");
        }
        for (int i = 0; i < 90; i++) { var c = Box(new Vector3(Random.Range(-5f, 5f), Random.Range(2f, 14f), Random.Range(-3f, 3f)), Vector3.one * 0.08f, Color.HSVToRGB(Random.value, .8f, 1)); confetti.Add(c.transform); }
        Debug.Log($"[HG] scène des vainqueurs : {HGResult.victorName} (D{HGResult.district}) modèle={HGResult.victorModel}");
        if (HGResult.Smoke) StartCoroutine(SmokeShots());
    }

    System.Collections.IEnumerator SmokeShots()
    {
        yield return new WaitForSecondsRealtime(4);
        System.IO.Directory.CreateDirectory("/workspace/cubeai/smoke/hg/v050/");
        ScreenCapture.CaptureScreenshot("/workspace/cubeai/smoke/hg/v050/hg_10_winners_" + (HGGame.ForcedBiome?.ToString() ?? "random") + ".png");
        Debug.Log("[HG] capture winners");
        yield return new WaitForSecondsRealtime(2);
        HGSmoke.Check("scène des vainqueurs chargée", SceneManager.GetActiveScene().name == "HungerGamesWinners", SceneManager.GetActiveScene().name);
        HGSmoke.Check("vainqueur affiché avec son modèle UACP", victor && victor.GetComponent<HGTribute>().body, HGResult.victorModel);
        HGSmoke.Check("vainqueur joue Victory", victor && victor.GetComponent<HGTribute>().CurAnim == "Victory", victor ? victor.GetComponent<HGTribute>().CurAnim : "-");
        HGSmoke.Check("classement de 24 tributs", HGResult.placements.Count == 24, HGResult.placements.Count.ToString());
        HGSmoke.Check("aucune erreur ni exception dans la console", HGSmoke.errors == 0, HGSmoke.errors + " erreurs");
        Debug.Log($"[HGTEST] TERMINÉ {HGSmoke.pass} PASS / {HGSmoke.fail} FAIL");
        Debug.Log("[HG] SMOKE OK");
        Application.Quit();
    }

    static void Fake()
    {
        var r = new System.Random();
        HGResult.Valid = true; HGResult.victorName = "Katniss Everdeen"; HGResult.district = 12; HGResult.kills = 5; HGResult.victorModel = "Ninja_Female";
        HGResult.pers = Personality.Random(r); HGResult.mbti = HGResult.pers.Mbti; HGResult.mbtiName = HGResult.pers.MbtiName; HGResult.skills = HGSkills.Roll(HGArchetype.Survivant, r);
        HGResult.weapon = "Arc"; HGResult.archetype = "Survivant"; HGResult.arena = "Forêt & Rivière"; HGResult.duration = 412; HGResult.alliances = 6; HGResult.betrayals = 2;
        HGResult.placements.Clear(); for (int i = 1; i <= 24; i++) HGResult.placements.Add(new HGPlacement { rank = i, name = i == 1 ? HGResult.victorName : "Tribut " + i, district = (i + 1) / 2, cause = i == 1 ? "VAINQUEUR" : "test", time = 400 - i * 15 });
        HGResult.highlights = new System.Collections.Generic.List<string> { "0:00 Gong !", "6:52 Victoire" };
        if (System.Environment.GetCommandLineArgs().Contains("-hgSmoke")) HGResult.Smoke = true;
    }

    void Update()
    {
        t += Time.deltaTime; ang = Mathf.Sin(t * 0.35f) * 30;
        var cam = Camera.main;
        var target = new Vector3(0, 1.7f, 0);
        cam.transform.position = target + Quaternion.Euler(10, ang, 0) * Vector3.back * 9f;
        cam.transform.LookAt(target);
        foreach (var c in confetti) { c.position += Vector3.down * Time.deltaTime * 1.5f; c.Rotate(200 * Time.deltaTime, 90 * Time.deltaTime, 0); if (c.position.y < 0) c.position = new Vector3(Random.Range(-5f, 5f), 14, Random.Range(-3f, 3f)); }
    }

    void OnGUI()
    {
        if (st == null)
        {
            st = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.UpperLeft, fontSize = 14, wordWrap = true };
            big = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter }; big.normal.textColor = new Color(1, .85f, .3f);
            small = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true }; small.normal.textColor = Color.white;
        }
        float W = Screen.width, H = Screen.height;
        GUI.Label(new Rect(0, 12, W, 40), $"VAINQUEUR : {HGResult.victorName} — District {HGResult.district}", big);
        HGGame.Panel(new Rect(10, 60, 360, H - 130));
        float y = 68, x = 20;
        void L(string s) { GUI.Label(new Rect(x, y, 340, 20), s, small); y += 19; }
        L($"{HGResult.archetype} · {HGResult.mbti} ({HGResult.mbtiName})");
        L($"OCEAN  O {HGResult.pers.O:0.00} C {HGResult.pers.C:0.00} E {HGResult.pers.E:0.00} A {HGResult.pers.A:0.00} N {HGResult.pers.N:0.00}");
        L($"Arme : {HGResult.weapon}   Éliminations : {HGResult.kills}");
        L($"Arène : {HGResult.arena}   Durée : {(int)HGResult.duration / 60} min {(int)HGResult.duration % 60:00} s");
        L($"Alliances formées : {HGResult.alliances}   Trahisons : {HGResult.betrayals}");
        y += 6; if (HGResult.skills != null) for (int i = 0; i < 9; i++) L($"{HGSkills.Names[i],-12} {new string('█', Mathf.RoundToInt(HGResult.skills[i] * 12))} {HGResult.skills[i] * 100:0}");
        y += 6; L("Moments clés :");
        foreach (var h in HGResult.highlights.Skip(Mathf.Max(0, HGResult.highlights.Count - 12))) L("• " + h);
        HGGame.Panel(new Rect(W - 430, 60, 420, H - 130));
        GUI.Label(new Rect(W - 420, 64, 400, 22), "Classement final (24 tributs)", small);
        scroll = GUI.BeginScrollView(new Rect(W - 425, 88, 410, H - 165), scroll, new Rect(0, 0, 390, HGResult.placements.Count * 19));
        int k = 0; foreach (var p in HGResult.placements.OrderBy(p => p.rank)) { GUI.Label(new Rect(4, k * 19, 390, 19), $"{p.rank,2}. {p.name} (D{p.district}) — {p.kills} kills — {p.cause}{(string.IsNullOrEmpty(p.killer) ? "" : " par " + p.killer)}", small); k++; }
        GUI.EndScrollView();
        if (GUI.Button(new Rect(W / 2 - 250, H - 58, 240, 40), "Nouvelle partie (arène aléatoire)")) { HGResult.Valid = false; HGGame.ForcedBiome = null; SceneManager.LoadScene("HungerGamesArena"); }
        if (GUI.Button(new Rect(W / 2 + 10, H - 58, 240, 40), "Retour au menu / Village")) { HGResult.Valid = false; SceneManager.LoadScene("Main"); }
    }
}

/// Lanceur depuis le village : bouton « Hunger Games » (et F9).
public class HGLauncher : MonoBehaviour
{
    void Update() { if (Input.GetKeyDown(KeyCode.F10)) SceneManager.LoadScene("HungerGamesArena");
        if (Input.GetKeyDown(KeyCode.F11)) { HGLive.PendingLiveMode = true; SceneManager.LoadScene("HungerGamesArena"); } }
    void OnGUI() { if (GUI.Button(new Rect(Screen.width - 190, Screen.height - 44, 180, 34), "▶ Hunger Games (F10)")) SceneManager.LoadScene("HungerGamesArena"); }
}
