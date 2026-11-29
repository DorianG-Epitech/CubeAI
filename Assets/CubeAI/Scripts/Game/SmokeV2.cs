using System.Collections;
using System.Linq;
using UnityEngine;

/// Tests v2 (vie du village) : personnalités, familles, postures/actions, économie, loi, météo, conversations, rumeurs, mort/héritage.
public partial class Smoke
{
    void ClearForced() { foreach (var n in Npc.All) { n.forcedBehavior = null; n.forcedUntil = 1e9f; } }
    void Force(Npc n, string b, float secs = 300) { n.forcedBehavior = b; n.forcedUntil = Time.time + secs; }
    IEnumerator Shot2(string name) { var d = dir; dir = System.IO.Path.Combine(d, "v2"); yield return Shot(name); dir = d; }
    bool InUnstance(Npc n, string u) => n && n.state[El.Unstance].v == u;

    static string Chain(Transform t) { var s = ""; while (t) { s = $"{t.name}[{t.localScale.x:0.###}]/" + s; t = t.parent; } return s; }
    IEnumerator RunV2()
    {
        results.AppendLine("\n===== v2 : vie du village (Quaternius, personnalités, familles, réalisme) =====");
        Calm(); ClearForced();
        if (P.dialogNpc) P.CloseDialog();
        foreach (var s in P.slots.ToList()) if (s) P.ForceRelease(s);
        Life.Enabled = true; Weather.Locked = true; Weather.State = "soleil"; DayNight.Speed = 1;
        DebugOverlay.On = false; Hud.ShowHelp = false; Hud.ShowInspect = false; PlayerCtl.CamOverride = false;
        DayNight.Day = 2; DayNight.SetHour(9.8f);
        foreach (var n in Npc.All) { n.thirst = 10; n.fatigue = 20; n.dirt = 10; n.loneliness = 10; n.boredom = 10; n.hunger = Mathf.Min(n.hunger, 30); n.goapWorld.hungry = false; n.sickness = 0; n.nextChatAt = Time.time + 9999; }
        yield return new WaitForSeconds(2f);

        var jan = N("Jan"); var hana = N("Hana"); var karel = N("Karel"); var anicka = N("Anička"); var simon = N("Šimon"); var katerina = N("Kateřina");
        var milan = N("Milan"); var bara = N("Bára"); var augustin = N("Père Augustin"); var dorota = N("Dorota"); var vera = N("Věra"); var tomas = N("Tomas");
        var zikmund = N("Zikmund"); var eliska = N("Eliška"); var johanka = N("Johanka"); var matej = N("Matěj"); var petr = N("Petr"); var ondrej = N("Ondrej");

        // ------------------------------------------------ données
        var villagers = Npc.All.Where(n => n.role != Role.Bandit).ToList();
        Check("v2 : chaque PNJ a une personnalité OCEAN + MBTI", villagers.All(n => n.pers.Mbti.Length == 6) && villagers.Select(n => n.pers.Mbti).Distinct().Count() >= 10, $"{villagers.Count} PNJ, {villagers.Select(n => n.pers.Mbti).Distinct().Count()} types MBTI");
        Check("v2 : MBTI dérivé de l'OCEAN", Personality.Of(0.8f, 0.8f, 0.8f, 0.8f, 0.8f).Mbti == "ENFJ-T" && Personality.Of(0.2f, 0.2f, 0.2f, 0.2f, 0.2f).Mbti == "ISTP-A");
        Check("v2 : familles et foyers", Family.All.Count(f => f.members.Count >= 2) >= 6, string.Join(", ", Family.All.Select(f => $"{f.name}({f.members.Count})")));
        Check("v2 : arbre généalogique (Jan ♥ Hana ; Karel et Anička leurs enfants ; Zdena mère de Hana)", jan.spouse == hana && jan.children.Contains(karel) && jan.children.Contains(anicka) && hana.parents.Contains(N("Zdena")));
        Check("v2 : humanoïdes Quaternius animés (Humanoid + UAL)", Npc.All.Count(n => n.avatar && n.avatar.anim && n.avatar.anim.runtimeAnimatorController) >= 25, $"{Npc.All.Count(n => n.avatar)} avatars");
        Check("v2 : animaux (vaches, cochon, moutons, âne, poules, chien, chevaux)", Animal.All.Count >= 10 && WObj.AllObjs.Count(o => o.so == SoKind.Horse && o.animal) == 2, $"{Animal.All.Count} animaux");
        Check("v2 : nouvelles unstances (XML) et actions générées", ActionDb.Unstances.Count >= 40 && ActionDb.GeneratedCount > 80, $"{ActionDb.Unstances.Count} unstances, {ActionDb.GeneratedCount} actions générées");
        Check("v2 : enfants plus petits (âge)", anicka.ageScale < 0.85f && matej.ageScale < anicka.ageScale, $"Anička {anicka.ageScale:0.00}, Matěj {matej.ageScale:0.00}");
        yield return new WaitForSeconds(1.5f);
        Check("v2 : emploi du temps (10h) : marchand à l'étal, bûcheron, curé, enfants qui jouent", simon.behavior == "Marchand" && milan.behavior == "Bûcheron" && augustin.behavior == "Prêtre" && anicka.behavior == "Jouer", $"{simon.behavior}, {milan.behavior}, {augustin.behavior}, {anicka.behavior}");

        // vue générale
        WorldBuilder.SetRoofs(true);
        Cam(new Vector3(-48, 34, -44), new Vector3(0, 0, 4));
        yield return new WaitForSeconds(1f);
        yield return Shot2("v2_01_village_quaternius");
        Cam(new Vector3(16, 46, -40), new Vector3(-2, 0, 4));
        yield return Shot2("v2_02_village_est");
        Cam(new Vector3(0, 2.6f, -12), new Vector3(0, 1.4f, 2)); yield return new WaitForSeconds(0.3f); yield return Shot2("v2_03_place_personnages");
        Cam(new Vector3(31, 3.5f, -13), new Vector3(42, 0.5f, -5)); yield return new WaitForSeconds(0.3f); yield return Shot2("v2_04_enclos_animaux");
        if (Arg("-quick") != null)
        {
            var walls = Object.FindObjectsByType<QModel>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(q => q.name.Contains("Wall_") || q.name.Contains("Floor_")).ToList();
            Debug.Log($"[MURS] {walls.Count} pièces, actives {walls.Count(w => w.gameObject.activeInHierarchy)}, renderers {walls.Sum(w => w.GetComponentsInChildren<Renderer>(true).Length)} dont activés {walls.Sum(w => w.GetComponentsInChildren<Renderer>(true).Count(r => r.enabled))}");
            foreach (var w in walls.Take(3)) { var rr = w.GetComponentInChildren<Renderer>(true); Debug.Log($"[MURS] {w.transform.parent.name}/{w.name} pos {w.transform.position} échelle {w.transform.lossyScale} bounds {(rr ? rr.bounds.ToString() : "-")} mat {(rr && rr.sharedMaterial ? rr.sharedMaterial.shader.name : "-")} type {rr?.GetType().Name} mesh {(rr && rr.GetComponent<MeshFilter>() && rr.GetComponent<MeshFilter>().sharedMesh ? rr.GetComponent<MeshFilter>().sharedMesh.vertexCount + " " + rr.GetComponent<MeshFilter>().sharedMesh.bounds : "aucun")} rrpos {rr?.transform.position} rrscale {rr?.transform.lossyScale} chain {Chain(rr ? rr.transform : null)}"); }
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (r.bounds.size.magnitude > 9 && !(r is ParticleSystemRenderer))
                { var t = r.transform; var pth = t.name; for (int i = 0; i < 4 && t.parent; i++) { t = t.parent; pth = t.name + "/" + pth; } Debug.Log($"[GRAND] {pth} {r.bounds.size} @ {r.bounds.center} scale {r.transform.lossyScale}"); }
            WorldBuilder.SetRoofs(false); Cam(new Vector3(-31.5f, 7.5f, 8), new Vector3(-38, 0.5f, 8)); yield return Shot2("q_eglise");
            Cam(new Vector3(11.5f, 6.5f, 4.2f), new Vector3(14.5f, 0.6f, 8.6f)); yield return Shot2("q_maisonA");
            Cam(new Vector3(-9.5f, 7, 2.5f), new Vector3(-15, 0.5f, 11)); yield return Shot2("q_taverne");
            WorldBuilder.SetRoofs(true); Cam(new Vector3(0, 3, -14), new Vector3(0, 1.5f, 0)); yield return Shot2("q_place");
            Cam(new Vector3(30, 4, -14), new Vector3(42, 0.5f, -5)); yield return Shot2("q_enclos");
            yield break;
        }

        // ------------------------------------------------ postures et actions de travail
        var tests = new (Npc n, string b, string u, string stance)[]
        {
            (augustin, "Prier", "Pray", "agenouille"), (jan, "Pêcher", "Fish", "debout"), (milan, "U:ChopWood", "ChopWood", "debout"),
            (bara, "U:WashLaundry", "WashLaundry", "agenouille"), (katerina, "U:Sew", "Sew", "assis"), (vera, "U:Knead", "Knead", "debout"),
            (petr, "Traire", "Milk", "assis"), (johanka, "U:Sweep", "Sweep", "debout"), (zikmund, "Mendier", "Beg", "agenouille"),
            (anicka, "U:PlayGround", "PlayGround", "agenouille"), (matej, "U:SitGround", "SitGround", "assis"), (tomas, "Entraînement", "TrainDummy", "debout"),
            (ondrej, "U:LeanIdle", "LeanIdle", "appuye"), (dorota, "U:BrewPotion", "BrewPotion", "debout"), (eliska, "U:WipeTable", "WipeTable", "debout"),
            (karel, "U:Read", "Read", "assis"),
        };
        foreach (var t in tests) Force(t.n, t.b);
        yield return Until(() => tests.All(t => InUnstance(t.n, t.u)), 75);
        foreach (var t in tests) Check($"v2 posture/action : {t.n.displayName} → {ActionDb.Unstance(t.u)?.Label} ({t.stance})", InUnstance(t.n, t.u) && t.n.state[El.Stance].v == t.stance, $"{t.n.behavior} : {t.n.state.Dump(false).Replace("\n", " ; ")}");
        WorldBuilder.SetRoofs(false);
        IEnumerator Near(Npc n, string shot, Vector3 off) { Cam(n.transform.position + off, n.transform.position + Vector3.up * 0.8f); yield return new WaitForSeconds(0.4f); yield return Shot2(shot); }
        yield return Near(augustin, "v2_10_prier_autel", new Vector3(3.2f, 1.8f, 1.6f));
        yield return Near(jan, "v2_11_pecher", new Vector3(-2.5f, 1.6f, 2.5f));
        yield return Near(milan, "v2_12_fendre_bois", new Vector3(2.5f, 1.7f, -2.5f));
        yield return Near(bara, "v2_13_lavoir", new Vector3(2.4f, 1.6f, 2.4f));
        yield return Near(katerina, "v2_14_coudre", new Vector3(1.8f, 2.4f, -2.2f));
        yield return Near(vera, "v2_15_petrir", new Vector3(-2.6f, 1.8f, 1.5f));
        yield return Near(petr, "v2_16_traire", new Vector3(-2.6f, 1.6f, -2.2f));
        yield return Near(zikmund, "v2_17_mendier", new Vector3(2.6f, 1.6f, -1.6f));
        yield return Near(anicka, "v2_18_enfants_jouent", new Vector3(2.2f, 1.6f, -2.6f));
        yield return Near(tomas, "v2_19_mannequin", new Vector3(2.4f, 1.8f, 2.6f));
        yield return Near(ondrej, "v2_20_adosse", new Vector3(-3, 1.7f, 1.2f));
        yield return Near(dorota, "v2_21_guerisseuse", new Vector3(2.2f, 2.4f, 1.8f));
        WorldBuilder.SetRoofs(true);
        ClearForced();

        // ------------------------------------------------ repas en famille
        DayNight.SetHour(12.05f);
        var famA = new[] { jan, hana, karel, anicka };
        foreach (var n in famA) Force(n, "Repas en famille", 120);
        yield return Until(() => famA.Count(n => InUnstance(n, "FamilyMeal")) >= 3, 60);
        Check("v2 : repas en famille (chaises de la table des Dvořák)", famA.Count(n => InUnstance(n, "FamilyMeal")) >= 3, string.Join(", ", famA.Select(n => $"{n.displayName}:{n.state[El.Unstance].v}")));
        WorldBuilder.SetRoofs(false);
        Cam(new Vector3(11.5f, 6.5f, 4.2f), new Vector3(14.5f, 0.6f, 8.6f));
        yield return new WaitForSeconds(0.5f);
        yield return Shot2("v2_22_repas_famille");
        WorldBuilder.SetRoofs(true);
        ClearForced();

        // ------------------------------------------------ messe du dimanche
        DayNight.Day = 7; DayNight.SetHour(8.8f);
        foreach (var n in Npc.All) { n.thirst = 0; n.loneliness = 0; n.boredom = 0; n.hunger = 5; n.goapWorld.hungry = false; n.fatigue = 10; }
        yield return Until(() => InUnstance(augustin, "Preach") && Npc.All.Count(n => InUnstance(n, "PrayPew")) >= 5, 100);
        int pews = Npc.All.Count(n => InUnstance(n, "PrayPew"));
        Check("v2 : messe du dimanche (curé au lutrin, fidèles sur les bancs)", InUnstance(augustin, "Preach") && pews >= 5, $"curé : {augustin.state[El.Unstance].v}, {pews} fidèles ; " + string.Join(", ", Npc.All.Where(n => n.role != Role.Bandit).Select(n => $"{n.displayName}:{n.behavior}")));
        WorldBuilder.SetRoofs(false);
        Cam(new Vector3(-31.5f, 7.5f, 8), new Vector3(-38, 0.5f, 8));
        yield return new WaitForSeconds(0.5f);
        yield return Shot2("v2_23_messe");
        WorldBuilder.SetRoofs(true);
        DayNight.Day = 8; DayNight.SetHour(10.5f);
        yield return new WaitForSeconds(1);

        // ------------------------------------------------ besoins : soif
        jan.thirst = 96; yield return Until(() => jan.behavior == "Boire", 6);
        Check("v2 : besoin de soif → Boire (puits)", jan.behavior == "Boire", jan.behavior);
        yield return Until(() => jan.thirst < 5, 60);
        Check("v2 : soif étanchée", jan.thirst < 5, $"soif {jan.thirst:0}");

        // ------------------------------------------------ rumeurs + conversation PNJ-PNJ
        var gift = WorldBuilder.Item(ItemKind.Apple, P.transform.position, "Pomme offerte"); P.Pickup(gift);
        Stand(hana.transform.position + Npc.Flat(hana.transform.forward) * 2 + Vector3.up * 0.1f, hana.Eye);
        yield return new WaitForSeconds(0.3f);
        P.OpenDialog(hana); P.Choose(4); P.CloseDialog();
        var fact = Rumors.Facts.LastOrDefault(f => f.kind == "cadeau");
        Check("v2 : un acte du joueur devient une rumeur", fact != null && hana.knownFacts.Contains(fact.id), fact?.text);
        float before = katerina.PlayerMem.relation;
        for (int i = 0; i < 8 && fact != null && !katerina.knownFacts.Contains(fact.id); i++) hana.ChatLine(katerina, 1);
        Check("v2 : la rumeur se propage en bavardant (réputation)", fact != null && katerina.knownFacts.Contains(fact.id) && katerina.PlayerMem.relation > before, $"relation Kateřina {before:0} → {katerina.PlayerMem.relation:0}");
        int lines = GameLog.Lines.Count(l => l.msg.StartsWith("[DISCUSSION]"));
        foreach (var n in Npc.All) n.nextChatAt = 0;
        karel.loneliness = 95; eliska.loneliness = 10; Force(karel, "Bavarder", 60);
        yield return Until(() => karel.chatPartner && GameLog.Lines.Count(l => l.msg.StartsWith("[DISCUSSION]")) >= lines + 3, 50);
        var partner = karel.chatPartner;
        Check("v2 : conversation PNJ ↔ PNJ (répliques alternées)", partner && GameLog.Lines.Count(l => l.msg.StartsWith("[DISCUSSION]")) >= lines + 3, partner ? $"Karel ↔ {partner.displayName} : « {partner.Speech ?? karel.Speech} »" : "pas de partenaire");
        if (partner) { Cam(karel.transform.position + (karel.transform.right * 2.6f) + Vector3.up * 1.6f, (karel.transform.position + partner.transform.position) / 2 + Vector3.up * 1.2f); yield return new WaitForSeconds(0.3f); yield return Shot2("v2_24_conversation_pnj"); }
        ClearForced();
        foreach (var n in Npc.All) n.nextChatAt = Time.time + 9999;

        // ------------------------------------------------ économie : acheter du pain, voler du fromage, amende
        Stand(vera.transform.position + Npc.Flat(vera.transform.forward) * 2 + Vector3.up * 0.1f, vera.Eye);
        yield return new WaitForSeconds(0.3f);
        int m0 = P.money; P.OpenDialog(vera); yield return null; yield return null;
        if (!P.options.Any(o => o.text != null && o.text.ToLower().StartsWith("acheter pain"))) Debug.Log("[TEST] options Věra : " + string.Join(" | ", P.options.Select(o => o.text)) + $" (dialogue avec {(P.dialogNpc ? P.dialogNpc.displayName : "-")}, {vera.behavior})");
        var buy = P.options.FirstOrDefault(o => o.text.ToLower().StartsWith("acheter pain"));
        if (buy.text != null) P.Choose(buy.id);
        Check("v2 : acheter du pain à la boulangère (dialogue)", buy.text != null && P.money == m0 - 3 && P.slots.Any(s => s && s.item == ItemKind.Bread), $"{m0} → {P.money} sous : {P.dialogText}");
        P.CloseDialog();
        Force(simon, "Marchand"); yield return Until(() => InUnstance(simon, "SellStall"), 40);
        var cheese = WObj.AllObjs.FirstOrDefault(o => o.item == ItemKind.Cheese && o.shop == simon);
        Stand(WorldBuilder.MarketPos + new Vector3(0, 0.1f, 0.3f), simon.Eye);
        yield return new WaitForSeconds(1f);
        float rs = simon.PlayerMem.relation;
        if (cheese) P.Pickup(cheese);
        Check("v2 : vol à l'étal vu par le marchand → amende, colère, rumeur", cheese && P.wanted > 0 && simon.PlayerMem.relation < rs && Rumors.Facts.Any(f => f.kind == "vol"), $"amende {P.wanted}, relation {rs:0} → {simon.PlayerMem.relation:0}");
        tomas.nextChatAt = 9999; Stand(tomas.transform.position + Npc.Flat(tomas.transform.forward) * 4 + Vector3.up * 0.1f, tomas.Eye);
        yield return Until(() => tomas.behavior == "Arrêter" && P.dialogNpc == tomas, 40);
        Check("v2 : le garde vient arrêter le voleur (dialogue d'amende)", P.dialogNpc == tomas && P.options.Any(o => o.id == 40), $"{tomas.behavior} / {(P.dialogNpc ? P.dialogNpc.displayName : "-")}");
        Hud.ShowHelp = false; yield return Shot2("v2_25_garde_amende");
        P.money = Mathf.Max(P.money, P.wanted); P.Choose(40); P.CloseDialog();
        Check("v2 : amende payée → plus recherché", P.wanted == 0 && !tomas.Hostile(P), $"recherché {P.wanted}");
        Calm();

        // ------------------------------------------------ réactions au joueur
        foreach (var n in Npc.All) { n.lastBark = ""; }
        var sword = WorldBuilder.Item(ItemKind.Sword, P.transform.position, "Épée de test"); P.Pickup(sword); P.Select(System.Array.IndexOf(P.slots, sword));
        Force(anicka, "Rester", 30); yield return new WaitForSeconds(0.5f);
        Stand(anicka.transform.position + Npc.Flat(anicka.transform.forward) * 3 + Vector3.up * 0.1f, anicka.Eye);
        yield return Until(() => anicka.lastBark.Contains("arme"), 15);
        Check("v2 : réaction à une arme dégainée (enfant effrayé)", anicka.lastBark.Contains("arme"), anicka.lastBark);
        yield return Shot2("v2_32_reaction_arme");
        P.ForceRelease(sword); sword.gameObject.SetActive(false); ClearForced();

        // ------------------------------------------------ santé : malade → guérisseuse
        katerina.sickness = 1; katerina.goapWorld.money = 10; Force(katerina, "Se faire soigner", 120);
        yield return Until(() => !katerina.Sick, 110);
        Check("v2 : maladie soignée par la guérisseuse (payée 4 sous)", !katerina.Sick && katerina.goapWorld.money == 6, $"maladie {katerina.sickness:0.00}, argent {katerina.goapWorld.money}");
        ClearForced();

        // ------------------------------------------------ météo : pluie → s'abriter
        Weather.Set("pluie");
        yield return new WaitForSeconds(2f);
        Stand(new Vector3(2, 0.1f, -6), new Vector3(0, 1.5f, 5));
        yield return new WaitForSeconds(2.5f);
        int shelt = Npc.All.Count(n => n.behavior == "S'abriter");
        Check("v2 : pluie → des villageois s'abritent", shelt >= 2, $"{shelt} à l'abri");
        yield return Shot2("v2_26_pluie");
        Weather.Set("neige"); yield return new WaitForSeconds(1.5f);
        Cam(new Vector3(-20, 14, -30), new Vector3(0, 0, 0)); yield return Shot2("v2_27_neige");
        Weather.Set("soleil");

        // ------------------------------------------------ fiche du PNJ (I), mode cubes (K)
        PlayerCtl.CamOverride = false; Stand(hana.transform.position + Npc.Flat(hana.transform.forward) * 2.5f + Vector3.up * 0.1f, hana.Eye);
        DebugOverlay.Selected = hana; Hud.ShowInspect = true; yield return new WaitForSeconds(0.4f);
        yield return Shot2("v2_28_fiche_pnj");
        Hud.ShowInspect = false; DebugOverlay.Selected = null;
        Npc.ModelMode = false; foreach (var n in Npc.All) n.ApplyModelMode();
        yield return new WaitForSeconds(0.3f); yield return Shot2("v2_29_mode_cubes");
        Npc.ModelMode = true; foreach (var n in Npc.All) n.ApplyModelMode();
        Check("v2 : bascule humanoïdes ↔ cubes (K)", Npc.All.All(n => !n.avatar || n.avatar.gameObject.activeSelf));

        // ------------------------------------------------ mort : deuil, héritage, tombe ; résurrection
        int heir0 = katerina.goapWorld.money; int sm = simon.goapWorld.money;
        simon.OnHit(null, 999, "test");
        yield return new WaitForSeconds(0.5f);
        Check("v2 : mort → héritage au conjoint, deuil, tombe au cimetière", katerina.goapWorld.money == heir0 + sm && katerina.mourning > 0.5f && WObj.AllObjs.Any(o => o.so == SoKind.Grave && o.label.Contains("Šimon")), $"Kateřina {heir0} → {katerina.goapWorld.money}, deuil {katerina.mourning:0.0}");
        WorldBuilder.ResurrectAll();
        Check("v2 : menu « ressusciter tous les villageois »", !simon.dead && simon.gameObject.activeInHierarchy);

        // ------------------------------------------------ nuit : soirée à la taverne, coucher des enfants
        DayNight.SetHour(20.1f);
        foreach (var n in Npc.All) { n.boredom = 70; n.goapWorld.money = Mathf.Max(n.goapWorld.money, 6); }
        yield return Until(() => Npc.All.Count(n => n.behavior == "Soirée taverne") >= 3, 20);
        Check("v2 : soirée à la taverne (boire, dés, danse)", Npc.All.Count(n => n.behavior == "Soirée taverne") >= 3, string.Join(", ", Npc.All.Where(n => n.behavior == "Soirée taverne").Select(n => n.displayName)));
        yield return new WaitForSeconds(25f);
        WorldBuilder.SetRoofs(false);
        Cam(new Vector3(-9.5f, 7, 2.5f), new Vector3(-15, 0.5f, 11));
        yield return Shot2("v2_30_soiree_taverne");
        WorldBuilder.SetRoofs(true);
        Check("v2 : enfants au lit à 20h", Npc.All.Where(n => n.Child && n.role == Role.Child && !n.dead).Count(n => n.behavior == "Dormir") >= 2, string.Join(", ", Npc.All.Where(n => n.Child).Select(n => $"{n.displayName}:{n.behavior}")));
        Cam(new Vector3(-48, 34, -44), new Vector3(0, 0, 4));
        yield return new WaitForSeconds(0.5f);
        yield return Shot2("v2_31_village_nuit");
    }
}
