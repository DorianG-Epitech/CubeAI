using System.Linq;
using UnityEngine;

/// Bibliothèque d'arbres MBT (slides 66-71 : manger, plumer, client de taverne, s'asseoir...).
/// Les arbres ne décrivent QUE l'état requis (décorateurs) et les actions : jamais comment y arriver.
public static class Trees
{
    static Vector3? P(Vector3 v) => v;

    public static MNode Build(string name, Npc npc)
    {
        switch (name)
        {
            // ---------------------------------------------------------------- slides 41-52 : manger au bol
            case "Manger":
                return new SelectorNode("Manger").Add(new SequenceNode("Manger à table (slides 41-52)").Add(
                    new SelectSoNode(SoKind.Bench, "banc", (c, o) => WorldBuilder.SeatSets.ContainsKey(o.wuid) && (o.user == null || o.user == c.npc), true, "Choisir une place à table → banc"),
                    new DoNode("Variables bol / cuillère / fourchette", c =>
                    {
                        var set = WorldBuilder.SeatSets[c.bb.Get("banc", -1)];
                        c.bb.Set("bol", VarType.Wuid, set.bowl.wuid); c.bb.Set("cuillere", VarType.Wuid, set.spoon.wuid); c.bb.Set("fourchette", VarType.Wuid, set.fork.wuid);
                    }),
                    Deco.Stance("banc", "assis").Add(
                        Deco.Hand("bol", El.LeftHand).Add(
                            Deco.Hand("cuillere", El.RightHand).Add(
                                new SequenceNode().Add(
                                    Deco.Hand("fourchette", El.RightHand).Add(new AnimActionNode("EatFromBowl", 3.5f)),
                                    new AnimActionNode("EatFromBowl", 3.5f))))),
                    new DoNode("Rassasié", c => { c.npc.hunger = 0; c.npc.goapWorld.hungry = false; }),
                    // débarrasser : on veut les mains vides, la posture n'est pas imposée
                    Deco.EmptyHand(El.LeftHand).Add(Deco.EmptyHand(El.RightHand).Add(new AnimActionNode("Burp", 0.8f)))),
                    // repli : toutes les places avec couverts sont prises -> manger debout, sur le pouce
                    new SequenceNode("Manger sur le pouce (aucune place libre)").Add(
                        Deco.Stance(null, "debout").Add(Deco.EmptyHand(El.RightHand).Add(new AnimActionNode("EatStanding", 3f))),
                        new DoNode("Rassasié", c => { c.npc.hunger = 0; c.npc.goapWorld.hungry = false; })));

            case "Cuisiner":
                return new SequenceNode("Cuisiner").Add(
                    new SelectSoNode(SoKind.Stove, "fourneau", null, false),
                    new SendMsgNode("fourneau", c => c.bb.Obj("fourneau"), "allumer"),
                    Deco.Element(El.Unstance, "Cooking", "fourneau").Add(new AnimActionNode("Cooking", 5f)),
                    new SendMsgNode("fourneau", c => c.bb.Obj("fourneau"), "éteindre"),
                    new SayNode("Hmm, ça sent bon !"));

            // ---------------------------------------------------------------- client de taverne (slide 68) + commande GOAP
            case "Commander":
            case "Client taverne":
            {
                bool beer = name == "Client taverne";
                var seq = new SequenceNode(beer ? "Client de taverne (slide 68)" : "Commander à manger").Add(
                    new SelectSoNode(SoKind.Bench, "banc", (c, o) => o.interior && !WorldBuilder.SeatSets.ContainsKey(o.wuid) && (o.user == null || o.user == c.npc), true, "Choisir une place libre à la taverne"),
                    Deco.Stance("banc", "assis").Add(new SequenceNode("Assis à table").Add(
                        new AnimActionNode("Wave", 1.2f),
                        new SetVarNode("commande", VarType.FoodOrder, c => new FoodOrder { customerId = c.npc.GetInstanceID(), dish = beer ? "bière" : "repas", price = beer ? 2 : Goap.OrderPrice }),
                        new SendMsgNode("aubergiste", c => WorldBuilder.Innkeeper, "Commande", c => c.bb.Get<FoodOrder>("commande")),
                        new WaitMsgNode("Servi", null, 50),
                        new DoNode("Payer", c => { var o = c.bb.Get<FoodOrder>("commande"); c.npc.goapWorld.money = Mathf.Max(0, c.npc.goapWorld.money - (beer ? o.price : 0)); if (WorldBuilder.Innkeeper) WorldBuilder.Innkeeper.goapWorld.money += o.price; }),
                        beer ? (MNode)new SetVarNode("chope", VarType.Wuid, c => c.npc.state[El.RightHand].id >= 0 ? c.npc.state[El.RightHand].id : WorldBuilder.Beer.wuid) : new WaitNode(0.1f),
                        beer ? (MNode)Deco.Hand("chope", El.RightHand).Add(new AnimActionNode("Drink", 6f)) : new SayNode("Merci pour le repas !"))));
                if (beer) seq.Add(Deco.EmptyHand(El.RightHand).Add(new AnimActionNode("Burp", 0.8f)), new WaitNode(4f));
                return seq;
            }
            case "Aubergiste":
                return new LoopNode(-1, null, "Aubergiste").Add(new SelectorNode("Servir ou travailler").Add(
                    new SequenceNode("Servir une commande").Add(
                        new WaitMsgNode("Commande", "cmd", 6),
                        new SendMsgNode("fourneau", c => WorldBuilder.Stove, "allumer"),
                        new SetVarNode("plat", VarType.Wuid, c => (c.bb.Get<FoodOrder>("cmd").dish == "bière" ? WorldBuilder.Beer : WorldBuilder.Bread).wuid),
                        Deco.Hand("plat", El.RightHand).Add(new SequenceNode("Apporter").Add(
                            new AnimActionNode("Carry", 0.4f),
                            new MoveToNode("le client", c => { var n = c.bb.Get<Npc>("cmd_from"); return n ? n.transform.position : (Vector3?)null; }, false, 1.3f),
                            new SayNode("Voilà pour vous !"),
                            new DoNode("Remettre au client (transfert d'objet)", c =>
                            {
                                var cust = c.bb.Get<Npc>("cmd_from"); var item = c.bb.Obj("plat");
                                if (!cust || !item) return;
                                if (item == WorldBuilder.Beer && cust.state[El.RightHand].v == "vide")
                                {
                                    c.npc.ReleaseFromHand(item);
                                    cust.ReceiveItemInHand(item, El.RightHand);
                                }
                            }),
                            new SendMsgNode("le client", c => c.bb.Get<Npc>("cmd_from"), "Servi"))),
                        new SendMsgNode("fourneau", c => WorldBuilder.Stove, "éteindre"),
                        Deco.EmptyHand(El.RightHand).Add(new AnimActionNode("Wipe", 0.6f))),
                    new SequenceNode("Tirer une bière").Add(
                        new SelectSoNode(SoKind.Barrel, "baril", null, false),
                        Deco.Element(El.Unstance, "FillBeer", "baril").Add(new AnimActionNode("Tapping", 4f)))));

            // ---------------------------------------------------------------- slide 67 : plumer + cordonnier (unstances générées)
            case "Plumer":
                return new SequenceNode("Plumer des poulets (slide 67)").Add(
                    new SelectSoNode(SoKind.Stool, "tabouret", (c, o) => o.label.Contains("ferme")),
                    Deco.Stance("tabouret", "assis").Add(Deco.Element(El.Unstance, "PluckFeathers", "tabouret").Add(new AnimActionNode("Plucking", 25f))));
            case "Cordonnier":
                return new SequenceNode("Cordonnier").Add(
                    new SelectSoNode(SoKind.Stool, "tabouret", (c, o) => o.label.Contains("atelier")),
                    Deco.Stance("tabouret", "assis").Add(Deco.Element(El.Unstance, "ShoeMaking", "tabouret").Add(new AnimActionNode("Schumacher", 25f))));
            case "Forger":
                return new SequenceNode("Forger").Add(
                    new SelectSoNode(SoKind.Workbench, "etabli"),
                    Deco.Element(El.Unstance, "Forging", "etabli").Add(new AnimActionNode("Forging", 20f)));
            case "Travailler":
                return npc.role == Role.Farmer ? Build("Plumer", npc) : new SequenceNode("Travailler (puiser de l'eau)").Add(
                    new SelectSoNode(SoKind.Well, "puits", null, false),
                    Deco.Element(El.Unstance, "DrawWater", "puits").Add(new AnimActionNode("Pulling", 6f)));
            case "Acheter":
                return new SequenceNode("Acheter des ingrédients").Add(
                    new MoveToNode("l'étal du marché", c => P(WorldBuilder.MarketPos)),
                    new AnimActionNode("Haggle", 2.5f),
                    new SayNode("Deux carottes, s'il vous plaît."));

            // ---------------------------------------------------------------- dormir (slide 38 : lit + vêtements enlevés)
            case "Dormir":
                return new SequenceNode("Dormir").Add(
                    new SetVarNode("lit", VarType.Wuid, c => c.npc.bed ? c.npc.bed.wuid : -1),
                    new CondNode("a un lit", c => c.npc.bed),
                    Deco.Stance("lit", "allonge").Add(Deco.Element(El.Equipment, "sous-vetements").Add(
                        new AnimActionNode("Sleep", -1, Urgency.Default, c => !(DayNight.Hour >= 20 || DayNight.Hour < 6) || Time.time < c.npc.forcedWakeUntil))),
                    Deco.Element(El.Equipment, "vetements").Add(new AnimActionNode("Stretch", 1f)));

            case "Flâner":
                return new LoopNode(-1, null, "Flâner").Add(new SequenceNode().Add(
                    new MoveToNode("un point du village", c => P(WorldBuilder.RandomVillagePoint())),
                    new SelectorNode("Activité").Add(
                        new SequenceNode("S'avachir sur un banc").Add(
                            new CondNode("envie de s'asseoir (35 %)", c => Random.value < 0.35f),
                            new SelectSoNode(SoKind.Bench, "banc", (c, o) => !o.interior && !WorldBuilder.SeatSets.ContainsKey(o.wuid) && o.label.Contains("place")),
                            Deco.Stance("banc", "assis").Add(Deco.Element(El.Unstance, "SittingShitty", "banc").Add(new AnimActionNode("SittingShitty", 8f)))),
                        new SequenceNode("Saluer quelqu'un").Add(
                            new CondNode("quelqu'un à proximité", c => Near(c.npc) != null),
                            new SetVarNode("voisin", VarType.NpcRef, c => Near(c.npc)),
                            new SayNode("Saluer", c => $"Salut {c.bb.Get<Npc>("voisin").displayName} !"),
                            new SendMsgNode("voisin", c => c.bb.Get<Npc>("voisin"), "Salut"),
                            new WaitNode(2f)),
                        new WaitNode(2.5f))));

            case "Vaisselle":
                return new SequenceNode("Ranger la vaisselle").Add(
                    new SetVarNode("bol", VarType.Wuid, c => WorldBuilder.HanaBowl.wuid),
                    Deco.Hand("bol", El.LeftHand).Add(new LoopNode(-1, null, "Essuyer").Add(new SequenceNode().Add(
                        new AnimActionNode("Wipe", 3f),
                        new MoveToNode("un point du village", c => P(WorldBuilder.RandomVillagePoint(14))),
                        new AnimActionNode("Wipe", 3f)))));

            // ---------------------------------------------------------------- gardes
            case "Patrouille":
                return new SequenceNode("Patrouille").Add(
                    Deco.Element(El.Equipment, "armure").Add(new AnimActionNode("Ready", 0.5f)),
                    new LoopNode(-1, null, "Points de patrouille").Add(new SequenceNode().Add(
                        new SetVarNode("wp", VarType.Int, c => (c.bb.Get("wp", -1) + 1) % WorldBuilder.Waypoints.Length),
                        new MoveToNode("point de patrouille", c => P(WorldBuilder.Waypoints[c.bb.Get("wp", 0)])),
                        new AnimActionNode("LookAround", 2f))));
            case "Guet":
                return new SequenceNode("Guet sur le rempart").Add(
                    new MoveToNode("son poste", c => c.npc.workSo ? c.npc.workSo.ApproachPos : (Vector3?)null),
                    new LoopNode(-1, null, "Surveiller").Add(new AnimActionNode("Watch", 6f)));
            case "Créneau":
            {
                bool bow = npc.owned.Any(o => o.item == ItemKind.Bow);
                var root = new SequenceNode(bow ? "Créneau : arc (slide 32)" : "Créneau : rochers (slide 32)").Add(
                    new SetVarNode("creneau", VarType.Wuid, c => c.npc.workSo ? c.npc.workSo.wuid : -1));
                if (bow)
                    root.Add(new SetVarNode("arc", VarType.Wuid, c => c.npc.owned.First(o => o.item == ItemKind.Bow).wuid),
                        Deco.Hand("arc", El.RightHand).Add(Deco.Element(El.Minigame, "arc", "creneau").Add(
                            new AnimActionNode("ShootLoop", -1, Urgency.Fast, c => !WorldBuilder.BanditsNear(50)))));
                else
                    root.Add(Deco.EmptyHand(El.LeftHand).Add(Deco.EmptyHand(El.RightHand).Add(Deco.Element(El.Minigame, "rochers", "creneau").Add(
                        new AnimActionNode("ThrowRocks", -1, Urgency.Fast, c => !WorldBuilder.BanditsNear(50))))));
                return root;
            }
            case "Confisquer":
                return new SequenceNode("Confisquer l'arme du joueur").Add(
                    new SayNode("Hé toi ! Range cette arme !"),
                    new MoveToNode("le joueur", c => PlayerCtl.I ? PlayerCtl.I.transform.position : (Vector3?)null, false, 1.6f),
                    new FuncNode("Confisquer (événement : ObjetsÀRendre)", c =>
                    {
                        var p = PlayerCtl.I;
                        if (!p || !p.HoldingWeapon) return NodeStatus.Success;
                        var w = p.Selected;
                        p.ForceRelease(w);
                        if (!c.npc.ReceiveItemInHand(w, El.LeftHand, true)) { w.Drop(p.transform.position + Vector3.up, Vector3.zero); return NodeStatus.Failure; }
                        c.npc.Say($"Je confisque {w.label}. Tu pourras la récupérer au poste de garde... ou pas.");
                        GameLog.Add($"{c.npc.displayName} confisque {w.label} (ObjetsÀRendre)");
                        return NodeStatus.Success;
                    }));
            case "Ranger confisqué":
                return new SequenceNode("Ranger les objets confisqués").Add(
                    Deco.Element(El.ItemsToReturn, "aucun").Add(new AnimActionNode("Store", 0.8f)));

            // ---------------------------------------------------------------- cheval / charrette (slide 33 : réservation)
            case "Voyage à cheval":
                return new SequenceNode("Voyage à cheval").Add(
                    new SelectSoNode(SoKind.Horse, "cheval", (c, o) => true, true, "Réserver un cheval"),
                    Deco.Stance("cheval", "cheval").Add(new SequenceNode("À cheval").Add(
                        new AnimActionNode("Ride", 0.3f),
                        new MoveToNode("les champs", c => P(WorldBuilder.FieldPos)),
                        new AnimActionNode("LookAtFields", 4f),
                        new MoveToNode("le village", c => P(WorldBuilder.RandomVillagePoint())),
                        new AnimActionNode("Ride", 2f))));
            case "Charrette":
                return new SequenceNode("Conduire la charrette").Add(
                    new SelectSoNode(SoKind.Cart, "charrette"),
                    Deco.Stance("charrette", "charrette").Add(new SequenceNode().Add(
                        new AnimActionNode("Drive", 0.3f),
                        new MoveToNode("les champs", c => P(WorldBuilder.FieldPos + new Vector3(6, 0, 0))),
                        new AnimActionNode("Unload", 3f),
                        new MoveToNode("le marché", c => P(WorldBuilder.MarketPos + new Vector3(3, 0, 3))),
                        new AnimActionNode("Unload", 3f))));

            // ---------------------------------------------------------------- slides 69-71 : s'asseoir KCD vs KCD2
            case "Assis (KCD2)":
                return new SequenceNode("Assis – KCD2 (arbre minimal, slide 71)").Add(
                    new SelectSoNode(SoKind.Bench, "banc", (c, o) => o.label.Contains("KCD2")),
                    Deco.Stance("banc", "assis").Add(new AnimActionNode("Sit", -1)));
            case "Assis (KCD1)":
                return new SequenceNode("Assis – KCD (In/Loop/Out, slides 13 & 69)").Add(
                    new SelectSoNode(SoKind.Bench, "banc", (c, o) => o.label.Contains("KCD1")),
                    new MoveToNode("le banc", c => c.bb.Obj("banc") ? c.bb.Obj("banc").ApproachPos : (Vector3?)null),
                    new Kcd1PlayAnimationNode("In : SitDown", 1.2f, n => n.Kcd1Sit(true, WObj.Get(n.run.ctx.bb.Get("banc", -1)))),
                    new Kcd1PlayAnimationNode("Loop : Sitting", -1));
            case "Nettoyage KCD1 (Out)":
                return new SequenceNode("Out – transition (nettoyage) obligatoire").Add(
                    new Kcd1PlayAnimationNode("Out : StandUp (nettoyage)", 2.5f, n => n.Kcd1Sit(false, null)));

            // ---------------------------------------------------------------- menaces
            case "Combat":
                return new SequenceNode("Combat").Add(
                    new SetVarNode("arme", VarType.Wuid, c => BestWeapon(c.npc)),
                    new CondNode("a une arme", c => c.bb.Get("arme", -1) >= 0),
                    Deco.Hand("arme", El.RightHand).Add(
                        Deco.Element(El.Combat, c => { var w = c.bb.Obj("arme"); return new Elem(w && w.item == ItemKind.Bow ? "distance" : "melee", Els.Invalid); }, "ElementDecorator (Combat = mêlée/distance)").Add(
                            new AnimActionNode("Combat", -1, Urgency.Fast, c => c.npc.threat == null))),
                    new AnimActionNode("Relax", 0.3f, Urgency.Fast));
            case "Fuite":
                return new SequenceNode("Fuite").Add(
                    Deco.Element(El.Stance, c => c.npc.state[El.Stance].v == "cheval" ? c.npc.state[El.Stance] : Els.Default(El.Stance), "StanceDecorator (debout ou cheval)").Add(new AnimActionNode("Panic", 0.2f, Urgency.Fast)),
                    new LoopNode(-1, c => c.npc.threat == null, "Fuir tant que menacé").Add(new SequenceNode().Add(
                        new MoveToNode("un endroit sûr", c => P(FleePoint(c.npc)), true, 1f),
                        new WaitNode(0.5f))));
            case "Discussion":
                return new FuncNode("Discussion avec le joueur (garde sa posture)", c => c.npc.talkingTo ? NodeStatus.Running : NodeStatus.Success, c => c.npc.PlayAnim("Talk", 9999));
            case "Attaque":
                return new LoopNode(-1, null, "Bandit : attaquer le village").Add(new SequenceNode().Add(
                    new MoveToNode("la place du village", c => P(WorldBuilder.VillageCenter + Random.insideUnitSphere.Flat() * 6), true, 2f),
                    new WaitNode(1f)));
            case "Faim (GOAP)":
                return new GoapHungerNode();
        }
        var lt = LifeTrees.Build(name, npc);
        if (lt != null) return lt;
        return new WaitNode(1f) { title = "Inconnu : " + name };
    }

