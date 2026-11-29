using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Dialogue v2 : humeur, famille, rumeurs, achats, amendes, aumône, compliments ; ton selon la personnalité.
public partial class Npc
{
    void LifeOptions(List<Opt> l, PlayerCtl p)
    {
        if (!Life.Enabled) return;
        int at = Mathf.Max(0, l.Count - 1); // avant « Au revoir »
        var add = new List<Opt>();
        if ((role == Role.Guard || role == Role.WallGuard) && p.wanted > 0)
        {
            add.Add(new Opt { id = 40, text = $"Payer l'amende ({p.wanted} sous)" });
            if (p.slots.Any(s => s && (s.shop || s.stolenFrom))) add.Add(new Opt { id = 41, text = "Rendre les objets volés" });
            add.Add(new Opt { id = 42, text = "« Je ne paierai rien ! »" });
        }
        add.Add(new Opt { id = 20, text = "Comment vas-tu ?" });
        add.Add(new Opt { id = 21, text = "Parle-moi de ta famille." });
        add.Add(new Opt { id = 22, text = "Quelles sont les rumeurs ?" });
        foreach (var s in ShopStock().Take(5)) add.Add(new Opt { id = 100 + s.idx, text = $"Acheter {s.label} ({s.price} sous)" });
        if (job == "mendiant") add.Add(new Opt { id = 50, text = "Donner 1 sou" });
        add.Add(new Opt { id = 51, text = "Faire un compliment" });
        l.InsertRange(at, add);
    }

    /// Ce que vend ce PNJ : objets de l'étal (marchand) ou produits fabriqués (aubergiste, boulangère, guérisseuse).
    public List<(int idx, string label, int price, ItemKind k, WObj o)> ShopStock()
    {
        var res = new List<(int, string, int, ItemKind, WObj)>();
        int i = 0;
        foreach (var o in WObj.AllObjs.Where(o => o.shop == this && o.holder == null && o.gameObject.activeInHierarchy).OrderBy(o => o.wuid).Take(8)) res.Add((i++, o.label, o.price, o.item, o));
        void Make(ItemKind k) { res.Add((20 + (int)k, Items.Fr(k), Economy.Price(k), k, null)); }
        if (role == Role.Innkeeper || job == "serveuse") { Make(ItemKind.Beer); Make(ItemKind.Sausage); }
        if (job == "boulangère") Make(ItemKind.Bread);
        if (job == "guérisseuse") Make(ItemKind.Potion);
        return res;
    }

    string Tone(string s)
    {
        if (pers.A < 0.3f) s = s.TrimEnd('!', '.') + ". Et alors ?";
        else if (pers.E > 0.7f) s = s.TrimEnd('.') + " !";
        if (pers.N > 0.75f && Random.value < 0.5f) s += " Enfin... j'espère que ça va aller.";
        if (drunk > 0.5f) s = s.Replace("s", "ch") + " *hic*";
        return s;
    }

