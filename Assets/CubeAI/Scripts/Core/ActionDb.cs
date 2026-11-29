using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using UnityEngine;

/// Base de données d'actions pilotée par les données (slide 34 : "171 actions définies en base", slide 35 : XML).
public static class ActionDb
{
    public static readonly List<ActionTemplate> Templates = new List<ActionTemplate>();
    public static readonly List<UnstanceData> Unstances = new List<UnstanceData>();
    public static UnstanceData Unstance(string name) => Unstances.Find(u => u.Name == name);
    public static int XmlEntries, GeneratedCount;
    static bool loaded;

    public static void Load()
    {
        if (loaded) return;
        loaded = true;
        Templates.Clear(); Unstances.Clear(); XmlEntries = 0; GeneratedCount = 0;
        var ta = Resources.Load<TextAsset>("NpcActions");
        var doc = XDocument.Parse(ta.text);
        foreach (var x in doc.Root.Elements())
        {
            XmlEntries++;
            var t = Parse(x);
            if (t == null) { Debug.LogWarning("[CubeAI] action inconnue " + x.Name); continue; }
            Templates.Add(t);
            if (Attr(x, "InstantToo") == "True")
            {
                var t2 = Parse(x); t2.Urgency = Urgency.Instant; t2.HasUrgency = true; t2.Duration = 0; Templates.Add(t2);
            }
        }
        // Slide 28 + 60 : données d'unstance -> actions générées automatiquement
        var tu = Resources.Load<TextAsset>("Unstances");
        foreach (var x in XDocument.Parse(tu.text).Root.Elements("UnstanceData"))
        {
            var u = new UnstanceData
            {
                Name = Attr(x, "Name"), Label = Attr(x, "Label") ?? Attr(x, "Name"), Stance = Attr(x, "Stance") ?? "debout",
                In = Attr(x, "In"), Loop = Attr(x, "Loop"), Out = Attr(x, "Out"),
                Kind = Enum<SoKind>(Attr(x, "Kind")), LeftItem = Enum<ItemKind>(Attr(x, "LeftItem")), RightItem = Enum<ItemKind>(Attr(x, "RightItem")),
            };
            Unstances.Add(u);
            var parts = new List<string> { "In", "Out" };
            if (u.Stance != "debout") { parts.Add("StanceIn"); parts.Add("StanceOut"); } // slide 57 : combinaisons
            foreach (var p in parts)
                foreach (var urg in new[] { Urgency.Default, Urgency.Instant })
                {
                    var t = new UnstanceTemplate { U = u, Part = p, Name = "Unstance" + p + "_" + u.Name, Duration = urg == Urgency.Instant ? 0 : 1.2f, Urgency = urg, HasUrgency = urg == Urgency.Instant, Priority = 0 };
                    Templates.Add(t); GeneratedCount++;
                }
        }
        Debug.Log($"[CubeAI] ActionDb : {XmlEntries} entrées XML, {GeneratedCount} actions d'unstance générées, {Templates.Count} modèles");
    }

    static string Attr(XElement x, string n) => x.Attribute(n)?.Value;
    static T Enum<T>(string s) where T : struct => string.IsNullOrEmpty(s) ? default : (T)System.Enum.Parse(typeof(T), s);

