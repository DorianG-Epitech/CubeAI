using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

[Serializable]
public class HGLiveConfig
{
    public int udpPort = 9876;
    public float lobbySeconds = 60f;
    public float victorySeconds = 18f;
    public float matchSpeed = 1.25f;
    public int likesPerEvent = 500;
    public int tier2Diamonds = 20;
    public int tier3Diamonds = 100;
    public bool offlineSimulator = false;

    public static HGLiveConfig Load()
    {
        var cfg = new HGLiveConfig();
        string[] paths = {
            Path.Combine(Application.dataPath, "..", "tiktok-bridge", "live_config.json"),
            Path.Combine(Application.dataPath, "..", "live_config.json"),
            Path.Combine(Application.persistentDataPath, "live_config.json")
        };
        foreach (var p in paths)
        {
            try
            {
                if (File.Exists(p))
                {
                    JsonUtility.FromJsonOverwrite(File.ReadAllText(p), cfg);
                    Debug.Log("[HGLIVE] config chargée : " + p);
                    return cfg;
                }
            }
            catch (Exception e) { Debug.LogWarning("[HGLIVE] config invalide : " + e.Message); }
        }
        return cfg;
    }
}

[Serializable]
public class HGHofEntry
{
    public string name;
    public bool isViewer;
    public int wins;
    public int kills;
    public int games;
}

[Serializable]
public class HGHofData
{
    public int totalGames;
    public List<HGHofEntry> entries = new List<HGHofEntry>();
}

/// Persistance sur disque du Hall of Fame (meilleurs vainqueurs et tueurs toutes parties confondues).
public static class HGLiveHallOfFame
{
    static HGHofData data;
    static string FilePath => Path.Combine(Application.persistentDataPath, "hg_hall_of_fame.json");

    public static HGHofData Data
    {
        get
        {
            if (data != null) return data;
            data = new HGHofData();
            try { if (File.Exists(FilePath)) data = JsonUtility.FromJson<HGHofData>(File.ReadAllText(FilePath)) ?? new HGHofData(); }
            catch { data = new HGHofData(); }
            return data;
        }
    }

    public static void RecordMatch(List<HGTribute> tributes, HGTribute winner)
    {
        var d = Data;
        d.totalGames++;
        foreach (var t in tributes)
        {
            if (!t) continue;
            string key = t.isViewer && !string.IsNullOrEmpty(t.viewerHandle) ? t.viewerHandle : t.tName;
            var e = d.entries.FirstOrDefault(x => string.Equals(x.name, key, StringComparison.OrdinalIgnoreCase));
            if (e == null) { e = new HGHofEntry { name = key, isViewer = t.isViewer }; d.entries.Add(e); }
            e.games++;
            e.kills += t.kills;
            if (t == winner) e.wins++;
        }
        d.entries = d.entries.OrderByDescending(x => x.wins).ThenByDescending(x => x.kills).Take(100).ToList();
        Save();
    }

    public static HGHofEntry Find(string handle) => Data.entries.FirstOrDefault(x => string.Equals(x.name, handle, StringComparison.OrdinalIgnoreCase));

    public static List<HGHofEntry> Top(int count = 5) => Data.entries.OrderByDescending(x => x.wins).ThenByDescending(x => x.kills).Take(count).ToList();

    static void Save()
    {
        try { File.WriteAllText(FilePath, JsonUtility.ToJson(Data, true)); }
        catch (Exception e) { Debug.LogWarning("[HGLIVE] sauvegarde Hall of Fame impossible : " + e.Message); }
    }
}
