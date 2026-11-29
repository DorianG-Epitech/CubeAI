using System.Linq;
using UnityEngine;

/// Arbres MBT v2 : vie quotidienne. Comme les arbres des slides, ils ne décrivent que l'état requis
/// (décorateurs : posture, unstance, mains) et les actions ; la recherche d'état planifie les transitions.
public static class LifeTrees
{
    static Vector3? P(Vector3 v) => v;
    static float H => DayNight.Hour;

    /// Unstance sur un smart object choisi (avec la posture adaptée).
    static MNode Station(SoKind k, string unstance, string stance, float dur, System.Func<MbtCtx, WObj, bool> filter = null, string anim = null, System.Func<MbtCtx, bool> until = null)
    {
        var u = ActionDb.Unstance(unstance);
        string loop = anim ?? (u != null ? u.Loop : unstance);
        MNode act = Deco.Element(El.Unstance, unstance, "so").Add(new AnimActionNode(loop, dur, Urgency.Default, until));
        if (stance != "debout") act = Deco.Stance("so", stance).Add(act);
        return new SequenceNode($"{(u != null ? u.Label : unstance)}").Add(
            new DoNode("oublier l'ancien SO", c => c.bb.Set("so", VarType.Wuid, -1)),
            new SelectSoNode(k, "so", filter, true, $"Choisir {k} → so"),
            act);
    }
    static bool Mine(MbtCtx c, WObj o) => o.family == null || o.family == c.npc.family;
    static bool Fam(MbtCtx c, WObj o) => c.npc.family != null && o.family == c.npc.family;

