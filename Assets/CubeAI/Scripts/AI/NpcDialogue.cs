using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Dialogue : les réponses dépendent de l'état, de la mémoire et de la relation du PNJ.
public partial class Npc
{
    public struct Opt { public int id; public string text; }

    public List<Opt> DialogueOptions(PlayerCtl p)
    {
        var l = new List<Opt>
        {
            new Opt { id = 1, text = "Bonjour !" },
            new Opt { id = 2, text = "Qu'est-ce que tu fais ?" },
            new Opt { id = 3, text = "Tu as faim ?" },
        };
        var it = p.Selected;
        if (it) l.Add(new Opt { id = 4, text = $"Tiens, je te donne : {it.label}" });
        l.Add(new Opt { id = 5, text = "Tu m'en veux ?" });
        l.Add(new Opt { id = 6, text = "Des nouvelles du village ?" });
        l.Add(new Opt { id = 7, text = Npc.ModelMode ? "Insulter : « Espèce de rustre mal dégrossi ! »" : "Insulter : « Espèce de cube mal équarri ! »" });
        if (p.HoldingWeapon) l.Add(new Opt { id = 8, text = "Menacer avec l'arme" });
        if (behavior == "Dormir" && state[El.Stance].v == "allonge") l.Add(new Opt { id = 9, text = "Le secouer pour le réveiller" });
        l.Add(new Opt { id = 0, text = "Au revoir." });
        LifeOptions(l, p);
        return l;
    }

    string CurrentActivity()
    {
        switch (behavior)
        {
            case "Manger": case "Faim (GOAP)": return "je m'occupe de mon estomac";
            case "Plumer": return "je plume des poulets";
            case "Cordonnier": return "je répare des chaussures";
            case "Forger": return "je forge";
            case "Aubergiste": return "je tiens l'auberge";
            case "Client taverne": return "je profite de la taverne";
            case "Patrouille": return "je patrouille";
            case "Guet": return "je surveille les murailles";
            case "Créneau": return "je repousse les bandits";
            case "Voyage à cheval": return "je fais ma tournée à cheval";
            case "Charrette": return "je transporte des marchandises";
            case "Vaisselle": return "je range la vaisselle";
            case "Dormir": return "j'essaie de dormir";
            case "Flâner": return "je me promène";
            case "Assis (KCD1)": case "Assis (KCD2)": return "je me repose sur ce banc";
            case "Discussion": return "je parle avec toi";
            case "Bavarder": case "Écouter": return chatPartner ? $"je discute avec {chatPartner.displayName}" : "je bavarde";
            case "Repas en famille": return "je mange en famille";
            case "Messe": return "j'assiste à la messe";
            case "Prêtre": return "je sers le Seigneur";
            case "Bûcheron": return "je coupe du bois";
            case "Boulangère": return "je fais le pain";
            case "Marchand": return "je tiens mon étal";
            case "Guérisseuse": return "je prépare des remèdes";
            case "Ménage": return "je m'occupe de la maison";
            case "Jouer": return "je joue !";
            case "Mendier": return "je mendie, un sou s'il vous plaît";
            case "Soirée taverne": return "je bois un coup à la taverne";
            case "S'abriter": return "je m'abrite de la pluie";
            case "Se chauffer": return "je me réchauffe près du feu";
            case "Garder le lit": return "je suis malade, je garde le lit";
            case "Se faire soigner": return "je vais voir la guérisseuse";
            case "Se recueillir": return "je me recueille sur une tombe";
            case "Boire": return "je vais boire un peu d'eau";
            case "Se laver": return "je fais ma toilette";
            case "Arrêter": return "je viens t'arrêter";
            case "Serveuse": return "je sers les clients";
            case "Champs": return "je travaille aux champs";
            case "Pêcher": return "je pêche";
        }
        return behavior.ToLower();
    }

