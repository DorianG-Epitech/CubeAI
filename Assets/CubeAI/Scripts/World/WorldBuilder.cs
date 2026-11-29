using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Construit le village de cubes, les smart objects, les objets et les PNJ.
public partial class WorldBuilder : MonoBehaviour
{
    public static WorldBuilder I;
    public static readonly Dictionary<int, (WObj bowl, WObj fork, WObj spoon)> SeatSets = new Dictionary<int, (WObj, WObj, WObj)>();
    public static readonly List<Bounds> Interiors = new List<Bounds>();
    public static readonly List<(Vector3 pos, string text)> Signs = new List<(Vector3, string)>();
    public static readonly List<Light> NightLights = new List<Light>();
    public static Npc Innkeeper;
    public static WObj Beer, Bread, Stove, HanaBowl;
    public static Vector3 MarketPos = new Vector3(6, 0, -4), FieldPos = new Vector3(42, 0, 14), VillageCenter = new Vector3(0, 0, 2);
    public static Vector3[] Waypoints;
    public static readonly List<Npc> Bandits = new List<Npc>();
    static readonly Color Wood = new Color(0.55f, 0.38f, 0.22f), DarkWood = new Color(0.38f, 0.26f, 0.15f), Stone = new Color(0.62f, 0.6f, 0.56f);
    int banditDay = -1;

    public static bool IsInterior(Vector3 p) { foreach (var b in Interiors) if (b.Contains(new Vector3(p.x, 1, p.z))) return true; return false; }
    public static bool BanditsNear(float r) => Bandits.Any(b => b && b.gameObject.activeInHierarchy && !b.dead && Vector3.Distance(b.transform.position, new Vector3(16, 0, 34)) < r);
    public static Vector3 RandomVillagePoint(float radius = 16)
    {
        for (int i = 0; i < 30; i++)
        {
            var p = VillageCenter + new Vector3(Random.Range(-radius, radius), 0, Random.Range(-radius, radius));
            if (Nav.ToCell(p, out var x, out var z) && Nav.Walkable(x, z) && !IsInterior(p)) return p;
        }
        return VillageCenter;
    }
    public static Vector3 ClampToVillage(Vector3 p)
    {
        p.x = Mathf.Clamp(p.x, -60, 60); p.z = Mathf.Clamp(p.z, -60, 60);
        if (Nav.ToCell(p, out var x, out var z) && Nav.Walkable(x, z)) return p;
        return RandomVillagePoint();
    }

    void Awake() { I = this; }

