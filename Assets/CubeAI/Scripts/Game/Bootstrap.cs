using UnityEngine;

/// Point d'entrée : construit le monde, le joueur et l'interface au lancement.
public class Bootstrap : MonoBehaviour
{
    void Start()
    {
        Application.targetFrameRate = 60;
        QualitySettings.vSyncCount = 0;
        var cam = Camera.main;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.gameObject.AddComponent<DebugLinesRenderer>();
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogStartDistance = 60; RenderSettings.fogEndDistance = 160;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        ActionDb.Load();
        var w = new GameObject("Monde").AddComponent<WorldBuilder>();
        w.Build();
        new GameObject("Cycle jour-nuit").AddComponent<DayNight>();
        PlayerCtl.Create(new Vector3(0, 0.1f, -7), 0);
        var ui = new GameObject("UI");
        ui.AddComponent<Hud>(); ui.AddComponent<DebugOverlay>(); ui.AddComponent<Smoke>();
        GameLog.Add("Bienvenue au village des cubes ! F1 : aide, Tab : debug IA, M : scénarios.");
    }
}
