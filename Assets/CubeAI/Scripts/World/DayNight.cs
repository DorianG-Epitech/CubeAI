using UnityEngine;

/// Cycle jour/nuit (les torches la nuit : question ouverte slide 72 ; emploi du temps des PNJ : slide 14).
public class DayNight : MonoBehaviour
{
    public static float Hour = 9f;
    public static float Speed = 1f;             // minutes de jeu par seconde réelle
    public static float GameMinutesThisFrame;
    public static bool IsNight => Hour >= 21f || Hour < 6f;
    public static string Clock => $"{(int)Hour:00}:{(int)((Hour % 1) * 60):00}";
    public static int Day = 1;
    Light sun;

    void Start() { sun = RenderSettings.sun; }

    void Update()
    {
        GameMinutesThisFrame = Time.deltaTime * Speed;
        Hour += GameMinutesThisFrame / 60f;
        if (Hour >= 24) { Hour -= 24; Day++; OnNewDay(); }
        if (!sun) sun = RenderSettings.sun;
        float a = (Hour - 6f) / 12f * 180f; // 6h lever, 18h zénith passé, 18h coucher
        float k = Mathf.Clamp01(Mathf.Sin(Mathf.Deg2Rad * Mathf.Clamp(a, 0, 180)));
        bool night = IsNight;
        if (sun)
        {
            sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(8, 60, k), -40 + Hour * 6, 0);
            sun.intensity = (night ? 0.18f : Mathf.Lerp(0.25f, 1.05f, k)) * (1 - Weather.Cloud * 0.65f);
            sun.shadowStrength = 1 - Weather.Cloud * 0.7f;
            sun.color = Color.Lerp(new Color(1f, 0.6f, 0.4f), new Color(1f, 0.96f, 0.88f), k);
        }
        float amb = (night ? 0.3f : Mathf.Lerp(0.35f, 0.62f, k)) * (1 - Weather.Cloud * 0.25f);
        RenderSettings.ambientSkyColor = new Color(0.55f, 0.6f, 0.75f) * amb * 1.6f;
        RenderSettings.ambientEquatorColor = new Color(0.55f, 0.55f, 0.6f) * amb * 1.4f;
        RenderSettings.ambientGroundColor = new Color(0.35f, 0.33f, 0.3f) * amb * 1.4f;
        var fog = night ? new Color(0.08f, 0.1f, 0.2f) : Color.Lerp(new Color(0.8f, 0.6f, 0.5f), new Color(0.72f, 0.82f, 0.92f), k);
        fog = Color.Lerp(fog, new Color(0.55f, 0.57f, 0.6f) * (night ? 0.3f : 1), Weather.Cloud);
        RenderSettings.fogColor = fog;
        var cam = Camera.main; if (cam) cam.backgroundColor = fog;
        WorldBuilder.UpdateNightLights(night);
    }

    public static void SetHour(float h) { Hour = h; }
    /// Nouveau jour : vieillissement (1 an = 12 jours), message de saison.
    static void OnNewDay()
    {
        if ((Day - 1) % 3 == 0) GameLog.Add($"[SAISON] {Calendar.SeasonFr} arrive.");
        if ((Day - 1) % 12 == 0 && Life.Enabled)
            foreach (var n in Npc.All) if (n && !n.dead && n.role != Role.Bandit) { n.age += 1; n.UpdateAgeScale(); }
        if (Calendar.IsSunday) GameLog.Add("[CALENDRIER] Dimanche : messe à 9h à l'église.");
    }
}