    public void Build()
    {
        // sol
        var ground = Shape.Box(null, new Vector3(0, -0.5f, 0), new Vector3(130, 1, 130), new Color(0.42f, 0.62f, 0.33f), true, Layers.Ground, "Sol");
        Shape.Box(null, new Vector3(0, 0.01f, 2), new Vector3(26, 0.02f, 26), new Color(0.7f, 0.64f, 0.52f), false, 0, "Place");
        for (int i = 0; i < 6; i++) Shape.Box(null, new Vector3(36 + i * 2.2f, 0.15f, 14), new Vector3(1.2f, 0.3f, 16), new Color(0.5f, 0.42f, 0.2f), false, 0, "Sillon");

        // ---------------- taverne
        Building("Taverne", new Vector3(-15, 0, 11), new Vector2(14, 14), new Color(0.78f, 0.68f, 0.52f), "est");
        Table(new Vector3(-17, 0, 9), 0, "Table A");
        var a1 = Bench(new Vector3(-17, 0, 8.05f), 0, "Banc A1 (taverne)", true);
        var a2 = Bench(new Vector3(-17, 0, 9.95f), 180, "Banc A2 (taverne)", true);
        foreach (var b in new[] { a1, a2 })
        {
            var f = b.transform.forward; var c = b.transform.position + f * 0.45f + Vector3.up * 0.76f;
            var bowl = Item(ItemKind.Bowl, c, "Bol (" + b.label.Substring(5, 2) + ")");
            var fork = Item(ItemKind.Fork, c + b.transform.right * 0.3f, "Fourchette (" + b.label.Substring(5, 2) + ")");
            var spoon = Item(ItemKind.Spoon, c - b.transform.right * 0.3f, "Cuillère (" + b.label.Substring(5, 2) + ")");
            SeatSets[b.wuid] = (bowl, fork, spoon);
        }
        Table(new Vector3(-17, 0, 14), 0, "Table B");
        Bench(new Vector3(-17, 0, 13.05f), 0, "Banc B1 (taverne)", true);
        Bench(new Vector3(-17, 0, 14.95f), 180, "Banc B2 (taverne)", true);
        Shape.Box(null, new Vector3(-10.5f, 0.55f, 15), new Vector3(1, 1.1f, 4), DarkWood, true, Layers.Obstacle, "Comptoir");
        Beer = Item(ItemKind.Beer, new Vector3(-10.5f, 1.18f, 14), "Chope");
        Bread = Item(ItemKind.Bread, new Vector3(-10.5f, 1.16f, 15.6f), "Pain (comptoir)");
        var barrel = So(SoKind.Barrel, "Tonneau", new Vector3(-9.6f, 0, 17.6f), 180, PrimitiveType.Cylinder, new Vector3(0.8f, 0.55f, 0.8f), Wood, new Vector3(0, 0, 1.0f));
        Stove = So(SoKind.Stove, "Fourneau", new Vector3(-20.8f, 0, 16.6f), 180, PrimitiveType.Cube, new Vector3(1.1f, 1f, 0.9f), new Color(0.3f, 0.3f, 0.32f), new Vector3(0, 0, 1.1f));
        var sl = new GameObject("Feu").AddComponent<Light>(); sl.transform.SetParent(Stove.transform, false); sl.transform.localPosition = new Vector3(0, 1.3f, 0.6f);
        sl.type = LightType.Point; sl.color = new Color(1f, 0.55f, 0.2f); sl.range = 6; sl.intensity = 2.2f; sl.enabled = false; Stove.lightSrc = sl;
        var bedM = Bed(new Vector3(-20.5f, 0, 5.6f), 270, "Lit de Marta");

        // ---------------- maisons
        Building("Maison A", new Vector3(15, 0, 11), new Vector2(14, 10), new Color(0.85f, 0.8f, 0.7f), "ouest");
        var bedA = new[] { Bed(new Vector3(12, 0, 14.6f), 0, "Lit de Jan"), Bed(new Vector3(15.5f, 0, 14.6f), 0, "Lit de Hana"), Bed(new Vector3(19, 0, 14.6f), 0, "Lit de Karel") };
        Shape.Box(null, new Vector3(21, 0.45f, 7), new Vector3(0.6f, 0.9f, 1.4f), DarkWood, true, Layers.Obstacle, "Étagère");
        HanaBowl = Item(ItemKind.Bowl, new Vector3(21, 0.95f, 7), "Bol de Hana");
        Building("Maison B", new Vector3(15, 0, -13), new Vector2(14, 10), new Color(0.82f, 0.75f, 0.68f), "ouest");
        var bedB = new[] { Bed(new Vector3(12, 0, -9.4f), 0, "Lit de Petr"), Bed(new Vector3(15.5f, 0, -9.4f), 0, "Lit d'Ondrej"), Bed(new Vector3(19, 0, -9.4f), 0, "Lit de Bohdan") };

        // ---------------- ferme, atelier, forge, puits, marché
        var stoolF = Stool(new Vector3(-14, 0, -7), 0, "Tabouret de la ferme");
        So(SoKind.Basket, "Panier de poulets", new Vector3(-14, 0, -5.9f), 0, PrimitiveType.Cube, new Vector3(0.7f, 0.4f, 0.5f), new Color(0.7f, 0.55f, 0.3f), Vector3.zero);
        for (int i = 0; i < 3; i++) Shape.Box(null, new Vector3(-14.2f + i * 0.2f, 0.5f, -5.9f), new Vector3(0.18f, 0.16f, 0.22f), Color.white, false, 0, "poulet");
        var stoolW = Stool(new Vector3(-19, 0, -13), 90, "Tabouret de l'atelier");
        Shape.Box(null, new Vector3(-18, 0.4f, -13), new Vector3(0.8f, 0.8f, 1.2f), DarkWood, true, Layers.Obstacle, "Établi du cordonnier");
        So(SoKind.Workbench, "Enclume du forgeron", new Vector3(-6, 0, -16), 0, PrimitiveType.Cube, new Vector3(1.2f, 0.8f, 0.7f), new Color(0.25f, 0.25f, 0.28f), new Vector3(0, 0, 1.0f));
        So(SoKind.Well, "Puits", new Vector3(3, 0, 6), 180, PrimitiveType.Cylinder, new Vector3(1.6f, 0.45f, 1.6f), Stone, new Vector3(0, 0, 1.4f));
        Shape.Box(null, MarketPos + new Vector3(0, 0.5f, -1.4f), new Vector3(3, 1, 1), Wood, true, Layers.Obstacle, "Étal du marché");
        Shape.Box(null, MarketPos + new Vector3(0, 2.2f, -1.4f), new Vector3(3.4f, 0.1f, 1.6f), new Color(0.8f, 0.2f, 0.2f), false, 0, "Toile");
        for (int i = 0; i < 3; i++) Item(ItemKind.Carrot, MarketPos + new Vector3(-1 + i * 0.4f, 1.05f, -1.4f), "Carotte");
        for (int i = 0; i < 2; i++) Item(ItemKind.Apple, MarketPos + new Vector3(0.4f + i * 0.3f, 1.08f, -1.2f), "Pomme");
        Item(ItemKind.Bread, MarketPos + new Vector3(1.2f, 1.08f, -1.5f), "Pain");
        var coins = Item(ItemKind.Coins, MarketPos + new Vector3(-1.2f, 1.08f, -1.1f), "Bourse (5 sous)"); coins.value = 5;
        var coins2 = Item(ItemKind.Coins, new Vector3(-2, 0.08f, -8), "Bourse (5 sous)"); coins2.value = 5;
        Bench(new Vector3(-4, 0, -1), 90, "Banc de la place 1", false);
        Bench(new Vector3(4, 0, 9), 270, "Banc de la place 2", false);
        // râtelier d'armes libres
        Shape.Box(null, new Vector3(5, 0.6f, -20), new Vector3(2, 1.2f, 0.3f), DarkWood, true, Layers.Obstacle, "Râtelier");
        Item(ItemKind.Sword, new Vector3(4.5f, 1.3f, -19.7f), "Épée rouillée");
        Item(ItemKind.Club, new Vector3(5.5f, 1.3f, -19.7f), "Gourdin");
        Item(ItemKind.Bow, new Vector3(6.4f, 1.3f, -19.7f), "Arc de chasse");
        Item(ItemKind.Torch, new Vector3(-1, 1.0f, -6), "Torche");
        for (int i = 0; i < 4; i++) Item(ItemKind.Rock, new Vector3(-6 + i * 0.7f, 0.1f, -9), "Pierre");

        // ---------------- poste de garde + coffre des confiscations
        Building("Poste de garde", new Vector3(0, 0, -26), new Vector2(10, 8), Stone, "nord");
        So(SoKind.GuardStash, "Coffre du poste de garde", new Vector3(0, 0, -28.8f), 0, PrimitiveType.Cube, new Vector3(1.0f, 0.55f, 0.6f), DarkWood, new Vector3(0, 0, 0.9f));

        // ---------------- écurie : chevaux réservables + charrette
        Shape.Box(null, new Vector3(30, 1.6f, -2), new Vector3(0.3f, 3.2f, 10), Wood, true, Layers.Obstacle, "Écurie");
        var h1 = Horse(new Vector3(28, 0, 0.5f), "Cheval brun", new Color(0.45f, 0.3f, 0.18f));
        var h2 = Horse(new Vector3(28, 0, -4), "Cheval blanc", new Color(0.92f, 0.92f, 0.9f));
        var cart = So(SoKind.Cart, "Charrette", new Vector3(26, 0, -10), 0, PrimitiveType.Cube, new Vector3(1.3f, 0.5f, 2f), Wood, new Vector3(1.3f, 0, 0), Layers.Item);
        cart.transform.GetChild(0).localPosition = new Vector3(0, 0.6f, 0);
        foreach (var x in new[] { -0.75f, 0.75f }) Shape.Prim(PrimitiveType.Cylinder, cart.transform, new Vector3(x, 0.4f, 0), new Vector3(0.8f, 0.06f, 0.8f), DarkWood).transform.localRotation = Quaternion.Euler(0, 0, 90);
        cart.SetHome();

        // ---------------- rempart nord + créneaux (mini-jeux)
        Shape.Box(null, new Vector3(-23, 1.8f, 34), new Vector3(40, 3.6f, 1), Stone, true, Layers.Obstacle, "Rempart O");
        Shape.Box(null, new Vector3(23, 1.8f, 34), new Vector3(40, 3.6f, 1), Stone, true, Layers.Obstacle, "Rempart E");
        Shape.Box(null, new Vector3(16, 1.5f, 31.5f), new Vector3(16, 3f, 4), new Color(0.55f, 0.53f, 0.5f), true, Layers.Ground, "Chemin de ronde");
        var ramp = Shape.Box(null, new Vector3(9, 1.5f, 25.5f), new Vector3(2.2f, 0.4f, 10.6f), new Color(0.55f, 0.53f, 0.5f), true, Layers.Ground, "Rampe");
        ramp.transform.rotation = Quaternion.Euler(-Mathf.Atan2(3f, 10f) * Mathf.Rad2Deg, 0, 0);
        ramp.transform.position = new Vector3(9, 1.35f, 24.4f);
        var b1 = So(SoKind.Battlement, "Créneau Est", new Vector3(13, 3, 33.2f), 0, PrimitiveType.Cube, new Vector3(1.2f, 0.4f, 0.4f), Stone, new Vector3(0, 0, -1.4f));
        var b2 = So(SoKind.Battlement, "Créneau Ouest", new Vector3(19, 3, 33.2f), 0, PrimitiveType.Cube, new Vector3(1.2f, 0.4f, 0.4f), Stone, new Vector3(0, 0, -1.4f));
        Signs.Add((new Vector3(0, 4.5f, 34), "Porte nord – les bandits arrivent par ici la nuit"));

        // ---------------- zone de comparaison KCD1 / KCD2
        var kb1 = Bench(new Vector3(-8, 0, 25), 180, "Banc KCD1", false);
        var kb2 = Bench(new Vector3(-3, 0, 25), 180, "Banc KCD2", false);
        Signs.Add((new Vector3(-8, 2.4f, 25.8f), "KCD (1) : état DANS le MBT"));
        Signs.Add((new Vector3(-3, 2.4f, 25.8f), "KCD2 : état HORS du MBT (GOAP)"));

        // lanternes
        foreach (var lp in new[] { new Vector3(-6, 0, 6), new Vector3(6, 0, -2), new Vector3(0, 0, 20), new Vector3(-7, 0, 11), new Vector3(7, 0, -13) }) Lantern(lp);

        Waypoints = new[] { new Vector3(0, 0, -19), new Vector3(-8, 0, 2), new Vector3(-2, 0, 30), new Vector3(8, 0, 20), new Vector3(24, 0, 4), new Vector3(10, 0, -4) };

        BuildV2World();
        Nav.Build();

        // ---------------- PNJ
        var jan = Npc.Create("Jan", Role.Villager, new Color(0.3f, 0.55f, 0.95f), new Vector3(-2, 0, 0), 0);
        jan.bed = bedA[0]; jan.homeStash = bedA[0].linkedStash; jan.hunger = 72; jan.goapWorld = new GWorld { money = 6 }; jan.hungerRate = 1.2f; jan.bravery = 0.2f;
        var hana = Npc.Create("Hana", Role.Sleeper, new Color(0.95f, 0.5f, 0.7f), new Vector3(16, 0, 9), 0);
        hana.bed = bedA[1]; hana.homeStash = bedA[1].linkedStash; hana.hunger = 20; hana.goapWorld = new GWorld { money = 3, ingredients = 1 }; hana.bravery = 0.1f;
        var karel = Npc.Create("Karel", Role.Customer, new Color(0.95f, 0.6f, 0.2f), new Vector3(-6, 0, 10), 270);
        karel.bed = bedA[2]; karel.homeStash = bedA[2].linkedStash; karel.goapWorld = new GWorld { money = 20 }; karel.hunger = 10; karel.bravery = 0.5f;
        var petr = Npc.Create("Petr", Role.Farmer, new Color(0.35f, 0.75f, 0.3f), new Vector3(-12, 0, -6), 0);
        petr.bed = bedB[0]; petr.homeStash = bedB[0].linkedStash; petr.goapWorld = new GWorld { money = 2, ingredients = 1 }; petr.hunger = 35; petr.cookCost = 2;
        var ondrej = Npc.Create("Ondrej", Role.Rider, new Color(0.6f, 0.42f, 0.25f), new Vector3(25, 0, -2), 90);
        ondrej.bed = bedB[1]; ondrej.homeStash = bedB[1].linkedStash; ondrej.goapWorld = new GWorld { money = 8 }; ondrej.hunger = 25;
        var bohdan = Npc.Create("Bohdan", Role.Smith, new Color(0.35f, 0.35f, 0.4f), new Vector3(-6, 0, -13), 0);
        bohdan.bed = bedB[2]; bohdan.homeStash = bedB[2].linkedStash; bohdan.goapWorld = new GWorld { money = 5 }; bohdan.hunger = 30; bohdan.bravery = 0.8f;
        bohdan.GiveOwned(Item(ItemKind.Hammer, bohdan.transform.position, "Marteau de Bohdan")); var bs = bohdan.owned[0]; bs.cat = ItemCat.Weapon;
        var marta = Npc.Create("Marta", Role.Innkeeper, new Color(0.6f, 0.35f, 0.75f), new Vector3(-12, 0, 13), 270);
        marta.bed = bedM; marta.homeStash = bedM.linkedStash; marta.goapWorld = new GWorld { money = 10, ingredients = 3 }; marta.hungerRate = 0.2f;
        Innkeeper = marta;
        var tomas = Npc.Create("Tomas (garde)", Role.Guard, new Color(0.75f, 0.2f, 0.2f), new Vector3(0, 0, -20), 0);
        tomas.GiveOwned(Item(ItemKind.Sword, tomas.transform.position, "Épée de Tomas"));
        tomas.GiveOwned(Item(ItemKind.Torch, tomas.transform.position, "Torche de Tomas"));
        tomas.bravery = 0.9f; tomas.hungerRate = 0; tomas.sightRange = 22;
        var radek = Npc.Create("Radek (archer)", Role.WallGuard, new Color(0.7f, 0.25f, 0.3f), new Vector3(16, 3, 31), 0);
        radek.GiveOwned(Item(ItemKind.Bow, radek.transform.position, "Arc de Radek"));
        radek.GiveOwned(Item(ItemKind.Sword, radek.transform.position, "Épée de Radek"));
        radek.workSo = b1; radek.hungerRate = 0; radek.sightRange = 40;
        var lida = Npc.Create("Lida (garde)", Role.WallGuard, new Color(0.8f, 0.35f, 0.25f), new Vector3(19, 3, 31), 0);
        lida.GiveOwned(Item(ItemKind.Club, lida.transform.position, "Gourdin de Lida"));
        lida.workSo = b2; lida.hungerRate = 0; lida.sightRange = 40;
        var vojta = Npc.Create("Vojta (KCD1)", Role.Kcd1, new Color(0.55f, 0.6f, 0.25f), new Vector3(-8, 0, 23.5f), 0);
        vojta.hungerRate = 0; vojta.bravery = 0.7f; vojta.GiveOwned(Item(ItemKind.Club, vojta.transform.position, "Gourdin de Vojta"));
        var zdena = Npc.Create("Zdena (KCD2)", Role.Kcd2, new Color(0.2f, 0.65f, 0.65f), new Vector3(-3, 0, 23.5f), 0);
        zdena.hungerRate = 0; zdena.bravery = 0.7f; zdena.GiveOwned(Item(ItemKind.Club, zdena.transform.position, "Gourdin de Zdena"));
        for (int i = 0; i < 2; i++)
        {
            var b = Npc.Create("Bandit " + (i + 1), Role.Bandit, new Color(0.15f, 0.12f, 0.12f), new Vector3(14 + i * 3, 0, 52), 180);
            b.GiveOwned(Item(ItemKind.Club, b.transform.position, "Gourdin de bandit")); b.hungerRate = 0; b.bravery = 1; b.maxHealth = b.health = 70;
            b.gameObject.SetActive(false); Bandits.Add(b);
        }
        BuildV2Npcs();
        foreach (var n in Npc.All) { n.goapWorld.hungry = n.hunger >= 50; n.state[El.Equipment] = new Elem("vetements", -1); }
        DressNpcs();
    }