    static Npc Near(Npc me) => Npc.All.FirstOrDefault(n => n != me && !n.dead && n.role != Role.Bandit && Vector3.Distance(n.transform.position, me.transform.position) < 4.5f && n.behavior != "Dormir");
    static int BestWeapon(Npc n)
    {
        var cur = WObj.Get(n.state[El.RightHand].id);
        var ws = n.owned.Where(o => o.cat == ItemCat.Weapon).ToList();
        if (ws.Count == 0) return -1;
        float d = n.threat != null ? Vector3.Distance(Npc.TargetPos(n.threat), n.transform.position) : 0;
        // sélection d'arme : arc si la cible est loin, sinon la plus forte en mêlée
        var bow = ws.FirstOrDefault(w => w.item == ItemKind.Bow);
        if (bow && d > 12 && n.role != Role.Bandit) return bow.wuid;
        return ws.Where(w => w.item != ItemKind.Bow).OrderByDescending(w => Items.Damage(w.item)).Select(w => w.wuid).DefaultIfEmpty(bow ? bow.wuid : -1).First();
    }
    static Vector3 FleePoint(Npc n)
    {
        var from = n.threat != null ? Npc.TargetPos(n.threat) : n.transform.position;
        var guard = Npc.All.Where(g => (g.role == Role.Guard) && !g.dead).OrderBy(g => Vector3.Distance(g.transform.position, n.transform.position)).FirstOrDefault();
        if (guard && Vector3.Distance(guard.transform.position, from) > 6) return guard.transform.position;
        var away = n.transform.position + Npc.Flat(n.transform.position - from) * 12;
        return WorldBuilder.ClampToVillage(away);
    }
    public static Vector3 Flat(this Vector3 v) { v.y = 0; return v; }
}
