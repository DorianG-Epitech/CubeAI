using UnityEngine;

/// Point d'entrée : construit le monde, le joueur et l'interface au lancement.
public class Bootstrap : MonoBehaviour
{
    void Start()
    {
        var hgArgs = System.Environment.GetCommandLineArgs();
        if (!HGBoot.done) { HGBoot.done = true;
            if (System.Array.IndexOf(hgArgs, "-hgWinnersTest") >= 0) { UnityEngine.SceneManagement.SceneManager.LoadScene("HungerGamesWinners"); return; }
            if (System.Array.IndexOf(hgArgs, "-hgMode") >= 0 || System.Array.IndexOf(hgArgs, "-hgSmoke") >= 0 || System.Array.IndexOf(hgArgs, "-hgArena") >= 0 || System.Array.IndexOf(hgArgs, "-hgLive") >= 0 || System.Array.IndexOf(hgArgs, "-hgLiveSmoke") >= 0 || System.Array.IndexOf(hgArgs, "-hgLiveSim") >= 0) { UnityEngine.SceneManagement.SceneManager.LoadScene("HungerGamesArena"); return; } }
        gameObject.AddComponent<HGLauncher>();
        Application.targetFrameRate = 60;
        QualitySettings.vSyncCount = 0;
        var cam = Camera.main;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.gameObject.AddComponent<DebugLinesRenderer>();
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogStartDistance = 60; RenderSettings.fogEndDistance = 160;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        foreach (var a in System.Environment.GetCommandLineArgs()) { if (a == "-cubes") { Q.UseModels = false; Npc.ModelMode = false; } if (a == "-noflip") WorldBuilder.WallFlip = -1; if (a == "-smoke") { Life.Enabled = false; Weather.Locked = true; } }
        ActionDb.Load();
        var w = new GameObject("Monde").AddComponent<WorldBuilder>();
        w.Build();
        new GameObject("Cycle jour-nuit").AddComponent<DayNight>();
        new GameObject("Météo").AddComponent<Weather>();
        PlayerCtl.Create(new Vector3(0, 0.1f, -7), 0);
        var ui = new GameObject("UI");
        ui.AddComponent<Hud>(); ui.AddComponent<DebugOverlay>(); ui.AddComponent<Smoke>();
        GameLog.Add("Bienvenue au village ! F1 : aide, Tab : debug IA, I : fiche PNJ, M : scénarios.");
    }
}

public static class HGBoot { public static bool done; }
