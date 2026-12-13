using System.Collections.Generic;
using UnityEngine;

/// Données Hunger Games : compétences inégales, archétypes, arènes, résultat de partie.
public enum HGArchetype { Carriere, Survivant, Assassin, Soigneur, Stratege, Outsider }
public enum HGBiome { ForetRiviere, DesertAride, ToundraGelee, RuinesJungle, Volcan }

[System.Serializable]
public class HGSkills
{
    public float melee, ranged, agility, stealth, survival, crafting, tactics, stamina, charisma;
    public static readonly string[] Names = { "Mêlée", "Distance", "Agilité", "Discrétion", "Survie", "Pièges", "Tactique", "Endurance", "Charisme" };
    public float this[int i] => i switch { 0 => melee, 1 => ranged, 2 => agility, 3 => stealth, 4 => survival, 5 => crafting, 6 => tactics, 7 => stamina, _ => charisma };
    public float Power => (melee + ranged + agility + stamina + tactics) / 5f;

    public static HGSkills Roll(HGArchetype a, System.Random r)
    {
        float R(float lo, float hi) => lo + (float)r.NextDouble() * (hi - lo);
        var s = new HGSkills { melee = R(.1f, .5f), ranged = R(.1f, .5f), agility = R(.2f, .6f), stealth = R(.1f, .5f), survival = R(.1f, .5f), crafting = R(.1f, .5f), tactics = R(.1f, .5f), stamina = R(.3f, .6f), charisma = R(.1f, .6f) };
        switch (a)
        {
            case HGArchetype.Carriere: s.melee = R(.75f, 1); s.stamina = R(.7f, 1); s.ranged = R(.4f, .8f); s.charisma = R(.5f, .9f); break;
            case HGArchetype.Survivant: s.survival = R(.75f, 1); s.stealth = R(.5f, .8f); s.stamina = R(.6f, .9f); break;
            case HGArchetype.Assassin: s.stealth = R(.8f, 1); s.agility = R(.7f, 1); s.melee = R(.5f, .85f); s.charisma = R(.05f, .3f); break;
            case HGArchetype.Soigneur: s.survival = R(.6f, .9f); s.charisma = R(.6f, 1); s.crafting = R(.4f, .7f); s.melee = R(.05f, .3f); break;
            case HGArchetype.Stratege: s.tactics = R(.8f, 1); s.crafting = R(.7f, 1); s.ranged = R(.5f, .85f); break;
            case HGArchetype.Outsider: s.melee = R(.05f, .3f); s.ranged = R(.05f, .3f); s.stamina = R(.2f, .45f); s.agility = R(.5f, .9f); break;
        }
        return s;
    }
}

public class HGWeapon
{
    public string name, model; public float dmg, range; public bool ranged;
    public static readonly HGWeapon Fists = new HGWeapon { name = "Poings", model = null, dmg = 6, range = 0.75f };
    public static readonly HGWeapon[] All =
    {
        new HGWeapon { name = "Dague", model = "Weapons/Dagger", dmg = 9, range = 0.85f },
        new HGWeapon { name = "Épée", model = "Weapons/Sword", dmg = 14, range = 1.25f },
        new HGWeapon { name = "Hache", model = "Weapons/Axe", dmg = 16, range = 1.2f },
        new HGWeapon { name = "Hachette", model = "Weapons/Axe_Small", dmg = 11, range = 1.05f },
        new HGWeapon { name = "Lance", model = "Weapons/Spear", dmg = 13, range = 1.6f },
        new HGWeapon { name = "Faux", model = "Weapons/Scythe", dmg = 15, range = 1.4f },
        new HGWeapon { name = "Marteau", model = "Weapons/Hammer_Small", dmg = 12, range = 1.1f },
        new HGWeapon { name = "Arc", model = "Weapons/Bow_Wooden", dmg = 12, range = 16f, ranged = true },
    };
}