    bool LifeAnswer(int id, PlayerCtl p, out string ans)
    {
        ans = null;
        var m = PlayerMem;
        switch (id)
        {
            case 20:
            {
                var why = new List<string>();
                if (hunger > 60) why.Add("j'ai faim"); if (thirst > 60) why.Add("j'ai soif"); if (fatigue > 70) why.Add("je suis épuisé");
                if (Sick) why.Add("je suis malade"); if (Injured) why.Add("je suis blessé"); if (mourning > 0.2f && mournFor) why.Add($"je pleure {mournFor.displayName}");
                if (loneliness > 70) why.Add("je me sens seul"); if (boredom > 70) why.Add("je m'ennuie"); if (wet > 0.5f) why.Add("je suis trempé");
                if (drunk > 0.4f) why.Add("j'ai un peu trop bu");
                string mood = MoodValue > 0.3f ? "Très bien, merci" : MoodValue > -0.1f ? "Ça va" : "Pas très fort";
                ans = Tone($"{mood}" + (why.Count > 0 ? " : " + string.Join(", ", why) + "." : ".") + $" ({EmotionFr})");
                m.relation += pers.E > 0.5f ? 2 : 1;
                return true;
            }
            case 21:
            {
                if (family == null) { ans = "Je n'ai pas de famille ici..."; return true; }
                var s = new List<string>();
                if (spouse) s.Add($"{(spouse.female ? "ma femme" : "mon mari")} {spouse.displayName}{(spouse.dead ? " (paix à son âme)" : "")}");
                var kids = children.Where(c => c).ToList();
                if (kids.Count > 0) s.Add((kids.Count > 1 ? "mes enfants " : (kids[0].female ? "ma fille " : "mon fils ")) + string.Join(", ", kids.Select(c => $"{c.displayName} ({c.age:0} ans)")));
                var par = parents.Where(x => x).ToList();
                if (par.Count > 0) s.Add("mes parents " + string.Join(" et ", par.Select(x => x.displayName + (x.dead ? " (défunt)" : ""))));
                ans = Tone($"Nous sommes la famille {family.name}, {family.houseName}. " + (s.Count > 0 ? "Il y a " + string.Join(", ", s) + "." : "Je vis seul.") + $" J'ai {age:0} ans.");
                return true;
            }
            case 22:
            {
                var facts = knownFacts.Select(Rumors.Get).Where(f => f != null).OrderByDescending(f => f.day * 100 + Mathf.Abs(f.valence)).Take(3).ToList();
                if (facts.Count == 0) { ans = Gossip(); return true; }
                ans = "On raconte que " + string.Join(" ; ", facts.Select(f => f.aboutPlayer ? $"toi, l'étranger, tu {f.text}" : $"{f.subject?.displayName} {f.text}")) + ".";
                if (pers.Gossip > 0.6f) ans += " Mais tu ne l'as pas entendu de moi !";
                return true;
            }
            case 40:
                if (p.money < p.wanted) { ans = $"Tu n'as que {p.money} sous ? Rends ce que tu as volé, ou c'est le cachot !"; return true; }
                p.money -= p.wanted; goapWorld.money += p.wanted; GameLog.Add($"[LOI] Le joueur paie une amende de {p.wanted} sous à {displayName}.");
                bool had = p.slots.Any(x => x && x.stolenFrom); p.ReturnStolen(this);
                p.ClearCrimes(); m.relation += 10; ans = had ? "Bien. Et je confisque ce que tu as volé. Que je ne t'y reprenne pas." : "Bien. Que je ne t'y reprenne pas."; return true;
            case 41:
                p.ReturnStolen(this); if (p.wanted > 0) p.wanted = Mathf.Max(0, p.wanted / 2);
                ans = p.wanted > 0 ? $"C'est un début. Il reste {p.wanted} sous d'amende." : "Bon. Pour cette fois, on en reste là.";
                if (p.wanted == 0) p.ClearCrimes();
                return true;
            case 42:
                m.relation -= 30; m.lastAggression = Time.time; PlayerCtl.lastCrime = Time.time; PlayerCtl.crimeWitnessedBy.Add(this); SetThreat(p, 40);
                CallForHelp(p); ans = "Alors ce sera par la force ! GARDES !"; return true;
            case 50:
                if (p.money < 1) { ans = "Tu n'as rien non plus, l'ami..."; return true; }
                p.money--; goapWorld.money++; m.relation += 12; joy = Mathf.Min(1, joy + 0.3f);
                PlayerDeed("aumône", "a fait l'aumône au mendiant", 0.5f, this);
                ans = "Que Dieu te bénisse, mon bon seigneur !"; return true;
            case 51:
            {
                float k = pers.A * 0.6f + pers.E * 0.4f;
                m.relation += k > 0.5f ? 4 : 1; joy = Mathf.Min(1, joy + 0.1f);
                ans = k > 0.6f ? "Oh, comme c'est gentil !" : pers.A < 0.3f ? "Garde tes flatteries pour toi." : "Hm. Merci.";
                return true;
            }
        }
        if (id >= 100)
        {
            var st = ShopStock().FirstOrDefault(s => 100 + s.idx == id);
            if (st.label == null) { ans = "Je n'ai plus ça."; return true; }
            if (p.money < st.price) { ans = Tone($"C'est {st.price} sous, et tu n'en as que {p.money}."); return true; }
            p.money -= st.price; goapWorld.money += st.price;
            var o = st.o;
            if (!o) o = WorldBuilder.Item(st.k, transform.position + transform.forward * 0.6f + Vector3.up, Items.Fr(st.k));
            o.shop = null; o.price = 0; o.stolenFrom = null;
            if (!p.Pickup(o)) o.transform.position = p.transform.position + p.transform.forward;
            m.relation += 3;
            PlayerDeed("achat", $"a acheté {st.label} à {displayName}", 0.1f, this, 6);
            GameLog.Add($"[COMMERCE] Le joueur achète {st.label} à {displayName} pour {st.price} sous.");
            ans = Tone(pers.A > 0.5f ? "Merci, et bonne journée !" : "Affaire conclue."); return true;
        }
        return false;
    }

    float nextWeaponBark;
    /// Réactions à l'apparence et aux actes du joueur (barks).
    void ReactToPlayer(PlayerCtl p, float dist)
    {
        if (!Life.Enabled || role == Role.Bandit || behavior == "Dormir" || threat != null || talkingTo) return;
        if (dist < 6 && p.HoldingWeapon && (Time.time > nextWeaponBark) && Random.value < 0.25f)
        {
            nextWeaponBark = Time.time + 20;
            if (Child) { Bark("Maman ! Il a une arme !", 3, true); fear = Mathf.Min(1, fear + 0.3f); }
            else if (pers.Bravery < 0.35f) { Bark("Ne... ne me fais pas de mal ! Range cette arme !", 3, true); fear = Mathf.Min(1, fear + 0.2f); }
            else Bark(pers.A < 0.4f ? "Range ton arme avant que je te la fasse avaler." : "Range ton arme, l'ami. Ici on est entre gens paisibles.", 3, true);
        }
        else if (dist < 4 && p.crouching && Random.value < 0.2f) Bark(pers.O > 0.6f ? "Tu joues à cache-cache ?" : "Pourquoi tu rôdes comme ça, toi ?");
        else if (dist < 6 && p.health < 50 && Random.value < 0.2f) Bark(pers.A > 0.5f ? "Tu saignes ! Va voir Dorota la guérisseuse." : "T'as une sale tête.");
        else if (dist < 7 && p.outfit == "noble" && Random.value < 0.2f) { Bark(pers.A > 0.4f ? "Mes hommages, messire." : "Encore un noble qui se croit tout permis."); }
        else if (dist < 7 && p.HoldsLight && !DayNight.IsNight && Random.value < 0.1f) Bark("Une torche en plein jour ?");
        else if (dist < 8 && Random.value < 0.08f)
        {
            float r = PlayerMem.relation;
            if (r > 50) Bark($"Le voilà ! {(Rumors.PlayerReputation > 40 ? "Le héros du village !" : "Mon ami !")}");
            else if (r < -40) Bark(pers.A < 0.4f ? "Voilà la vermine..." : "Je préfère ne pas te parler.");
        }
        // intrusion nocturne chez une famille
        if (family != null && family.InHome(p.transform.position) && (DayNight.Hour >= 21 || DayNight.Hour < 6) && dist < 10)
        {
            Bark("Qu'est-ce que tu fais chez nous ?! Sors d'ici !");
            p.Trespass(this);
        }
    }
}