    static ActionTemplate Parse(XElement x)
    {
        ActionTemplate t;
        switch (x.Name.LocalName)
        {
            case "ChangeStanceAction":
                t = new ChangeStanceTemplate
                {
                    From = Attr(x, "FromStance"), To = Attr(x, "ToStance"),
                    Kinds = (Attr(x, "SoKinds") ?? "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(k => Enum<SoKind>(k.Trim())).ToArray(),
                    HandsEmpty = x.Descendants("LeftHandCondition").Any(c => Attr(c, "RequiresEmpty") == "True"),
                    SameObject = Attr(x, "RequiresEqualFromToObjects") == "True",
                };
                break;
            case "ChangeStanceToCombatAction":
                t = new StanceToCombatTemplate { From = Attr(x, "FromStance"), To = Attr(x, "ToStance"), Hand = Attr(x, "Hand") ?? "Right" };
                break;
            case "HandAction":
                t = new HandTemplate { Kind = Attr(x, "Kind"), Hand = Attr(x, "Hand") };
                break;
            case "EquipmentAction":
                t = new EquipmentTemplate { From = Attr(x, "From"), To = Attr(x, "To"), StashKind = Enum<SoKind>(Attr(x, "StashKind") ?? "Stash") };
                break;
            case "MinigameAction":
                t = new MinigameTemplate { Game = Attr(x, "Game"), RightItem = Enum<ItemKind>(Attr(x, "RightItem")) };
                break;
            case "ReturnHorseAction":
                t = new ReturnHorseTemplate();
                break;
            case "CombatAction":
                t = new CombatTemplate { Mode = Attr(x, "Mode") };
                break;
            default: return null;
        }
        t.Name = Attr(x, "Name");
        var u = Attr(x, "Urgency");
        if (u != null) { t.Urgency = (Urgency)System.Enum.Parse(typeof(Urgency), u); t.HasUrgency = true; }
        if (int.TryParse(Attr(x, "Priority"), out var pr)) t.Priority = pr;
        if (float.TryParse(Attr(x, "Duration"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d)) t.Duration = d;
        if (t.Urgency == Urgency.Instant) t.Duration = 0;
        t.Fragment = Attr(x, "Fragment");
        return t;
    }

    /// Slide 62 : sélection des variantes selon l'urgence. Instant => uniquement les actions instantanées (slide 64).
    public static IEnumerable<ActionTemplate> ForUrgency(Urgency u)
    {
        foreach (var g in Templates.GroupBy(t => t.Name))
        {
            var exact = g.Where(t => t.HasUrgency && t.Urgency == u).ToList();
            if (exact.Count > 0) { foreach (var t in exact) yield return t; continue; }
            if (u == Urgency.Instant) continue;
            foreach (var t in g.Where(t => !t.HasUrgency || t.Urgency == Urgency.Default)) yield return t;
        }
    }
}

public static class Items
{
    public static string Fr(ItemKind k)
    {
        switch (k)
        {
            case ItemKind.Bowl: return "bol";
            case ItemKind.Fork: return "fourchette";
            case ItemKind.Spoon: return "cuillère";
            case ItemKind.Bread: return "pain";
            case ItemKind.Carrot: return "carotte";
            case ItemKind.Coins: return "bourse";
            case ItemKind.Sword: return "épée";
            case ItemKind.Club: return "gourdin";
            case ItemKind.Bow: return "arc";
            case ItemKind.Rock: return "pierre";
            case ItemKind.Torch: return "torche";
            case ItemKind.Chicken: return "poulet";
            case ItemKind.Beer: return "chope";
            case ItemKind.Clothes: return "vêtements";
            case ItemKind.Shoe: return "chaussure";
            case ItemKind.Hammer: return "marteau";
            case ItemKind.Ladle: return "louche";
            case ItemKind.Apple: return "pomme";
            case ItemKind.Axe: return "hache";
            case ItemKind.Broom: return "balai";
            case ItemKind.FishingRod: return "canne à pêche";
            case ItemKind.Book: return "livre";
            case ItemKind.Dice: return "dés";
            case ItemKind.Scythe: return "faux";
            case ItemKind.Bucket: return "seau";
            case ItemKind.Dough: return "pâte";
            case ItemKind.Laundry: return "linge";
            case ItemKind.Quill: return "plume";
            case ItemKind.Potion: return "remède";
            case ItemKind.Fish: return "poisson";
            case ItemKind.Grain: return "sac de grain";
            case ItemKind.Herbs: return "herbes";
            case ItemKind.Rosary: return "chapelet";
            case ItemKind.Log: return "bûche";
            case ItemKind.Cheese: return "fromage";
            case ItemKind.Sausage: return "saucisse";
            case ItemKind.Hoe: return "houe";
            case ItemKind.Needle: return "aiguille";
            case ItemKind.Cup: return "gobelet";
            case ItemKind.Spear: return "lance";
            case ItemKind.Dagger: return "dague";
            case ItemKind.Shield: return "bouclier";
            case ItemKind.Doll: return "poupée";
        }
        return k.ToString();
    }
    public static ItemCat Cat(ItemKind k)
    {
        switch (k)
        {
            case ItemKind.Bread: case ItemKind.Apple: case ItemKind.Cheese: case ItemKind.Sausage: case ItemKind.Fish: return ItemCat.Food;
            case ItemKind.Grain: case ItemKind.Herbs: case ItemKind.Dough: return ItemCat.Ingredient;
            case ItemKind.Spear: case ItemKind.Dagger: return ItemCat.Weapon;
            case ItemKind.Axe: case ItemKind.Broom: case ItemKind.FishingRod: case ItemKind.Scythe: case ItemKind.Bucket: case ItemKind.Hoe: case ItemKind.Quill: case ItemKind.Needle: return ItemCat.Tool;
            case ItemKind.Carrot: return ItemCat.Ingredient;
            case ItemKind.Coins: return ItemCat.Money;
            case ItemKind.Sword: case ItemKind.Club: case ItemKind.Bow: return ItemCat.Weapon;
            case ItemKind.Torch: return ItemCat.Light;
            case ItemKind.Hammer: case ItemKind.Ladle: case ItemKind.Fork: case ItemKind.Spoon: case ItemKind.Bowl: return ItemCat.Tool;
        }
        return ItemCat.Misc;
    }
    public static float Damage(ItemKind k)
    {
        switch (k)
        {
            case ItemKind.Sword: return 34;
            case ItemKind.Club: return 22;
            case ItemKind.Bow: return 6;
            case ItemKind.Hammer: return 16;
            case ItemKind.Torch: return 12;
            case ItemKind.Rock: return 14;
            case ItemKind.Axe: return 28;
            case ItemKind.Spear: return 30;
            case ItemKind.Dagger: return 20;
            case ItemKind.Scythe: return 24;
            case ItemKind.Log: return 12;
        }
        return 5;
    }
}