public class HGBiomeDef
{
    public HGBiome id; public string nom; public Color ground, sky, fog, sun, tint; public float sunInt; public string hazard;
    public string[] trees, rocks, plants;
    public static HGBiomeDef Get(HGBiome b)
    {
        switch (b)
        {
            case HGBiome.DesertAride: return new HGBiomeDef { id = b, nom = "Désert Aride", ground = new Color(.86f, .72f, .45f), sky = new Color(.95f, .8f, .55f), fog = new Color(.93f, .8f, .6f), sun = new Color(1, .9f, .7f), sunInt = 1.35f, tint = new Color(.85f, .7f, .45f), hazard = "chaleur : soif ×2",
                trees = new[] { "Nature/FBX/DeadTree_1", "Nature/FBX/DeadTree_2", "Nature/FBX/DeadTree_3" }, rocks = new[] { "Nature/FBX/Rock_Medium_1", "Nature/FBX/Rock_Medium_2", "Nature/FBX/Rock_Medium_3", "Nature/FBX/NV3_Rock1" }, plants = new[] { "Nature/FBX/Grass_Wispy_Tall" } };
            case HGBiome.ToundraGelee: return new HGBiomeDef { id = b, nom = "Toundra Gelée", ground = new Color(.9f, .93f, .97f), sky = new Color(.75f, .82f, .9f), fog = new Color(.85f, .88f, .93f), sun = new Color(.85f, .9f, 1), sunInt = .9f, tint = new Color(.85f, .9f, .95f), hazard = "froid : exposition, endurance réduite",
                trees = new[] { "Nature/FBX/Pine_1", "Nature/FBX/Pine_2", "Nature/FBX/Pine_3", "Nature/FBX/Pine_4", "Nature/FBX/Pine_5" }, rocks = new[] { "Nature/FBX/Rock_Medium_1", "Nature/FBX/Rock_Medium_2", "Nature/FBX/NV3_Rock1" }, plants = new[] { "Nature/FBX/DeadTree_1" } };
            case HGBiome.RuinesJungle: return new HGBiomeDef { id = b, nom = "Ruines / Jungle", ground = new Color(.3f, .45f, .2f), sky = new Color(.55f, .7f, .55f), fog = new Color(.45f, .6f, .45f), sun = new Color(1, .95f, .8f), sunInt = 1f, tint = Color.white, hazard = "couverture dense : embuscades",
                trees = new[] { "Nature/FBX/TwistedTree_1", "Nature/FBX/TwistedTree_3", "Nature/FBX/CommonTree_3", "Nature/FBX/CommonTree_5" }, rocks = new[] { "Nature/FBX/Rock_Medium_3", "Village/Wall_UnevenBrick_Straight", "Village/Corner_Exterior_Brick" }, plants = new[] { "Nature/FBX/Fern_1", "Nature/FBX/Plant_7_Big", "Nature/FBX/Bush_Common" } };
            case HGBiome.Volcan: return new HGBiomeDef { id = b, nom = "Volcan", ground = new Color(.22f, .18f, .17f), sky = new Color(.35f, .15f, .1f), fog = new Color(.4f, .2f, .12f), sun = new Color(1, .5f, .3f), sunInt = 1.1f, tint = new Color(.35f, .3f, .28f), hazard = "cendres : soif et dégâts de chaleur",
                trees = new[] { "Nature/FBX/DeadTree_2", "Nature/FBX/DeadTree_3" }, rocks = new[] { "Nature/FBX/Rock_Medium_1", "Nature/FBX/Rock_Medium_2", "Nature/FBX/Rock_Medium_3", "Nature/FBX/NV3_Rock1" }, plants = new[] { "Nature/FBX/Pebble_Round_3" } };
            default: return new HGBiomeDef { id = HGBiome.ForetRiviere, nom = "Forêt & Rivière", ground = new Color(.35f, .55f, .25f), sky = new Color(.6f, .78f, .95f), fog = new Color(.7f, .82f, .9f), sun = new Color(1, .96f, .88f), sunInt = 1.1f, tint = Color.white, hazard = "rivière : eau abondante",
                trees = new[] { "Nature/FBX/CommonTree_1", "Nature/FBX/CommonTree_2", "Nature/FBX/CommonTree_4", "Nature/FBX/Pine_1", "Nature/FBX/Pine_2" }, rocks = new[] { "Nature/FBX/Rock_Medium_1", "Nature/FBX/Rock_Medium_2" }, plants = new[] { "Nature/FBX/Bush_Common", "Nature/FBX/Bush_Common_Flowers", "Nature/FBX/Fern_1", "Nature/FBX/Flower_3_Group" } };
        }
    }
}

public class HGPlacement { public int rank; public string name, cause, killer, model; public int district, kills; public float time; }

/// Résultat transmis à la scène des vainqueurs.
public static class HGResult
{
    public static bool Valid;
    public static string victorName, victorModel, mbti, mbtiName, weapon, archetype, arena; public static int district, kills, alliances, betrayals; public static float duration;
    public static HGSkills skills; public static Personality pers;
    public static List<HGPlacement> placements = new List<HGPlacement>();
    public static List<string> highlights = new List<string>();
    public static bool Smoke;
}

public static class HGNames
{
    public static readonly string[] First = { "Katniss", "Peeta", "Rue", "Thresh", "Cato", "Clove", "Glimmer", "Marvel", "Foxface", "Finnick", "Johanna", "Beetee", "Wiress", "Mags", "Gale", "Primrose", "Haymitch", "Enobaria", "Gloss", "Cashmere", "Brutus", "Lyme", "Seeder", "Chaff", "Annie", "Lucy", "Coriolan", "Sejanus", "Tigris", "Lysistrata", "Bobbin", "Reaper", "Coral", "Jessup", "Treech", "Wovey", "Dill", "Mizzen", "Tanner", "Circ", "Hilarion", "Iris", "Orion", "Lyra", "Soren", "Nyx", "Ash", "Juniper" };
    public static readonly string[] Last = { "Mellark", "Everdeen", "Hawthorne", "Odair", "Mason", "Abernathy", "Snow", "Gray", "Baird", "Cardew", "Vale", "Stone", "Thorn", "Reed", "Frost", "Ember", "Hale", "Crane", "Black", "Wolfe" };
}