    public static MNode Build(string name, Npc npc)
    {
        if (name.StartsWith("U:"))
        {
            var u = ActionDb.Unstance(name.Substring(2));
            if (u == null) return null;
            return new LoopNode(-1, null, $"Test : {u.Label}").Add(Station(u.Kind, u.Name, u.Stance ?? "debout", 6f));
        }
        switch (name)
        {
            case "Rester":
                return new LoopNode(-1, null, "Rester (vie v2 désactivée)").Add(new AnimActionNode("LookAround", 4f));

            case "Temps libre":
                return new LoopNode(-1, null, "Temps libre").Add(new SelectorNode("Activité au hasard").Add(
                    new SequenceNode("S'adosser au mur").Add(new CondNode("35 %", c => Random.value < 0.35f), Station(SoKind.LeanSpot, "LeanIdle", "appuye", 15f)),
                    new SequenceNode("S'asseoir sur la place").Add(new CondNode("30 %", c => Random.value < 0.45f), Station(SoKind.Bench, "SittingShitty", "assis", 14f, (c, o) => !o.interior && !WorldBuilder.SeatSets.ContainsKey(o.wuid) && o.label.Contains("place"))),
                    new SequenceNode("Assis par terre").Add(new CondNode("25 %", c => Random.value < 0.3f), Station(SoKind.GroundSpot, "SitGround", "assis", 12f)),
                    new SequenceNode("Se promener").Add(new MoveToNode("un point du village", c => P(WorldBuilder.RandomVillagePoint(20))), new AnimActionNode("LookAround", 3f))));

            case "Boire":
                return new SequenceNode("Boire (soif)").Add(
                    Station(SoKind.Well, "DrawWater", "debout", 4f),
                    new AnimActionNode("Drink", 2.5f),
                    new DoNode("Désaltéré", c => { c.npc.thirst = 0; c.npc.Say("Ahh, de l'eau fraîche."); }));
            case "Se laver":
                return new SequenceNode("Se laver").Add(Station(SoKind.Basin, "WashSelf", "debout", 6f), new DoNode("Propre", c => { c.npc.dirt = 0; }));
            case "Garder le lit":
                return new SequenceNode("Garder le lit (malade)").Add(
                    new SetVarNode("lit", VarType.Wuid, c => c.npc.bed ? c.npc.bed.wuid : -1), new CondNode("a un lit", c => c.npc.bed),
                    Deco.Stance("lit", "allonge").Add(new AnimActionNode("Sleep", 40f, Urgency.Default, c => !c.npc.Sick)));
            case "Se faire soigner":
                return new SequenceNode("Aller chez la guérisseuse").Add(
                    new CondNode("guérisseuse en vie", c => WorldBuilder.Healer && !WorldBuilder.Healer.dead),
                    new MoveToNode("la guérisseuse", c => WorldBuilder.Healer ? WorldBuilder.Healer.transform.position : (Vector3?)null, false, 1.6f),
                    new SayNode("Demander", c => $"{WorldBuilder.Healer.displayName}, je ne me sens pas bien..."),
                    new WaitNode(2f),
                    new DoNode("Soins (4 sous)", c =>
                    {
                        var hl = WorldBuilder.Healer; var n = c.npc;
                        n.goapWorld.money -= 4; hl.goapWorld.money += 4; n.sickness = 0; n.health = n.maxHealth;
                        hl.Say(hl.pers.A > 0.5f ? "Bois cette tisane, et repose-toi." : "Avale ça. Et ne reviens pas trop vite.");
                        n.RelTo(hl).friendship += 8; n.Remember($"{hl.displayName} m'a soigné", 0.4f);
                        GameLog.Add($"[SANTÉ] {hl.displayName} soigne {n.displayName}.");
                    }),
                    new AnimActionNode("Drink", 2f));
            case "Se recueillir":
                return new SequenceNode("Se recueillir sur une tombe").Add(
                    Station(SoKind.Grave, "Mourn", "agenouille", 18f, (c, o) => !c.npc.mournFor || o.label.Contains(c.npc.mournFor.displayName) || !WObj.AllObjs.Any(x => x.so == SoKind.Grave && x.label.Contains(c.npc.mournFor.displayName))),
                    new DoNode("Deuil apaisé", c => { c.npc.mourning *= 0.6f; c.npc.Say($"Repose en paix..."); }));
            case "Pleurer":
                return new SequenceNode("Pleurer").Add(Station(SoKind.Bench, "Cry", "assis", 10f, (c, o) => !WorldBuilder.SeatSets.ContainsKey(o.wuid) && !o.label.StartsWith("Banc KCD")), new DoNode("Soulagé", c => c.npc.sadness *= 0.7f));
            case "Repas en famille":
                return new SequenceNode("Repas en famille").Add(
                    new DoNode("Créneau du repas", c => c.npc.MarkMeal()),
                    Station(SoKind.Chair, "FamilyMeal", "assis", 12f, Fam),
                    new DoNode("Rassasié (et liens familiaux)", c =>
                    {
                        var n = c.npc; n.hunger = 0; n.goapWorld.hungry = false; n.thirst = Mathf.Max(0, n.thirst - 40); n.loneliness = Mathf.Max(0, n.loneliness - 30);
                        foreach (var m in n.family.Alive) if (m != n && m.behavior == "Repas en famille") { n.RelTo(m).friendship += 2; }
                        n.joy = Mathf.Min(1, n.joy + 0.15f);
                    }));
            case "Messe":
                if (npc.role == Role.Priest)
                    return new SequenceNode("Célébrer la messe").Add(
                        new DoNode("cloche", c => { c.npc.MarkMass(); GameLog.Add("[ÉGLISE] La cloche sonne : la messe commence."); }),
                        Station(SoKind.Lectern, "Preach", "debout", -1, null, null, c => H >= 11 || H < 8),
                        new SayNode("Allez en paix. Amen."));
                return new SequenceNode("Assister à la messe").Add(
                    new DoNode("présent", c => c.npc.MarkMass()),
                    Station(SoKind.Pew, "PrayPew", "assis", -1, null, null, c => H >= 11 || H < 8),
                    new DoNode("Apaisé", c => { c.npc.joy = Mathf.Min(1, c.npc.joy + 0.2f); c.npc.sadness *= 0.7f; c.npc.Say("Amen."); }));
            case "Prier":
                return new SequenceNode("Prière du matin").Add(new DoNode("jour", c => c.npc.MarkPray()), Station(SoKind.Altar, "Pray", "agenouille", 20f));
            case "S'abriter":
                return new SequenceNode("S'abriter de la pluie").Add(
                    new SayNode("Abri", c => c.npc.pers.N > 0.6f ? "Vite, à l'abri !" : "Il pleut, rentrons."),
                    new MoveToNode("un abri", c => P(WorldBuilder.ShelterFor(c.npc)), true, 0.8f),
                    new LoopNode(-1, c => !Weather.Raining, "Attendre la fin de la pluie").Add(new AnimActionNode("LookAround", 4f)));
            case "Se chauffer":
                return new SequenceNode("Se chauffer").Add(Station(SoKind.Fireplace, "WarmHands", "debout", 15f, Mine), new DoNode("Réchauffé", c => { c.npc.wet = 0; }));
            case "Lire":
                return new SequenceNode("Lire").Add(Station(SoKind.Chair, "Read", "assis", 25f, Mine), new DoNode("Diverti", c => c.npc.boredom = Mathf.Max(0, c.npc.boredom - 40)));

            // ------------------------------------------------------------ conversations PNJ ↔ PNJ
            case "Bavarder":
                return new SequenceNode("Bavarder avec quelqu'un").Add(
                    new SetVarNode("ami", VarType.NpcRef, c => c.npc.PickChatPartner()),
                    new CondNode("quelqu'un avec qui parler", c => c.bb.Get<Npc>("ami")),
                    new MoveToNode("l'ami", c => { var a = c.bb.Get<Npc>("ami"); return a ? a.transform.position : (Vector3?)null; }, false, 1.7f),
                    new SendMsgNode("l'ami", c => c.bb.Get<Npc>("ami"), "Discuter"),
                    new WaitNode(0.4f),
                    new CondNode("a accepté", c => { var a = c.bb.Get<Npc>("ami"); bool ok = a && a.chatPartner == c.npc; if (!ok) c.npc.nextChatAt = Time.time + 20; return ok; }),
                    new ChatNode());
            case "Écouter":
                return new FuncNode("Écouter son interlocuteur (garde sa posture)", c =>
                {
                    var p = c.npc.chatPartner;
                    if (!p || p.dead || Time.time > c.npc.chatUntil || p.behavior != "Bavarder") { c.npc.chatPartner = null; return NodeStatus.Success; }
                    if (c.npc.Arrived && c.npc.state[El.Stance].v == "debout" && c.npc.state[El.Unstance].v == "aucun") c.npc.FaceTowards(p.transform.position);
                    return NodeStatus.Running;
                });

            // ------------------------------------------------------------ métiers
            case "Prêtre":
                return new LoopNode(-1, null, "Prêtre").Add(new SelectorNode("Selon l'heure").Add(
                    new SequenceNode("Prier (matin / soir)").Add(new CondNode("6h-8h ou 18h-21h", c => H < 8 || H >= 18), Station(SoKind.Altar, "Pray", "agenouille", 25f)),
                    new SequenceNode("Écrire").Add(new CondNode("50 %", c => Random.value < 0.5f), Station(SoKind.Desk, "Write", "assis", 25f)),
                    new SequenceNode("Balayer l'église").Add(new CondNode("40 %", c => Random.value < 0.4f), Station(SoKind.SweepSpot, "Sweep", "debout", 15f, (c, o) => o.label.Contains("église"))),
                    Station(SoKind.Bookshelf, "ReadShelf", "debout", 12f, (c, o) => o.label.Contains("église"))));
            case "Guérisseuse":
                return new LoopNode(-1, null, "Guérisseuse").Add(new SelectorNode().Add(
                    new SequenceNode("Cueillir des herbes").Add(new CondNode("25 %", c => Random.value < 0.25f),
                        new MoveToNode("la lisière de la forêt", c => P(WorldBuilder.ForestEdge())), new AnimActionNode("PickUp", 3f), new SayNode("Du millepertuis, parfait.")),
                    Station(SoKind.Cauldron, "BrewPotion", "debout", 25f)));
            case "Marchand":
                return new SequenceNode("Tenir l'étal").Add(
                    new DoNode("oublier", c => c.bb.Set("so", VarType.Wuid, -1)),
                    new SelectSoNode(SoKind.Stall, "so"),
                    Deco.Element(El.Unstance, "SellStall", "so").Add(new LoopNode(-1, null, "Héler les clients").Add(new SequenceNode().Add(
                        new AnimActionNode("Haggle", 8f),
                        new DoNode("Crier", c => c.npc.Bark(new[] { "Pommes fraîches ! Carottes du jardin !", "Approchez, approchez !", "Le meilleur pain de Bohême !", "Prix d'ami pour toi, voyageur !" }[Random.Range(0, 4)]))))));
            case "Boulangère":
                return new LoopNode(-1, null, "Boulangère").Add(new SequenceNode().Add(
                    Station(SoKind.KneadTable, "Knead", "debout", 18f),
                    Station(SoKind.Oven, "Bake", "debout", 18f),
                    new DoNode("Pain chaud", c => { c.npc.Bark("Pain chaud ! Tout juste sorti du four !"); WorldBuilder.BakeBread(c.npc); })));
            case "Bûcheron":
                return new LoopNode(-1, null, "Bûcheron").Add(new SequenceNode().Add(
                    Station(SoKind.ChoppingBlock, "ChopWood", "debout", 22f),
                    new MoveToNode("le tas de bois", c => P(WorldBuilder.WoodPile)), new AnimActionNode("Carry", 2.5f), new AnimActionNode("Place", 1f)));
            case "Ménage":
                return new LoopNode(-1, null, "Ménage").Add(new SelectorNode("Corvée au hasard").Add(
                    new SequenceNode("Balayer").Add(new CondNode("30 %", c => Random.value < 0.3f), Station(SoKind.SweepSpot, "Sweep", "debout", 18f, Mine)),
                    new SequenceNode("Laver le linge au lavoir").Add(new CondNode("30 %", c => Random.value < 0.35f), Station(SoKind.WashTub, "WashLaundry", "agenouille", 22f)),
                    new SequenceNode("Nourrir les poules").Add(new CondNode("25 %", c => Random.value < 0.3f), Station(SoKind.Coop, "FeedChickens", "debout", 10f)),
                    Station(SoKind.Chair, "Sew", "assis", 22f, Mine)));
            case "Jouer":
                return new LoopNode(-1, null, "Jouer (enfant)").Add(new SelectorNode("Jeu").Add(
                    new SequenceNode("Chat perché").Add(new CondNode("un autre enfant", c => c.npc.OtherKid() && Random.value < 0.4f),
                        new SetVarNode("copain", VarType.NpcRef, c => c.npc.OtherKid()),
                        new SayNode("Attrape-moi !"),
                        new MoveToNode("le copain", c => { var k = c.bb.Get<Npc>("copain"); return k ? k.transform.position + Random.insideUnitSphere.Flat() * 3 : (Vector3?)null; }, true, 1f),
                        new MoveToNode("un coin de la place", c => P(WorldBuilder.RandomVillagePoint(10)), true, 1f), new SayNode("Hihi !")),
                    new SequenceNode("Osselets").Add(new CondNode("40 %", c => Random.value < 0.5f), Station(SoKind.GroundSpot, "PlayGround", "agenouille", 14f)),
                    new SequenceNode("Suivre un parent").Add(new CondNode("a un parent", c => c.npc.parents.Any(p => p && !p.dead)),
                        new MoveToNode("son parent", c => { var p = c.npc.parents.FirstOrDefault(x => x && !x.dead); return p ? p.transform.position : (Vector3?)null; }, false, 2f), new AnimActionNode("Wave", 1.5f)),
                    Station(SoKind.GroundSpot, "SitGround", "assis", 10f)));
            case "Mendier":
                return new SequenceNode("Mendier").Add(
                    new DoNode("oublier", c => c.bb.Set("so", VarType.Wuid, -1)),
                    new SelectSoNode(SoKind.BegSpot, "so"),
                    Deco.Stance("so", "agenouille").Add(Deco.Element(El.Unstance, "Beg", "so").Add(new LoopNode(-1, null, "Tendre la main").Add(new SequenceNode().Add(
                        new AnimActionNode("Beg", 6f),
                        new DoNode("Supplier", c => { if (c.npc.seesPlayer || Random.value < 0.3f) c.npc.Bark(new[] { "Un sou, par pitié...", "Dieu vous le rendra !", "J'ai faim, mon bon seigneur..." }[Random.Range(0, 3)]); }))))));
            case "Serveuse":
                return new LoopNode(-1, null, "Serveuse").Add(new SelectorNode().Add(
                    new SequenceNode("Essuyer une table").Add(new CondNode("50 %", c => Random.value < 0.5f), Station(SoKind.Table, "WipeTable", "debout", 8f, (c, o) => o.interior && o.label.StartsWith("Table"))),
                    new SequenceNode("Balayer la taverne").Add(new CondNode("50 %", c => Random.value < 0.5f), Station(SoKind.SweepSpot, "Sweep", "debout", 12f, (c, o) => o.label.Contains("taverne"))),
                    new SequenceNode("Passer voir les clients").Add(new MoveToNode("la salle", c => P(WorldBuilder.TavernFloor())), new SayNode("Serveuse", c => new[] { "Une autre bière ?", "Tout va bien ici ?", "Attention, c'est chaud !" }[Random.Range(0, 3)]), new WaitNode(2f))));
            case "Champs":
                return new LoopNode(-1, null, "Travail aux champs").Add(new SelectorNode().Add(
                    new SequenceNode("Désherber").Add(new CondNode("50 %", c => Random.value < 0.5f), Station(SoKind.FieldPlot, "Weed", "agenouille", 20f)),
                    Station(SoKind.FieldPlot, "Reap", "debout", 20f)));
            case "Traire":
                return Station(SoKind.Stool, "Milk", "assis", -1, (c, o) => o.label.Contains("traite"), null, c => H >= 7.5f);
            case "Pêcher":
                return new LoopNode(-1, null, "Pêcher").Add(new SequenceNode().Add(
                    Station(SoKind.FishingSpot, "Fish", "debout", 30f),
                    new DoNode("Prise ?", c => { if (Random.value < 0.4f) { c.npc.Say("Une belle truite !"); c.npc.goapWorld.food++; c.npc.joy = Mathf.Min(1, c.npc.joy + 0.2f); } else c.npc.Say("Ça ne mord pas aujourd'hui..."); })));
            case "Entraînement":
                return Station(SoKind.Dummy, "TrainDummy", "debout", -1, null, null, c => H >= 15);
            case "Soirée taverne":
                return new LoopNode(-1, c => H >= 23 || H < 6 || c.npc.goapWorld.money < 2, "Soirée à la taverne").Add(new SelectorNode("Boire, jouer, danser").Add(
                    new SequenceNode("Danser").Add(new CondNode("éméché et extraverti", c => c.npc.drunk > 0.35f && c.npc.pers.E > 0.5f && Random.value < 0.5f),
                        new MoveToNode("la piste", c => P(WorldBuilder.TavernFloor())), new AnimActionNode("Dance", 10f), new DoNode("fun", c => c.npc.boredom = Mathf.Max(0, c.npc.boredom - 25))),
                    new SequenceNode("Jouer aux dés").Add(new CondNode("joueur", c => Random.value < 0.3f + c.npc.pers.O * 0.3f),
                        Station(SoKind.Bench, "Dice", "assis", 18f, (c, o) => o.interior && !WorldBuilder.SeatSets.ContainsKey(o.wuid)),
                        new DoNode("Gagner / perdre", c => { var n = c.npc; int d = Random.value < 0.5f ? 1 : -1; n.goapWorld.money = Mathf.Max(0, n.goapWorld.money + d); n.Say(d > 0 ? "Double six ! Paie, paie !" : "Maudits dés..."); n.boredom = Mathf.Max(0, n.boredom - 25); if (d < 0) n.anger = Mathf.Min(1, n.anger + 0.15f); })),
                    new SequenceNode("Trinquer").Add(
                        Station(SoKind.Bench, "Toast", "assis", 15f, (c, o) => o.interior && !WorldBuilder.SeatSets.ContainsKey(o.wuid)),
                        new DoNode("Bière (2 sous)", c =>
                        {
                            var n = c.npc; n.goapWorld.money -= 2; if (WorldBuilder.Innkeeper) WorldBuilder.Innkeeper.goapWorld.money += 2;
                            n.drunk = Mathf.Min(1, n.drunk + 0.22f * (1.3f - n.pers.C)); n.thirst = 0; n.boredom = Mathf.Max(0, n.boredom - 20); n.joy = Mathf.Min(1, n.joy + 0.15f);
                            n.Say(new[] { "À la tienne !", "Santé !", "Na zdraví !" }[Random.Range(0, 3)]);
                        }))));
            case "Coucher les enfants":
                return new SequenceNode("Coucher les enfants").Add(
                    new SetVarNode("enfant", VarType.NpcRef, c => c.npc.children.FirstOrDefault(k => k && !k.dead && k.Child && k.behavior != "Dormir")),
                    new CondNode("un enfant debout", c => c.bb.Get<Npc>("enfant")),
                    new MoveToNode("l'enfant", c => { var k = c.bb.Get<Npc>("enfant"); return k ? k.transform.position : (Vector3?)null; }, false, 1.5f),
                    new SayNode("Au lit", c => $"Allez {c.bb.Get<Npc>("enfant").displayName}, au lit !"),
                    new SendMsgNode("l'enfant", c => c.bb.Get<Npc>("enfant"), "AuLit"),
                    new WaitNode(2f));
            case "Arrêter":
                return new SequenceNode("Arrêter le joueur (amende)").Add(
                    new MoveToNode("le joueur", c => PlayerCtl.I ? PlayerCtl.I.transform.position : (Vector3?)null, true, 1.8f),
                    new SayNode("Sommation", c => $"Halte ! Tu dois {PlayerCtl.I.wanted} sous d'amende, ou rendre ce que tu as volé."),
                    new FuncNode("Ouvrir le dialogue d'arrestation", c =>
                    {
                        var p = PlayerCtl.I; if (!p || p.wanted == 0) return NodeStatus.Success;
                        if (Vector3.Distance(p.transform.position, c.npc.transform.position) > 4) return NodeStatus.Failure;
                        if (!p.dialogNpc) p.OpenDialog(c.npc);
                        return NodeStatus.Success;
                    }),
                    new FuncNode("Attendre la réponse", c => { var p = PlayerCtl.I; return p && p.dialogNpc == c.npc && p.wanted > 0 ? NodeStatus.Running : NodeStatus.Success; }),
                    new DoNode("Refus = hostile", c => { var p = PlayerCtl.I; if (p && p.wanted > 0) { c.npc.PlayerMem.lastAggression = Time.time; c.npc.SetThreat(p, 30); c.npc.Say("Tu l'auras voulu !"); } }));
        }
        return null;
    }
}