    void Update()
    {
        // attaque de bandits chaque nuit à 22h (mini-jeux des créneaux)
        if (DayNight.Hour >= 22 && banditDay != DayNight.Day) { banditDay = DayNight.Day; SpawnBandits(); }
    }
    public static void SpawnBandits()
    {
        int i = 0;
        foreach (var b in Bandits)
        {
            b.gameObject.SetActive(true);
            b.dead = false; b.health = b.maxHealth;
            b.transform.position = new Vector3(12 + i * 4, 0, 54); i++;
        }
        GameLog.Add("[ALERTE] Des bandits approchent par le nord !");
        lastBanditSeen = Time.time;
    }

    // ================================================================== fabriques
    void Building(string name, Vector3 c, Vector2 size, Color col, string door)
    {
        float h = Q.UseModels ? 3.1f : 2.6f, t = 0.3f;
        var root = new GameObject(name).transform; root.position = c;
        Interiors.Add(new Bounds(c + Vector3.up, new Vector3(size.x - 0.2f, 4, size.y - 0.2f)));
        Shape.Box(root, new Vector3(0, 0.02f, 0), new Vector3(size.x, 0.04f, size.y), new Color(0.6f, 0.5f, 0.4f), false, 0, "Plancher");
        void Wall(Vector3 lp, Vector3 s) => Shape.Box(root, lp, s, col, true, Layers.Obstacle, "Mur");
        float dw = 2.2f;
        // nord / sud / est / ouest avec ouverture
        if (door == "nord") { float seg = (size.x - dw) / 2; Wall(new Vector3(-(dw + seg) / 2, h / 2, size.y / 2), new Vector3(seg, h, t)); Wall(new Vector3((dw + seg) / 2, h / 2, size.y / 2), new Vector3(seg, h, t)); }
        else Wall(new Vector3(0, h / 2, size.y / 2), new Vector3(size.x, h, t));
        Wall(new Vector3(0, h / 2, -size.y / 2), new Vector3(size.x, h, t));
        if (door == "est") { float seg = (size.y - dw) / 2; Wall(new Vector3(size.x / 2, h / 2, -(dw + seg) / 2), new Vector3(t, h, seg)); Wall(new Vector3(size.x / 2, h / 2, (dw + seg) / 2), new Vector3(t, h, seg)); }
        else Wall(new Vector3(size.x / 2, h / 2, 0), new Vector3(t, h, size.y));
        if (door == "ouest") { float seg = (size.y - dw) / 2; Wall(new Vector3(-size.x / 2, h / 2, -(dw + seg) / 2), new Vector3(t, h, seg)); Wall(new Vector3(-size.x / 2, h / 2, (dw + seg) / 2), new Vector3(t, h, seg)); }
        else Wall(new Vector3(-size.x / 2, h / 2, 0), new Vector3(t, h, size.y));
        Signs.Add((c + new Vector3(0, 3.4f, 0), name));
        DressBuilding(root, name, size, door);
    }