    string StateSentence()
    {
        var s = new List<string>();
        var st = state[El.Stance];
        if (st.v == "assis") s.Add("je suis assis");
        else if (st.v == "allonge") s.Add("je suis couché");
        else if (st.v == "cheval") s.Add("je suis à cheval");
        else if (st.v == "charrette") s.Add("je suis sur la charrette");
        var l = WObj.Get(state[El.LeftHand].id); var r = WObj.Get(state[El.RightHand].id);
        if (l || r) s.Add("je tiens " + string.Join(" et ", new[] { l, r }.Where(x => x).Select(x => x.label)));
        if (state[El.Unstance].v != "aucun" && unstanceData != null) s.Add("je suis occupé (" + unstanceData.Label.ToLower() + ")");
        if (state[El.HorseUsage].v != "aucun") s.Add("j'ai réservé " + WObj.Get(state[El.HorseUsage].id)?.label);
        if (state[El.ItemSetAside].v != "aucun") s.Add("je dois remettre " + WObj.Get(state[El.ItemSetAside].id)?.label + " à sa place");
        return s.Count == 0 ? "" : " Là, " + string.Join(", ", s) + ".";
    }

    public string Answer(int id, PlayerCtl p)
    {
        var m = PlayerMem;
        bool asleep = behavior == "Dormir" && state[El.Stance].v == "allonge";
        bool hostile = Hostile(p);
        if (asleep && id != 9 && id != 0) return "Zzz... zzz... (il dort profondément)";
        if (id >= 40 && id <= 42 && LifeAnswer(id, p, out var law)) return law;
        if (hostile && id != 4 && id != 0) return m.aggressions > 0 ? "Tu oses me parler après m'avoir frappé ?! Dégage !" : "Je n'ai rien à te dire, brigand.";
        if (id >= 20 && LifeAnswer(id, p, out var la)) return la;
        switch (id)
        {
            case 1:
                m.talks++; m.relation += 2;
                if (m.relation > 50) return $"Ah, mon ami ! Toujours un plaisir. Moi c'est {displayName}, tu te souviens ?";
                if (m.aggressions > 0) return $"Bonjour... Je n'ai pas oublié que tu m'as frappé {m.aggressions} fois.";
                if (m.talks > 3) return "Re-bonjour. Tu es bavard, toi.";
                if (Life.Enabled && job != "") return friendliness > 0.5f ? $"Bonjour ! Je m'appelle {displayName}, je suis {job} ici. Bienvenue au village." : $"Mouais. Bonjour. {displayName}, {job}.";
                return friendliness > 0.5f ? $"Bonjour ! Je m'appelle {displayName}. Bienvenue au village des cubes." : $"Mouais. Bonjour. {displayName}.";
            case 2:
            {
                var a = CurAction;
                string planTxt = plan != null && plan.Count > 0 && Busy ? $" Mon plan : {string.Join(" → ", plan.Skip(planIdx).Take(4).Select(x => x.name))}." : "";
                return $"En ce moment {CurrentActivity()}.{StateSentence()}{planTxt}";
            }
            case 3:
            {
                var w = goapWorld;
                if (!w.hungry) return $"Non merci, ça va (faim {hunger:0} %).";
                var pl = Goap.Solve(this);
                return $"Oh oui (faim {hunger:0} %) ! J'ai {w.money} sous, {w.ingredients} ingrédient(s) et {w.food} portion(s). Mon plan : {pl}.";
            }
            case 4: return ReceiveGift(p);
            case 5:
                if (m.aggressions == 0 && m.relation >= 0) return m.gifts > 0 ? $"T'en vouloir ? Tu m'as fait {m.gifts} cadeau(x) ! (relation {m.relation:0})" : $"Non, pourquoi ? On se connaît à peine. (relation {m.relation:0})";
                return $"Tu m'as frappé {m.aggressions} fois, insulté {m.insults} fois, offert {m.gifts} cadeau(x). Relation : {m.relation:0}.";
            case 6: return Gossip();
            case 7:
                m.insults++; m.relation -= 15;
                if (Life.Enabled) { PlayerDeed("insulte", $"a insulté {displayName}", -0.3f, this, 10); anger = Mathf.Min(1, anger + 0.4f * (1.2f - pers.A)); }
                if (WantsFight && m.relation < -30) { SetThreat(p, 20); m.lastAggression = Time.time; return "Répète un peu pour voir ?! (il passe à l'attaque)"; }
                return m.relation < -20 ? "Va-t'en, malotru !" : "Charmant... vraiment charmant.";
            case 8:
                m.relation -= 25; m.lastAggression = Time.time;
                PlayerCtl.lastCrime = Time.time; PlayerCtl.crimeWitnessedBy.Add(this);
                SetThreat(p, 25);
                if (WantsFight) return role == Role.Guard || role == Role.WallGuard ? "Menacer un garde ? Grave erreur !" : "Tu crois me faire peur ? En garde !";
                CallForHelp(p);
                return "Non, pitié ! Gardes ! GARDES !";
            case 9:
                m.relation -= 5;
                forcedWakeUntil = Time.time + 20;
                return "Hein ?! Quoi ?! ...Laisse-moi dormir, il fait nuit !";
            case 0:
                return m.relation > 30 ? "À bientôt, l'ami !" : "Au revoir.";
        }
        return "...";
    }
    public float forcedWakeUntil;