/// Conversation PNJ ↔ PNJ : répliques alternées (relations, rumeurs, humeur, météo, famille).
public sealed class ChatNode : MNode
{
    int turn; float next; Npc other;
    public ChatNode() { title = "Conversation (répliques alternées)"; }
    protected override void OnEnter(MbtCtx c) { turn = 0; next = 0; other = c.bb.Get<Npc>("ami"); }
    protected override NodeStatus OnTick(MbtCtx c)
    {
        var me = c.npc;
        if (!other || other.dead || other.chatPartner != me || me.threat != null) return NodeStatus.Failure;
        if (me.Arrived && me.state[El.Stance].v == "debout" && me.state[El.Unstance].v == "aucun") me.FaceTowards(other.transform.position);
        me.chatPartner = other;
        if (Time.time < next) return NodeStatus.Running;
        int max = 4 + Mathf.RoundToInt((me.pers.E + other.pers.E) * 2);
        if (turn >= max) { me.Say(turn % 2 == 0 ? "Allez, à plus tard !" : "Bon, je te laisse."); return NodeStatus.Success; }
        var speaker = turn % 2 == 0 ? me : other; var listener = turn % 2 == 0 ? other : me;
        var line = speaker.ChatLine(listener, turn / 2);
        speaker.Say(line, 3.2f); speaker.PlayAnim("Talk", 3f);
        Info = $"{speaker.displayName} : {line}";
        GameLog.Add($"[DISCUSSION] {speaker.displayName} → {listener.displayName} : {line}");
        turn++; next = Time.time + 3.3f;
        return NodeStatus.Running;
    }
    protected override void OnExit(MbtCtx c)
    {
        var me = c.npc;
        if (other) other.Receive(new NpcMsg { type = "FinDiscussion", from = me });
        me.chatPartner = null; me.nextChatAt = Time.time + 40 + Random.value * 60;
    }
}