    WObj So(SoKind k, string label, Vector3 pos, float yaw, PrimitiveType prim, Vector3 size, Color col, Vector3 approach, int layer = Layers.Obstacle)
    {
        var go = new GameObject(label);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        var o = go.AddComponent<WObj>();
        o.so = k; o.label = label; o.approachLocal = approach;
        var vis = Shape.Prim(prim, go.transform, new Vector3(0, size.y / 2, 0), size, col, false);
        vis.name = "visuel";
        var bc = go.AddComponent<BoxCollider>(); bc.size = size; bc.center = new Vector3(0, size.y / 2, 0);
        go.layer = layer;
        o.interior = IsInterior(pos);
        o.SetHome();
        SoModel(o, size);
        return o;
    }
    WObj Table(Vector3 p, float yaw, string label)
    {
        var t = So(SoKind.Table, label, p, yaw, PrimitiveType.Cube, new Vector3(2.4f, 0.75f, 1.0f), Wood, new Vector3(1.6f, 0, 0));
        return t;
    }
    WObj Bench(Vector3 p, float yaw, string label, bool interior)
    {
        var b = So(SoKind.Bench, label, p, yaw, PrimitiveType.Cube, new Vector3(1.6f, 0.45f, 0.42f), DarkWood, new Vector3(0, 0, -0.85f));
        b.seatLocal = new Vector3(0, 0.45f, 0); b.interior = interior || IsInterior(p);
        return b;
    }
    WObj Stool(Vector3 p, float yaw, string label)
    {
        var s = So(SoKind.Stool, label, p, yaw, PrimitiveType.Cube, new Vector3(0.45f, 0.45f, 0.45f), DarkWood, new Vector3(0, 0, -0.75f));
        s.seatLocal = new Vector3(0, 0.45f, 0);
        return s;
    }
    WObj Bed(Vector3 p, float yaw, string label)
    {
        var b = So(SoKind.Bed, label, p, yaw, PrimitiveType.Cube, new Vector3(1.1f, 0.45f, 2.1f), new Color(0.75f, 0.72f, 0.65f), new Vector3(0, 0, -1.6f));
        Shape.Box(b.transform, new Vector3(0, 0.5f, 0.8f), new Vector3(0.8f, 0.12f, 0.35f), Color.white, false, 0, "oreiller");
        b.seatLocal = new Vector3(0, 0.45f, -0.1f); b.seatYaw = 180;
        var st = So(SoKind.Stash, "Coffre (" + label.Replace("Lit de ", "").Replace("Lit d'", "") + ")", b.transform.TransformPoint(new Vector3(0.95f, 0, -0.6f)), yaw, PrimitiveType.Cube, new Vector3(0.7f, 0.5f, 0.5f), Wood, new Vector3(0, 0, -0.9f));
        b.linkedStash = st;
        return b;
    }
    WObj Horse(Vector3 p, string label, Color c)
    {
        var h = So(SoKind.Horse, label, p, 0, PrimitiveType.Cube, new Vector3(0.75f, 0.85f, 1.8f), c, new Vector3(1.0f, 0, 0), Layers.Item);
        var v = h.transform.GetChild(0); v.localPosition = new Vector3(0, 1.0f, 0);
        foreach (var x in new[] { -0.25f, 0.25f }) foreach (var z in new[] { -0.7f, 0.7f }) Shape.Box(h.transform, new Vector3(x, 0.3f, z), new Vector3(0.18f, 0.6f, 0.18f), c * 0.8f, false);
        Shape.Box(h.transform, new Vector3(0, 1.6f, 1.05f), new Vector3(0.4f, 0.5f, 0.7f), c, false, 0, "tête");
        Shape.Box(h.transform, new Vector3(0, 1.75f, 1.42f), new Vector3(0.3f, 0.12f, 0.03f), Color.black, false, 0, "yeux");
        var bc = h.GetComponent<BoxCollider>(); bc.center = new Vector3(0, 1.0f, 0);
        h.SetHome();
        return h;
    }
    void Lantern(Vector3 p)
    {
        Shape.Box(null, p + new Vector3(0, 1.2f, 0), new Vector3(0.12f, 2.4f, 0.12f), DarkWood, true, Layers.Obstacle, "Poteau");
        var g = Shape.Box(null, p + new Vector3(0, 2.5f, 0), Vector3.one * 0.3f, new Color(1f, 0.85f, 0.5f), false, 0, "Lanterne");
        var l = new GameObject("lumière").AddComponent<Light>(); l.transform.position = p + new Vector3(0, 2.3f, 0);
        l.type = LightType.Point; l.range = 9; l.intensity = 1.6f; l.color = new Color(1f, 0.75f, 0.45f); l.enabled = false;
        NightLights.Add(l);
    }
    public static void UpdateNightLights(bool night)
    {
        foreach (var l in NightLights) if (l && l.enabled != night) l.enabled = night;
        foreach (var l in InteriorLights) if (l) l.intensity = night ? 1.5f : 0.9f;
    }

