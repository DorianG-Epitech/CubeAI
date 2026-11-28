using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// Slide 64 : sauvegarde = sérialiser tous les éléments de l'état courant du PNJ ;
/// chargement = désérialiser les éléments, les utiliser comme ÉTAT REQUIS, lancer la recherche
/// avec uniquement des actions d'urgence Instant, exécuter les actions trouvées.
public static class SaveLoad
{
    [Serializable] public class ElemSave { public string el; public string v; public int id; }
    [Serializable] public class NpcSave { public string name; public Vector3 pos; public float yaw; public List<ElemSave> elems = new List<ElemSave>(); public float hunger, health; public int food, ingredients, money; public string behavior; }
    [Serializable] public class ItemSave { public int wuid; public Vector3 pos; public Quaternion rot; public bool free; public bool active; }
    [Serializable] public class SaveData { public float hour; public int day; public List<NpcSave> npcs = new List<NpcSave>(); public List<ItemSave> items = new List<ItemSave>(); }

    public static string PathFile => Path.Combine(Application.persistentDataPath, "cubeai_sauvegarde.json");
    public static string LastReport = "";

    public static void Save()
    {
        var d = new SaveData { hour = DayNight.Hour, day = DayNight.Day };
        foreach (var n in Npc.All)
        {
            if (!n.gameObject.activeInHierarchy || n.dead) continue;
            var s = new NpcSave { name = n.displayName, pos = n.transform.position, yaw = n.transform.eulerAngles.y, hunger = n.hunger, health = n.health, food = n.goapWorld.food, ingredients = n.goapWorld.ingredients, money = n.goapWorld.money, behavior = n.behavior };
            foreach (var k in Els.All) s.elems.Add(new ElemSave { el = k.ToString(), v = n.state[k].v, id = n.state[k].id });
            d.npcs.Add(s);
        }
        foreach (var o in WObj.AllObjs.Where(o => o.IsItem))
            d.items.Add(new ItemSave { wuid = o.wuid, pos = o.transform.position, rot = o.transform.rotation, free = o.holder == null, active = o.gameObject.activeSelf });
        File.WriteAllText(PathFile, JsonUtility.ToJson(d, true));
        GameLog.Add($"Sauvegarde : {d.npcs.Count} PNJ, {d.items.Count} objets → {PathFile}");
    }

    public static bool Load()
    {
        if (!File.Exists(PathFile)) { GameLog.Add("Aucune sauvegarde."); return false; }
        var d = JsonUtility.FromJson<SaveData>(File.ReadAllText(PathFile));
        DayNight.Hour = d.hour; DayNight.Day = d.day;
        // 1) suspendre les comportements
        foreach (var n in Npc.All)
        {
            n.pausedUntil = Time.time + 1.5f;
            if (n.run != null && n.run.result == NodeStatus.Running) n.run.root.Abort(n.run.ctx);
            n.run = null; n.collector.Clear(); n.threat = null;
        }
        // 2) objets libres d'abord (ceux qui ne sont pas dans une main sauvegardée)
        var heldInSave = new HashSet<int>(d.npcs.SelectMany(s => s.elems.Where(e => e.el == "LeftHand" || e.el == "RightHand").Select(e => e.id)));
        var report = new List<string>();
        int ok = 0, fail = 0, actions = 0;
        var pending = d.npcs.ToList();
        for (int pass = 0; pass < 2 && pending.Count > 0; pass++)
        {
            var next = new List<NpcSave>();
            foreach (var s in pending)
            {
                var n = Npc.All.FirstOrDefault(x => x.displayName == s.name);
                if (!n) continue;
                var req = new RequiredState();
                foreach (var e in s.elems)
                {
                    var k = (El)Enum.Parse(typeof(El), e.el);
                    var v = new Elem(e.v, e.id);
                    if (k == El.ItemsToReturn) { n.state[k] = v; continue; } // élément créé uniquement par événement
                    if ((k == El.LeftHand || k == El.RightHand) && e.v.EndsWith("(unstance)")) continue; // impliqué par l'élément Unstance
                    req[k] = v;
                }
                // un objet « d'unstance » n'existe que pendant l'unstance : si l'unstance a disparu, la main est vide
                if (n.state[El.Unstance].v == "aucun")
                    foreach (var hk in new[] { El.LeftHand, El.RightHand })
                        if (n.state[hk].v.EndsWith("(unstance)")) n.state[hk] = Els.Default(hk);
                n.transform.position = s.pos; n.transform.rotation = Quaternion.Euler(0, s.yaw, 0);
                bool done = false, res = false;
                n.RequestState(req, Urgency.Instant, "Chargement de sauvegarde", r => { done = true; res = r; });
                // l'exécution instantanée se termine dans la même frame (aucune attente)
                if (done && res)
                {
                    ok++; actions += n.lastSearch.plan.Count;
                    report.Add($"{n.displayName} : {(n.lastSearch.immediate ? "déjà dans l'état" : string.Join(", ", n.lastSearch.plan.Select(a => a.name)))}");
                    if (n.state[El.Stance].v == "debout" || n.state[El.Stance].v == "accroupi") { n.transform.position = s.pos; n.transform.rotation = Quaternion.Euler(0, s.yaw, 0); }
                }
                else if (pass == 0) next.Add(s);
                else { fail++; report.Add($"{n.displayName} : ÉCHEC ({n.lastSearch?.error})"); }
                n.hunger = s.hunger; n.health = s.health; n.goapWorld.food = s.food; n.goapWorld.ingredients = s.ingredients; n.goapWorld.money = s.money;
            }
            pending = next;
        }
        foreach (var it in d.items)
        {
            var o = WObj.Get(it.wuid);
            if (!o || !it.free || heldInSave.Contains(it.wuid)) continue;
            if (o.holder is PlayerCtl p) p.ForceRelease(o);
            if (o.holder is Npc) continue;
            o.gameObject.SetActive(it.active);
            o.PlaceAt(it.pos, it.rot);
        }
        LastReport = string.Join("\n", report);
        GameLog.Add($"Chargement : {ok} PNJ restaurés par recherche instantanée ({actions} actions Instant), {fail} échecs");
        Debug.Log("[CubeAI] chargement :\n" + LastReport);
        return fail == 0;
    }
}
