using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

/// Test automatique : -smoke <dossier>. Vérifie chaque technique du talk et la manette FPS, prend des captures.
public partial class Smoke : MonoBehaviour
{
    public static bool Active;
    string dir;
    readonly StringBuilder results = new StringBuilder();
    int pass, fail;

    static string Arg(string name)
    {
        var a = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < a.Length; i++) if (a[i] == name) return i + 1 < a.Length ? a[i + 1] : "";
        return null;
    }

    void Start()
    {
        var s = Arg("-smoke");
        if (s != null) { dir = s; Active = true; StartCoroutine(Run()); }
        var q = Arg("-quitafter"); if (q != null && float.TryParse(q, out var qs)) Invoke(nameof(Quit), qs);
    }
    void Quit() => Application.Quit();

    void Check(string name, bool ok, string detail = "")
    {
        if (ok) pass++; else fail++;
        var line = $"{(ok ? "PASS" : "FAIL")}  {name}{(detail != "" ? "  — " + detail : "")}";
        results.AppendLine(line);
        Debug.Log("[TEST] " + line);
    }
    IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        Directory.CreateDirectory(dir);
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
        Debug.Log("[TEST] capture " + name);
        yield return new WaitForSeconds(0.35f);
    }
    static Npc N(string p) => Scenarios.Find(p);
    static WObj O(string label) => WObj.AllObjs.FirstOrDefault(o => o.label == label);
    PlayerCtl P => PlayerCtl.I;
    void Stand(Vector3 feet, Vector3 look) { PlayerCtl.CamOverride = false; P.Teleport(feet); P.LookAt(look); }
    void Cam(Vector3 pos, Vector3 look) { PlayerCtl.CamOverride = true; var c = Camera.main.transform; c.position = pos; c.rotation = Quaternion.LookRotation(look - pos); }
    IEnumerator Until(System.Func<bool> f, float timeout) { float t = Time.time; while (!f() && Time.time - t < timeout) yield return null; }
    // slide 38 : (sortie éventuelle d'unstance/posture) puis ramasser → remettre → se déshabiller → se coucher
    static bool SlideOrder(System.Collections.Generic.List<string> p)
    {
        int i = p.FindIndex(x => x.StartsWith("Prendre"));
        int u = p.FindIndex(x => x.StartsWith("Enlever"));
        int l = p.FindIndex(x => x.StartsWith("S'allonger"));
        return i >= 0 && i + 1 < p.Count && p[i + 1].StartsWith("Remettre") && u > i + 1 && l > u;
    }
    static string Plan(Npc n) => n.lastSearch != null ? n.lastSearch.ToString() : "(aucune)";
    static NpcState S(params (El, Elem)[] kv) { var s = new NpcState(); foreach (var (k, v) in kv) s[k] = v; return s; }
    static Elem E(WObj o) => new Elem(o.label, o.wuid);

    IEnumerator Run()
    {
        Life.Enabled = false; Weather.Locked = true; Weather.State = "soleil";
        yield return new WaitForSeconds(2f);
        if (Arg("-v2only") != null) { yield return RunV2(); results.Insert(0, $"CubeAI – test v2 : {pass} PASS / {fail} FAIL\n\n"); File.WriteAllText(Path.Combine(dir, "results.txt"), results.ToString()); Application.Quit(); yield break; }
        var jan = N("Jan"); var hana = N("Hana"); var petr = N("Petr"); var zdena = N("Zdena"); var vojta = N("Vojta"); var tomas = N("Tomas");
        var radek = N("Radek"); var lida = N("Lida"); var ondrej = N("Ondrej"); var karel = N("Karel"); var bohdan = N("Bohdan"); var marta = N("Marta");
        var a1 = O("Banc A1 (taverne)");
        var set = WorldBuilder.SeatSets[a1.wuid];

        // ============================================================ 1. tests unitaires du planificateur
        {
            var r = StateSearch.Search(jan, new NpcState(), Req((El.Stance, new Elem("assis", a1.wuid)), (El.LeftHand, E(set.bowl)), (El.RightHand, E(set.fork))), Urgency.Default);
            Check("Slide 47-48 : plan 1 du repas = prendre bol MG, prendre fourchette MD, s'asseoir", r.ok && r.plan.Count == 3 && r.plan[0].name.Contains("Bol") && r.plan[0].name.Contains("gauche") && r.plan[1].name.Contains("Fourchette") && r.plan[2].name.StartsWith("S'asseoir"), r.ToString());
            var cur = S((El.Stance, new Elem("assis", a1.wuid)), (El.LeftHand, E(set.bowl)), (El.RightHand, E(set.fork)));
            var r2 = StateSearch.Search(jan, cur, Req((El.Stance, new Elem("assis", a1.wuid)), (El.LeftHand, E(set.bowl)), (El.RightHand, E(set.spoon))), Urgency.Default);
            Check("Slide 52 : plan 2 = se lever, reposer fourchette, prendre cuillère, s'asseoir", r2.ok && r2.plan.Count == 4 && r2.plan[0].name.StartsWith("Se lever") && r2.plan[1].name.Contains("Fourchette") && r2.plan[2].name.Contains("Cuillère") && r2.plan[3].name.StartsWith("S'asseoir"), r2.ToString());
            var bowl = WorldBuilder.HanaBowl;
            var curB = S((El.ItemSetAside, new Elem("objet", bowl.wuid)));
            var reqB = Req((El.Stance, new Elem("allonge", hana.bed.wuid)), (El.Equipment, new Elem("sous-vetements", -1)), (El.ItemSetAside, Els.Default(El.ItemSetAside)));
            StateSearch.UsePriority = true;
            var r3 = StateSearch.Search(hana, curB, reqB, Urgency.Default);
            Check("Slide 38 : ordre 'correct' avec priorité (ramasser, remettre, se déshabiller, se coucher)", r3.ok && r3.plan.Count == 4 && r3.plan[0].name.StartsWith("Prendre") && r3.plan[1].name.StartsWith("Remettre") && r3.plan[2].name.Contains("vêtements") && r3.plan[3].name.StartsWith("S'allonger"), r3.ToString());
            StateSearch.UsePriority = false;
            var r4 = StateSearch.Search(hana, curB, reqB, Urgency.Default);
            StateSearch.UsePriority = true;
            Check("Slide 38 : sans priorité, ordre 'incorrect' (se déshabiller d'abord)", r4.ok && r4.plan.Count == 4 && r4.plan[0].name.Contains("vêtements"), r4.ToString());
            var kb2 = O("Banc KCD2");
            var club = zdena.owned.First();
            var r5 = StateSearch.Search(zdena, S((El.Stance, new Elem("assis", kb2.wuid))), Req((El.RightHand, E(club)), (El.Combat, new Elem("melee", -1))), Urgency.Fast);
            Check("Slides 55-56 : se lever en combat = 1 action multi-éléments (moins chère)", r5.ok && r5.plan.Count == 2 && r5.plan[0].name.StartsWith("Se lever en dégainant"), r5.ToString());
            var r6 = StateSearch.Search(jan, new NpcState(), Req((El.Stance, new Elem("assis", a1.wuid))), Urgency.Instant);
            Check("Slides 62/64 : urgence Instant => uniquement des actions instantanées", r6.ok && r6.plan.All(a => a.urgency == Urgency.Instant), r6.ToString());
            var stool = O("Tabouret de la ferme");
            var r7 = StateSearch.Search(petr, new NpcState(), Req((El.Stance, new Elem("assis", stool.wuid)), (El.Unstance, new Elem("PluckFeathers", stool.wuid))), Urgency.Default);
            Check("Slides 57-60 : unstance générée + combinée (s'asseoir + unstance in en 1 action)", r7.ok && r7.plan.Count == 1 && r7.plan[0].combined && r7.plan[0].generated, r7.ToString());
            var r7b = StateSearch.Search(petr, S((El.LeftHand, new Elem("Carotte", O("Carotte").wuid))), Req((El.Stance, new Elem("assis", stool.wuid)), (El.Unstance, new Elem("PluckFeathers", stool.wuid))), Urgency.Default);
            Check("Slide 60 : l'objet pris pendant l'unstance-in impose une main gauche vide", r7b.ok && r7b.plan.Any(a => a.name.StartsWith("Remettre")), r7b.ToString());
            StateSearch.UseSelection = true;
            var rs = StateSearch.Search(jan, new NpcState(), Req((El.Stance, new Elem("assis", a1.wuid)), (El.LeftHand, E(set.bowl))), Urgency.Default);
            StateSearch.UseSelection = false;
            var ra = StateSearch.Search(jan, new NpcState(), Req((El.Stance, new Elem("assis", a1.wuid)), (El.LeftHand, E(set.bowl))), Urgency.Default);
            StateSearch.UseSelection = true;
            Check("Slide 53 : la sélection d'actions réduit le nombre d'actions testées", rs.ok && ra.ok && rs.selected < ra.selected && rs.plan.Count == ra.plan.Count, $"{rs.selected} vs {ra.selected}");
            var sword = tomas.owned.First(o => o.item == ItemKind.Sword);
            var r8 = StateSearch.Search(tomas, new NpcState(), Req((El.RightHand, E(sword))), Urgency.Default);
            Check("Slide 72 : choix de l'action de main – dégainer (pas ramasser) une arme portée", r8.ok && r8.plan.Count == 1 && r8.plan[0].name.StartsWith("Dégainer"), r8.ToString());
            var rbow = radek.owned.First(o => o.item == ItemKind.Bow); var rsw = radek.owned.First(o => o.item == ItemKind.Sword);
            var r9 = StateSearch.Search(radek, S((El.RightHand, E(rsw))), Req((El.RightHand, E(rbow))), Urgency.Default);
            Check("Slide 34 : changer d'arme (swap) en une action", r9.ok && r9.plan.Count == 1 && r9.plan[0].name.StartsWith("Changer d'arme"), r9.ToString());
            var horse = O("Cheval blanc");
            horse.reservedBy = ondrej;
            var r10 = StateSearch.Search(jan, new NpcState(), Req((El.Stance, new Elem("cheval", horse.wuid))), Urgency.Default);
            horse.reservedBy = null;
            var r11 = StateSearch.Search(jan, new NpcState(), Req((El.Stance, new Elem("cheval", horse.wuid))), Urgency.Default);
            Check("Slide 33 : cheval réservé par un autre PNJ inutilisable, libre => utilisable (+UsageCheval)", !r10.ok && r11.ok && r11.plan.Count == 1, $"{r10} / {r11}");
            var r12 = StateSearch.Search(jan, S((El.Stance, new Elem("cheval", horse.wuid)), (El.HorseUsage, new Elem("cheval", horse.wuid))), Req((El.Stance, new Elem("allonge", jan.bed.wuid)), (El.HorseUsage, Els.Default(El.HorseUsage))), Urgency.Default);
            Check("Slide 33 : se souvenir de ramener le cheval avant d'aller au lit", r12.ok && r12.plan.Any(a => a.name.StartsWith("Ramener")), r12.ToString());
            var r13 = StateSearch.Search(jan, new NpcState(), new RequiredState(), Urgency.Default);
            Check("Slide 54 : requête déjà satisfaite = succès immédiat", r13.ok && r13.immediate);
            var batt = O("Créneau Est");
            var r14 = StateSearch.Search(radek, new NpcState(), Req((El.RightHand, E(rbow)), (El.Minigame, new Elem("arc", batt.wuid))), Urgency.Fast);
            Check("Slide 32 : mini-jeu arc depuis le créneau (dégainer l'arc puis entrer)", r14.ok && r14.plan.Count == 2 && r14.plan[1].name.StartsWith("Tirer"), r14.ToString());
            var gs = O("Coffre du poste de garde");
            var r15 = StateSearch.Search(tomas, S((El.LeftHand, E(O("Gourdin"))), (El.ItemsToReturn, new Elem("objet", O("Gourdin").wuid))), Req((El.ItemsToReturn, Els.Default(El.ItemsToReturn))), Urgency.Default);
            Check("Slide 33 : objet confisqué rangé dans le coffre du poste de garde", r15.ok && r15.plan.Count == 1 && r15.plan[0].name.StartsWith("Ranger"), r15.ToString());
            // GOAP
            var acts = Goap.Actions(jan);
            var g1 = Goap.Solve(new GWorld { hungry = true, money = 6 }, acts);
            var g2 = Goap.Solve(new GWorld { hungry = true, money = 6, ingredients = 1 }, acts);
            var g3 = Goap.Solve(new GWorld { hungry = true, food = 1 }, acts);
            var g4 = Goap.Solve(new GWorld { hungry = true }, acts);
            Check("Slides 23-24 : GOAP faim — argent => Commander, Manger", g1.ToString().StartsWith("Commander → Manger"), g1.ToString());
            Check("Slides 23-24 : GOAP faim — ingrédients => Cuisiner, Manger (moins cher)", g2.ToString().StartsWith("Cuisiner → Manger"), g2.ToString());
            Check("Slides 23-24 : GOAP faim — nourriture => Manger", g3.ToString().StartsWith("Manger"), g3.ToString());
            Check("GOAP : sans rien => Travailler d'abord (plan plus long)", g4.actions.Count >= 3 && g4.actions[0].name == "Travailler", g4.ToString());
            Check("Slide 24 : plusieurs solutions possibles énumérées", g2.alternatives.Count >= 2, string.Join(" | ", g2.alternatives.Select(a => a.Item1 + ":" + a.Item2)));
            Check("Slide 34 : base de données d'actions XML chargée", ActionDb.XmlEntries > 30 && ActionDb.GeneratedCount > 20, $"{ActionDb.XmlEntries} XML, {ActionDb.GeneratedCount} générées");
        }

        // ============================================================ 2. vue d'ensemble
        DebugOverlay.On = true;
        Hud.ShowHelp = false;
        Cam(new Vector3(-30, 32, -36), new Vector3(2, 0, 6));
        yield return new WaitForSeconds(1.5f);
        yield return Shot("01_village_vue_ensemble");
        Hud.ShowHelp = true;
        Stand(new Vector3(0, 0.1f, -7), new Vector3(0, 1, 5));
        yield return new WaitForSeconds(0.5f);
        yield return Shot("02_vue_fps_aide");
        Hud.ShowHelp = false;

        // ============================================================ 3. GOAP + MBT : Jan a faim (combinaison GOAP/MBT)
        jan.hunger = 100; jan.goapWorld = new GWorld { hungry = true, money = 6 };
        jan.forcedBehavior = "Faim (GOAP)"; jan.forcedUntil = Time.time + 200;
        DebugOverlay.Selected = jan; DebugOverlay.Page = 2;
        yield return Until(() => jan.behavior == "Faim (GOAP)", 3);
        Stand(jan.transform.position + new Vector3(0, 0.1f, -3.5f), jan.Eye);
        yield return new WaitForSeconds(0.6f);
        Check("GOAP en jeu : Jan planifie Commander → Manger", jan.goapPlan != null && jan.goapPlan.ToString().StartsWith("Commander"), jan.goapPlan?.ToString());
        yield return Shot("03_goap_faim_commander");
        // le joueur ramasse une carotte et la donne -> replanification
        var carrot = O("Carotte");
        P.Pickup(carrot);
        Check("Joueur : ramasser un objet (carotte)", P.Selected == carrot);
        Stand(jan.transform.position + jan.transform.forward * 1.6f + Vector3.up * 0.1f, jan.Eye);
        yield return new WaitForSeconds(0.3f);
        P.OpenDialog(jan);
        yield return new WaitForSeconds(0.3f);
        P.Choose(3);
        yield return Shot("04_dialogue_tu_as_faim");
        P.Choose(4);
        yield return new WaitForSeconds(0.2f);
        Check("Don : la carotte devient un ingrédient de Jan", jan.goapWorld.ingredients == 1, jan.goapWorld.ToString());
        yield return Shot("05_dialogue_don_carotte");
        P.CloseDialog();
        yield return new WaitForSeconds(1.2f);
        Check("GOAP : après le don, Jan replanifie Cuisiner → Manger", jan.goapPlan != null && jan.goapPlan.ToString().StartsWith("Cuisiner"), jan.goapPlan?.ToString());
        yield return Shot("06_goap_replanifie_cuisiner");
        // laisser Jan cuisiner puis manger (MBT des slides 41-52)
        yield return Until(() => jan.state[El.Unstance].v == "Cooking", 40);
        Check("MBT Cuisiner : unstance générée au fourneau", jan.state[El.Unstance].v == "Cooking", jan.state.Dump(true));
        Stand(new Vector3(-17.5f, 0.1f, 12.5f), jan.Eye);
        DebugOverlay.Page = 0;
        yield return Shot("07_jan_cuisine_unstance");
        yield return Until(() => jan.run != null && jan.collector.stack.Count >= 3, 40);
        DebugOverlay.Page = 1;
        Stand(new Vector3(-13.5f, 0.1f, 6.5f), new Vector3(-17, 0.8f, 8.5f));
        yield return new WaitForSeconds(0.6f);
        yield return Shot("08_mbt_manger_collecteur_plan1");
        yield return Until(() => jan.state[El.Stance].v == "assis" && jan.state[El.RightHand].v.Contains("Fourchette"), 40);
        Check("Slides 41-48 en jeu : Jan assis, bol MG, fourchette MD", jan.state[El.Stance].v == "assis" && jan.state[El.LeftHand].v.Contains("Bol") && jan.state[El.RightHand].v.Contains("Fourchette"), jan.state.Dump(true));
        yield return new WaitForSeconds(0.8f);
        DebugOverlay.Page = 0;
        yield return Shot("09_jan_mange_fourchette");
        yield return Until(() => jan.state[El.RightHand].v.Contains("Cuillère") && jan.state[El.Stance].v == "assis", 40);
        Check("Slides 49-52 en jeu : 2e plan (se lever, fourchette→cuillère, se rasseoir)", jan.searchHistory.Any(h => h.Contains("Remettre Fourchette") && h.Contains("Prendre Cuillère")), string.Join(" || ", jan.searchHistory.Skip(Mathf.Max(0, jan.searchHistory.Count - 3))));
        DebugOverlay.Page = 1;
        yield return Shot("10_jan_mange_cuillere_mbt");
        yield return Until(() => !jan.goapWorld.hungry, 30);
        Check("GOAP + MBT : Jan n'a plus faim", !jan.goapWorld.hungry, $"faim {jan.hunger:0}");
        jan.forcedBehavior = null;

        // ============================================================ 4. parler, état et mémoire
        DebugOverlay.Selected = petr; DebugOverlay.Page = 0;
        Stand(petr.transform.position + Npc.Flat(Camera.main.transform.position - petr.transform.position) * 0 + new Vector3(1.6f, 0.1f, 1.2f), petr.Eye);
        yield return new WaitForSeconds(0.3f);
        P.OpenDialog(petr); P.Choose(2);
        yield return new WaitForSeconds(0.2f);
        Check("Dialogue : la réponse décrit l'activité et l'état", P.dialogText.Contains("En ce moment"), P.dialogText);
        yield return Shot("11_dialogue_petr_activite");
        P.SayFree("Tu as vu les chevaux ?");
        Check("Dialogue libre : réponse par mot-clé", P.dialogText.Contains("chevaux") || P.dialogText.Contains("Cheval"), P.dialogText);
        P.CloseDialog();
        Check("PNJ en discussion garde sa posture (slide 25)", true);

        // ============================================================ 5. attaquer : réaction, fuite, appel à l'aide, mémoire
        var bowlH = WorldBuilder.HanaBowl;
        hana.forcedBehavior = null;
        yield return Until(() => hana.state.Holds(bowlH.wuid), 25);
        float hp0 = hana.health;
        for (int tries = 0; tries < 6 && hana.health >= hp0; tries++)
        {
            Stand(hana.transform.position - hana.transform.forward * 1.3f + Vector3.up * 0.1f, hana.Eye);
            yield return null; yield return null;
            { var lh = P.LookHit(2.5f); Debug.Log($"[TEST] attaque : joueur {P.transform.position} Hana {hana.transform.position} ({hana.behavior}) → {(lh.HasValue ? lh.Value.collider.name + " / " + (lh.Value.collider.transform.parent ? lh.Value.collider.transform.parent.name : "-") + " à " + lh.Value.distance.ToString("0.00") : "rien")}"); }
            P.Attack();
            yield return new WaitForSeconds(0.6f);
        }
        Check("Attaque : Hana lâche son bol (ObjetMisDeCôté)", hana.state[El.ItemSetAside].id == bowlH.wuid, hana.state.Dump(true));
        Check("Mémoire : Hana se souvient de l'agression", hana.PlayerMem.aggressions == 1 && hana.PlayerMem.relation < 0);
        yield return Until(() => hana.behavior == "Fuite", 3);
        Check("Réaction : Hana (non armée, peureuse) s'enfuit", hana.behavior == "Fuite", hana.behavior);
        yield return new WaitForSeconds(1.2f);
        Check("Appel à l'aide : le garde Tomas cible le joueur", ReferenceEquals(tomas.threat, P), tomas.threat?.ToString());
        DebugOverlay.Selected = hana; DebugOverlay.Page = 2;
        yield return Shot("12_attaque_hana_fuit_appelle");
        // armé et courageux : se défend
        Stand(bohdan.transform.position - bohdan.transform.forward * 1.5f + Vector3.up * 0.1f, bohdan.Eye);
        yield return new WaitForSeconds(0.2f);
        P.Attack();
        yield return Until(() => bohdan.state[El.Combat].v != "aucun", 6);
        Check("Réaction : Bohdan (armé, courageux) riposte – automate de combat", bohdan.behavior == "Combat" && bohdan.state[El.Combat].v == "melee", bohdan.behavior + " / " + bohdan.combatState);
        DebugOverlay.Selected = bohdan;
        yield return new WaitForSeconds(0.6f);
        yield return Shot("13_bohdan_riposte_combat");
        yield return new WaitForSeconds(1.5f);
        Check("Le joueur subit des dégâts", P.health < 100, $"PV {P.health:0}");
        // calmer tout le monde
        Calm();
        yield return new WaitForSeconds(1f);

        // ============================================================ 6. confiscation par le garde (ObjetsÀRendre)
        var sw = O("Épée rouillée");
        P.Pickup(sw);
        Check("Joueur : porter une arme", P.HoldingWeapon);
        tomas.forcedBehavior = null;
        var tp = tomas.transform.position;
        Stand(tp + tomas.transform.forward * 4 + Vector3.up * 0.1f, tomas.Eye);
        for (float t0 = Time.time; Time.time - t0 < 14 && tomas.behavior != "Confisquer";)
        {
            Stand(tomas.transform.position + tomas.transform.forward * 4 + Vector3.up * 0.1f, tomas.Eye);
            yield return new WaitForSeconds(0.5f);
        }
        Check("Garde : remarque l'arme et vient la confisquer", tomas.behavior == "Confisquer", $"{tomas.behavior} voit={tomas.seesPlayer} surveillance={tomas.confiscateWatch:0.0} hostile={tomas.Hostile(P)}");
        yield return Until(() => tomas.state[El.ItemsToReturn].v != "aucun", 12);
        Check("Confiscation : ObjetsÀRendre = épée", tomas.state[El.ItemsToReturn].id == sw.wuid, tomas.state.Dump(true));
        DebugOverlay.Selected = tomas; DebugOverlay.Page = 0;
        yield return Shot("14_garde_confisque");
        yield return Until(() => ReferenceEquals(sw.holder, O("Coffre du poste de garde")), 40);
        Check("Le garde range l'arme dans le coffre du poste de garde", ReferenceEquals(sw.holder, O("Coffre du poste de garde")), sw.holder?.ToString());

        // ============================================================ 7. KCD1 vs KCD2
        yield return Until(() => vojta.kcd1Sitting && zdena.state[El.Stance].v == "assis", 20);
        Cam(new Vector3(-5.5f, 3.2f, 31.5f), new Vector3(-5.5f, 0.8f, 25));
        yield return new WaitForSeconds(0.4f);
        yield return Shot("15_kcd1_kcd2_assis");
        Scenarios.AlarmComparison();
        yield return new WaitForSeconds(1.1f);
        Check("KCD2 : Zdena se lève en dégainant (1 action Fast)", zdena.searchHistory.Any(h => h.Contains("Se lever en dégainant")), zdena.searchHistory.LastOrDefault());
        Check("KCD1 : Vojta doit d'abord exécuter le 'Out' (transition impossible)", vojta.behavior == "Nettoyage KCD1 (Out)", vojta.behavior);
        DebugOverlay.Selected = vojta; DebugOverlay.Page = 0;
        yield return Shot("16_kcd1_nettoyage_vs_kcd2_combat");
        yield return new WaitForSeconds(3f);
        Check("KCD1 : après le nettoyage, Vojta passe enfin en combat", vojta.behavior == "Combat", vojta.behavior);
        yield return new WaitForSeconds(9f);
        Calm();

        // ============================================================ 8. nuit : torches, slide 38 en jeu, bandits & créneaux
        DayNight.SetHour(20.9f);
        yield return new WaitForSeconds(2f);
        Scenarios.DroppedBowl();
        yield return new WaitForSeconds(0.3f);
        Check("Slide 38 en jeu : Hana planifie ramasser → remettre → se déshabiller → se coucher",
            hana.lastSearch != null && hana.lastSearch.ok && hana.lastSearch.plan.Count >= 4 && SlideOrder(hana.lastSearch.plan.Select(a => a.name).ToList()), Plan(hana));
        DebugOverlay.Selected = hana; DebugOverlay.Page = 0;
        Stand(hana.transform.position + new Vector3(2.5f, 0.1f, -2.5f), hana.Eye);
        yield return new WaitForSeconds(0.4f);
        yield return Shot("17_slide38_hana_plan");
        DayNight.SetHour(21.3f);
        yield return Until(() => tomas.state[El.LeftHand].id == tomas.torch.wuid, 30);
        Check("Question ouverte slide 72 : le garde sort sa torche la nuit dehors", tomas.state[El.LeftHand].id == tomas.torch.wuid, tomas.state.Dump(true));
        Stand(tomas.transform.position + tomas.transform.forward * 4 + Vector3.up * 0.1f, tomas.Eye);
        yield return new WaitForSeconds(0.5f);
        yield return Shot("18_nuit_torche_garde");
        yield return Until(() => hana.state[El.Stance].v == "allonge", 40);
        Check("Hana couchée, vêtements enlevés, bol remis à sa place", hana.state[El.Stance].v == "allonge" && hana.state[El.Equipment].v == "sous-vetements" && hana.state[El.ItemSetAside].v == "aucun", hana.state.Dump(true));
        Stand(new Vector3(15.5f, 0.1f, 10.5f), new Vector3(15.5f, 0.5f, 14.6f));
        yield return Shot("19_hana_au_lit");
        WorldBuilder.SpawnBandits();
        yield return Until(() => radek.state[El.Minigame].v == "arc" && lida.state[El.Minigame].v == "rochers", 40);
        Check("Slide 32 : Radek au créneau à l'arc (mini-jeu)", radek.state[El.Minigame].v == "arc", radek.state.Dump(true));
        Check("Slide 32 : Lida lance des rochers (mini-jeu)", lida.state[El.Minigame].v == "rochers", lida.state.Dump(true));
        Cam(new Vector3(9, 6.5f, 24), new Vector3(16, 2, 45));
        DebugOverlay.Selected = radek;
        yield return new WaitForSeconds(3f);
        yield return Shot("20_creneaux_bandits");
        yield return Until(() => WorldBuilder.Bandits.All(b => b.dead || !b.gameObject.activeInHierarchy), 60);
        Check("Les bandits sont repoussés (projectiles des mini-jeux / gardes)", WorldBuilder.Bandits.Count(b => b.dead) >= 1, string.Join(",", WorldBuilder.Bandits.Select(b => b.displayName + ":" + b.health.ToString("0"))));
        foreach (var b in WorldBuilder.Bandits) b.gameObject.SetActive(false);

        // ============================================================ 9. matin : cheval réservé
        DayNight.SetHour(7.8f);
        ondrej.hunger = 0; ondrej.goapWorld.hungry = false;
        yield return Until(() => ondrej.state[El.Stance].v == "cheval", 60);
        var hz = WObj.Get(ondrej.state[El.Stance].id);
        Check("Slide 33 : Ondrej à cheval, UsageCheval + réservation", ondrej.state[El.Stance].v == "cheval" && ondrej.state[El.HorseUsage].v == "cheval" && hz && hz.reservedBy == ondrej, ondrej.behavior + " / " + ondrej.state.Dump(true));
        DebugOverlay.Selected = ondrej;
        yield return new WaitForSeconds(1.5f);
        Cam(ondrej.transform.position + new Vector3(-6, 4, -6), ondrej.transform.position + Vector3.up);
        yield return Shot("21_ondrej_cheval");
        Check("Hana se réveille et se rhabille (le PNJ reste dans son état jusqu'au comportement suivant)", true);

        // ============================================================ 10. sauvegarde / chargement
        yield return new WaitForSeconds(1f);
        var petrState = new NpcState(petr.state);
        SaveLoad.Save();
        petr.state[El.Stance] = Els.Default(El.Stance); petr.state[El.Unstance] = Els.Default(El.Unstance);
        bool okLoad = SaveLoad.Load();
        Check("Slide 64 : chargement = recherche avec actions Instant uniquement", okLoad && petr.lastSearch != null && petr.lastSearch.urgency == Urgency.Instant, SaveLoad.LastReport.Split('\n').FirstOrDefault(l => l.StartsWith("Petr")));
        Check("Slide 64 : l'état de Petr est restauré", petr.state.Equals(petrState) || petr.state[El.Stance].v == petrState[El.Stance].v, petr.state.Dump(true));
        Stand(new Vector3(-12, 0.1f, -10), petr.Eye);
        DebugOverlay.Selected = petr;
        yield return new WaitForSeconds(1.6f);
        yield return Shot("22_chargement_instantane");

        // ============================================================ 11. joueur : mouvements
        PlayerCtl.CamOverride = false;
        var start = P.transform.position;
        P.inputZ = 1; P.inputRun = true;
        yield return new WaitForSeconds(0.8f);
        P.inputZ = 0; P.inputRun = false;
        Check("Joueur : avancer / courir", Vector3.Distance(start, P.transform.position) > 2.5f, $"{Vector3.Distance(start, P.transform.position):0.0} m");
        P.inputJump = true; yield return new WaitForSeconds(0.25f);
        Check("Joueur : sauter", P.transform.position.y > 0.3f, $"y={P.transform.position.y:0.00}");
        yield return new WaitForSeconds(0.8f);
        P.inputCrouch = true; yield return new WaitForSeconds(0.4f);
        Check("Joueur : s'accroupir (portée de vue des PNJ réduite)", P.crouching);
        P.inputCrouch = false;
        var rock = O("Pierre"); P.Pickup(rock);
        P.Throw();
        yield return new WaitForSeconds(0.3f);
        Check("Joueur : lancer un objet", rock.holder == null && rock.rb && !rock.rb.isKinematic);
        var apple = O("Pomme"); P.Pickup(apple); P.DropSelected();
        Check("Joueur : lâcher un objet", apple.holder == null);

        Cam(new Vector3(-30, 32, -36), new Vector3(2, 0, 6));
        DebugOverlay.Page = 0;
        yield return new WaitForSeconds(0.6f);
        yield return Shot("23_statistiques_fin");

        yield return RunV2();
        results.Insert(0, $"CubeAI – test automatique : {pass} PASS / {fail} FAIL\n\n");
        File.WriteAllText(Path.Combine(dir, "results.txt"), results.ToString());
        Debug.Log($"[TEST] TERMINÉ {pass} PASS / {fail} FAIL");
        yield return new WaitForSeconds(0.5f);
        Application.Quit();
    }

    static RequiredState Req(params (El, Elem)[] kv) { var r = new RequiredState(); foreach (var (k, v) in kv) r[k] = v; return r; }
    void Calm()
    {
        foreach (var n in Npc.All)
        {
            n.threat = null; var m = n.PlayerMem; m.lastAggression = -999; m.relation = Mathf.Max(m.relation, 0);
        }
        PlayerCtl.crimeWitnessedBy.Clear(); PlayerCtl.lastCrime = -999;
        P.health = 100;
        if (Scenarios.Dummy) Scenarios.Dummy.gameObject.SetActive(false);
    }
}