    public static WObj Item(ItemKind k, Vector3 pos, string label)
    {
        var go = new GameObject(label); go.layer = Layers.Item;
        go.transform.position = pos;
        var o = go.AddComponent<WObj>();
        o.item = k; o.cat = Items.Cat(k); o.label = label; o.damage = Items.Damage(k);
        var size = Visual(k, go.transform);
        var bc = go.AddComponent<BoxCollider>(); bc.size = size;
        o.rb = go.AddComponent<Rigidbody>(); o.rb.isKinematic = true; o.rb.mass = 0.5f; o.rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        if (k == ItemKind.Torch)
        {
            var l = new GameObject("flamme").AddComponent<Light>(); l.transform.SetParent(go.transform, false); l.transform.localPosition = new Vector3(0, 0, 0.35f);
            l.type = LightType.Point; l.range = 8; l.intensity = 1.8f; l.color = new Color(1f, 0.6f, 0.25f); l.enabled = false; o.lightSrc = l;
        }
        o.SetHome();
        return o;
    }
    public static GameObject PropVisual(ItemKind k, Transform parent)
    {
        var go = new GameObject("accessoire " + k);
        go.transform.SetParent(parent, false);
        Visual(k, go.transform);
        return go;
    }
    static Vector3 Visual(ItemKind k, Transform t)
    {
        var size = CubeVisual(k, t);
        ItemModel(k, t, size);
        return size;
    }
    static Vector3 CubeVisual(ItemKind k, Transform t)
    {
        if (CubeExtra(k, t, out var es)) return es;
        switch (k)
        {
            case ItemKind.Bowl: Shape.Prim(PrimitiveType.Cylinder, t, Vector3.zero, new Vector3(0.3f, 0.05f, 0.3f), new Color(0.6f, 0.4f, 0.25f)); return new Vector3(0.3f, 0.1f, 0.3f);
            case ItemKind.Fork: Shape.Box(t, Vector3.zero, new Vector3(0.04f, 0.02f, 0.26f), new Color(0.7f, 0.7f, 0.75f)); return new Vector3(0.06f, 0.04f, 0.26f);
            case ItemKind.Spoon: Shape.Box(t, Vector3.zero, new Vector3(0.04f, 0.02f, 0.2f), new Color(0.85f, 0.85f, 0.88f)); Shape.Prim(PrimitiveType.Sphere, t, new Vector3(0, 0, 0.12f), new Vector3(0.08f, 0.03f, 0.1f), new Color(0.85f, 0.85f, 0.88f)); return new Vector3(0.08f, 0.04f, 0.26f);
            case ItemKind.Bread: Shape.Box(t, Vector3.zero, new Vector3(0.26f, 0.12f, 0.15f), new Color(0.85f, 0.62f, 0.3f)); return new Vector3(0.26f, 0.12f, 0.15f);
            case ItemKind.Carrot: Shape.Box(t, Vector3.zero, new Vector3(0.07f, 0.07f, 0.26f), new Color(1f, 0.5f, 0.1f)); return new Vector3(0.08f, 0.08f, 0.26f);
            case ItemKind.Apple: Shape.Prim(PrimitiveType.Sphere, t, Vector3.zero, Vector3.one * 0.13f, new Color(0.85f, 0.1f, 0.1f)); return Vector3.one * 0.13f;
            case ItemKind.Coins: Shape.Box(t, Vector3.zero, new Vector3(0.15f, 0.13f, 0.15f), new Color(0.95f, 0.8f, 0.2f)); return new Vector3(0.15f, 0.13f, 0.15f);
            case ItemKind.Sword: Shape.Box(t, new Vector3(0, 0, 0.35f), new Vector3(0.06f, 0.02f, 0.8f), new Color(0.8f, 0.82f, 0.86f)); Shape.Box(t, new Vector3(0, 0, -0.05f), new Vector3(0.22f, 0.04f, 0.04f), new Color(0.5f, 0.4f, 0.2f)); return new Vector3(0.22f, 0.06f, 0.9f);
            case ItemKind.Club: Shape.Box(t, new Vector3(0, 0, 0.25f), new Vector3(0.11f, 0.11f, 0.7f), new Color(0.45f, 0.3f, 0.15f)); return new Vector3(0.12f, 0.12f, 0.7f);
            case ItemKind.Bow: Shape.Box(t, Vector3.zero, new Vector3(0.04f, 0.85f, 0.06f), new Color(0.5f, 0.32f, 0.15f)); return new Vector3(0.08f, 0.85f, 0.08f);
            case ItemKind.Rock: Shape.Prim(PrimitiveType.Sphere, t, Vector3.zero, Vector3.one * 0.22f, new Color(0.5f, 0.5f, 0.52f)); return Vector3.one * 0.22f;
            case ItemKind.Torch: Shape.Box(t, Vector3.zero, new Vector3(0.05f, 0.05f, 0.55f), new Color(0.4f, 0.28f, 0.15f)); var f = Shape.Box(t, new Vector3(0, 0, 0.3f), Vector3.one * 0.1f, new Color(1f, 0.6f, 0.1f)); f.GetComponent<Renderer>().sharedMaterial = Mats.Emissive(new Color(1f, 0.6f, 0.1f), new Color(1f, 0.5f, 0.1f)); return new Vector3(0.1f, 0.1f, 0.6f);
            case ItemKind.Chicken: Shape.Box(t, Vector3.zero, new Vector3(0.22f, 0.2f, 0.28f), Color.white); Shape.Box(t, new Vector3(0, 0.1f, 0.14f), new Vector3(0.06f, 0.06f, 0.06f), Color.red); return new Vector3(0.22f, 0.2f, 0.28f);
            case ItemKind.Beer: Shape.Prim(PrimitiveType.Cylinder, t, Vector3.zero, new Vector3(0.12f, 0.08f, 0.12f), new Color(0.9f, 0.65f, 0.15f)); return new Vector3(0.12f, 0.16f, 0.12f);
            case ItemKind.Shoe: Shape.Box(t, Vector3.zero, new Vector3(0.12f, 0.1f, 0.26f), new Color(0.35f, 0.2f, 0.1f)); return new Vector3(0.12f, 0.1f, 0.26f);
            case ItemKind.Hammer: Shape.Box(t, new Vector3(0, 0, 0.12f), new Vector3(0.04f, 0.04f, 0.35f), new Color(0.45f, 0.3f, 0.15f)); Shape.Box(t, new Vector3(0, 0, 0.3f), new Vector3(0.18f, 0.08f, 0.08f), new Color(0.4f, 0.4f, 0.45f)); return new Vector3(0.18f, 0.08f, 0.4f);
            case ItemKind.Ladle: Shape.Box(t, Vector3.zero, new Vector3(0.04f, 0.04f, 0.4f), new Color(0.6f, 0.6f, 0.6f)); return new Vector3(0.06f, 0.06f, 0.4f);
            default: Shape.Box(t, Vector3.zero, Vector3.one * 0.2f, Color.magenta); return Vector3.one * 0.2f;
        }
    }

    /// Objets consommés (donnés aux PNJ) : ils réapparaissent à leur place après un moment.
    public static void Recycle(WObj o) { if (I) I.StartCoroutine(I.RecycleCo(o)); }
    IEnumerator RecycleCo(WObj o)
    {
        yield return new WaitForSeconds(25f);
        if (o && o.holder == null && !o.gameObject.activeSelf) { o.gameObject.SetActive(true); o.PutHome(); }
    }
}