    public string Answer(string free, PlayerCtl p)
    {
        var t = free.ToLowerInvariant();
        if (t.Contains("bonjour") || t.Contains("salut")) return Answer(1, p);
        if (t.Contains("faim") || t.Contains("manger")) return Answer(3, p);
        if (t.Contains("fais") || t.Contains("quoi")) return Answer(2, p);
        if (t.Contains("cheval")) { var h = WObj.AllObjs.Where(o => o.so == SoKind.Horse).Select(o => o.label + (o.reservedBy ? $" (réservé par {o.reservedBy.displayName})" : " (libre)")); return "Les chevaux : " + string.Join(", ", h) + "."; }
        if (t.Contains("merci")) { PlayerMem.relation += 1; return "De rien !"; }
        if (t.Contains("idiot") || t.Contains("nul") || t.Contains("con")) return Answer(7, p);
        if (t.Contains("aide") || t.Contains("bandit")) return WorldBuilder.BanditsNear(80) ? "Des bandits ! Les gardes sont sur les remparts !" : "Les bandits attaquent parfois la nuit. Les gardes tirent depuis les créneaux.";
        if (t.Contains("nom")) return $"Je m'appelle {displayName}.";
        return "Hein ? Je ne comprends pas ce que tu racontes.";
    }

    string Gossip()
    {
        var others = All.Where(n => n != this && n.role != Role.Bandit).ToList();
        var aggr = others.Where(n => n.PlayerMem.aggressions > 0).ToList();
        if (aggr.Count > 0) return $"Il paraît que tu as frappé {aggr[0].displayName}... Les gens parlent, tu sais.";
        var g = others[Random.Range(0, others.Count)];
        return $"{g.displayName} ? En ce moment, {g.displayName} {g.CurrentActivity().Replace("je m'", "s'").Replace("j'", "").Replace("je ", "")}.";
    }

    /// Don d'objet : modifie l'état / le monde GOAP et donc les plans du PNJ.
    public string ReceiveGift(PlayerCtl p)
    {
        var it = p.Selected;
        if (!it) return "Tu ne tiens rien.";
        var m = PlayerMem;
        m.gifts++;
        string ans;
        switch (it.cat)
        {
            case ItemCat.Food:
                goapWorld.food++; m.relation += goapWorld.hungry ? 25 : 12;
                ans = goapWorld.hungry ? $"Merci ! Justement j'avais faim, je vais manger ça." : "Merci, je le garde pour plus tard.";
                p.Consume(it); break;
            case ItemCat.Ingredient:
                goapWorld.ingredients++; m.relation += 12;
                ans = "Des ingrédients ! Je pourrai cuisiner au lieu de payer l'aubergiste."; p.Consume(it); break;
            case ItemCat.Money:
                goapWorld.money += it.value; m.relation += 18;
                ans = $"{it.value} sous ? Merci beaucoup !"; p.Consume(it); break;
            case ItemCat.Weapon:
            case ItemCat.Light:
                p.ForceRelease(it);
                GiveOwned(it);
                m.relation += 15;
                if (it.cat == ItemCat.Weapon) bravery = Mathf.Max(bravery, 0.6f);
                ans = it.cat == ItemCat.Weapon ? $"Une arme ({it.label}) ? Avec ça, je pourrai me défendre au lieu de fuir !" : "Une torche ! Je la sortirai la nuit quand je serai dehors.";
                break;
            default:
                p.ForceRelease(it);
                if (homeStash) it.Stash(homeStash); else it.gameObject.SetActive(false);
                m.relation += 5;
                ans = $"Euh... merci pour {it.label} ? Je le range dans mon coffre.";
                break;
        }
        goapVersion++;
        if (Life.Enabled) { PlayerDeed("cadeau", $"a offert {it.label} à {displayName}", 0.4f, this, 10); joy = Mathf.Min(1, joy + 0.3f); }
        GameLog.Add($"Le joueur donne {it.label} à {displayName} → {goapWorld}");
        return ans;
    }
}
