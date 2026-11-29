using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// v2 : village Quaternius (Medieval Village MegaKit, Fantasy Props, Nature, Farm, Animals),
/// nouveaux lieux (église, cimetière, maisons C/D/E, guérisseuse, boulangerie, étang, forêt, champs, enclos),
/// smart objects des nouvelles unstances, familles et nouveaux PNJ.
public partial class WorldBuilder
{
    public static Npc Healer, Priest, Merchant, Baker;
    public static Vector3 WoodPile = new Vector3(-45, 0, 23);
    public static float lastBanditSeen = -9999;
    public static bool BanditsSeenRecently => Time.time - lastBanditSeen < 400;
    static readonly List<GameObject> Roofs = new List<GameObject>();
    static readonly List<(GameObject go, int season)> SeasonCrops = new List<(GameObject, int)>();
    static readonly List<Material> LeafMats = new List<Material>();
    static readonly Dictionary<Material, Color> LeafBase = new Dictionary<Material, Color>();
    static readonly Dictionary<string, Bounds> Homes = new Dictionary<string, Bounds>();
    static readonly List<WObj> GraveSlots = new List<WObj>();
    static int graveCount;
    static readonly List<Rect> NoTrees = new List<Rect>();
    static System.Random rng = new System.Random(7);
    static float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

    // ================================================================== bâtiments (habillage kit)
    void DressBuilding(Transform root, string name, Vector2 size, string door)
    {
        NoTrees.Add(new Rect(root.position.x - size.x / 2 - 3, root.position.z - size.y / 2 - 3, size.x + 6, size.y + 6));
        Homes[name] = new Bounds(root.position + Vector3.up, new Vector3(size.x - 0.4f, 4, size.y - 0.4f));
        if (!Q.UseModels) return;
        Q.HideCubes(root);
        bool brick = name.Contains("garde") || name.Contains("Église");
        string wall = brick ? "Village/FBX/Wall_UnevenBrick_Straight" : "Village/FBX/Wall_Plaster_Straight";
        string win = brick ? "Village/FBX/Wall_UnevenBrick_Window_Thin_Round" : "Village/FBX/Wall_Plaster_Window_Wide_Round";
        string doorP = brick ? "Village/FBX/Wall_UnevenBrick_Door_Round" : "Village/FBX/Wall_Plaster_Door_Round";
        string grid = "Village/FBX/Wall_Plaster_WoodGrid";
        // 4 côtés : (centre, direction le long du mur, normale extérieure, longueur, porte ?)
        var sides = new[]
        {
            (new Vector3(0, 0, size.y / 2), Vector3.right, Vector3.forward, size.x, door == "nord"),
            (new Vector3(0, 0, -size.y / 2), Vector3.right, Vector3.back, size.x, false),
            (new Vector3(size.x / 2, 0, 0), Vector3.forward, Vector3.right, size.y, door == "est"),
            (new Vector3(-size.x / 2, 0, 0), Vector3.forward, Vector3.left, size.y, door == "ouest"),
        };
        foreach (var (c, along, n, len, hasDoor) in sides)
        {
            int segs = Mathf.Max(1, Mathf.RoundToInt(len / 2));
            for (int i = 0; i < segs; i++)
            {
                float off = -len / 2 + 1 + i * 2;
                bool isDoor = hasDoor && i == segs / 2;
                string piece = isDoor ? doorP : (i % 2 == 1 ? win : (!brick && i % 4 == 0 ? grid : wall));
                var p = c + along * off;
                var go = Q.Spawn(piece, root, p, 0);
                if (go) go.transform.localRotation = Quaternion.LookRotation(-n * WallFlip, Vector3.up) * Q.Load(piece).transform.localRotation;
            }
        }
        foreach (var sx in new[] { -1, 1 }) foreach (var sz in new[] { -1, 1 })
            Q.Spawn("Village/FBX/Corner_Exterior_Wood", root, new Vector3(sx * size.x / 2, 0, sz * size.y / 2), 0);
        // plancher
        string floor = brick ? "Village/FBX/Floor_Brick" : name.Contains("Taverne") ? "Village/FBX/Floor_WoodDark" : "Village/FBX/Floor_WoodLight";
        for (float x = -size.x / 2 + 1; x < size.x / 2; x += 2)
            for (float z = -size.y / 2 + 1; z < size.y / 2; z += 2)
                Q.Spawn(floor, root, new Vector3(x, 0.03f, z), 0);
        // toit (tuiles rondes) : faîtage dans le sens de la plus grande dimension
        bool alongZ = size.y >= size.x;
        float w = (alongZ ? size.x : size.y) + 1.0f, l = (alongZ ? size.y : size.x) + 1.0f;
        string roof = w <= 8 ? (l <= 8 ? "Roof_RoundTiles_6x8" : l <= 10 ? "Roof_RoundTiles_6x10" : l <= 12 ? "Roof_RoundTiles_6x12" : "Roof_RoundTiles_6x14") : (l <= 10 ? "Roof_RoundTiles_8x10" : l <= 12 ? "Roof_RoundTiles_8x12" : "Roof_RoundTiles_8x14");
        var rh = Mathf.Clamp(w * 0.42f, 2.6f, 4.2f);
        var r = Q.Fit("Village/FBX/" + roof, root, new Vector3(0, 3.05f + rh / 2, 0), alongZ ? new Vector3(w, rh, l) : new Vector3(l, rh, w), true, false);
        if (r) Roofs.Add(r);
        if (!brick || name.Contains("Église"))
        {
            var ch = Q.Spawn("Village/FBX/Prop_Chimney", root, new Vector3(size.x * 0.25f, 3.2f, size.y * 0.2f), 0);
            if (ch) Roofs.Add(ch);
        }
        // éclairage intérieur (jour : lumière douce ; nuit : bougies)
        var l1 = new GameObject("Lumière intérieure").AddComponent<Light>(); l1.transform.SetParent(root, false); l1.transform.localPosition = new Vector3(0, 2.6f, 0);
        l1.type = LightType.Point; l1.range = Mathf.Max(size.x, size.y) * 0.9f; l1.intensity = 0.9f; l1.color = new Color(1f, 0.82f, 0.62f); l1.shadows = LightShadows.None;
        InteriorLights.Add(l1);
    }
    public static float WallFlip = 1;
    public static readonly List<Light> InteriorLights = new List<Light>();
    public static void ToggleRoofs() { bool on = !(Roofs.Count > 0 && Roofs[0] && Roofs[0].activeSelf) ? true : false; SetRoofs(on); }
    public static void SetRoofs(bool on) { foreach (var r in Roofs) if (r) r.SetActive(on); }

    // ================================================================== modèles des smart objects et objets
    static void SoModel(WObj o, Vector3 size)
    {
        if (!Q.UseModels) return;
        string m = null; bool uniform = false; Vector3 box = size; float yaw = 0;
        switch (o.so)
        {
            case SoKind.Table: m = "Props/FBX/Table_Large"; break;
            case SoKind.Bench: case SoKind.Pew: m = "Props/FBX/Bench"; break;
            case SoKind.Stool: m = "Props/FBX/Stool"; break;
            case SoKind.Chair: m = "Props/FBX/Chair_1"; box = new Vector3(0.5f, 0.95f, 0.5f); uniform = true; yaw = 180; break;
            case SoKind.Bed: m = "Props/FBX/Bed_Twin1"; box = new Vector3(size.x, 0.75f, size.z); break;
            case SoKind.Stash: case SoKind.GuardStash: m = "Props/FBX/Chest_Wood"; break;
            case SoKind.Barrel: m = "Props/FBX/Barrel"; uniform = true; break;
            case SoKind.Stove: case SoKind.Fireplace: m = "Interior/Fireplace"; box = new Vector3(size.x * 1.3f, size.y * 1.6f, size.z); uniform = true; break;
            case SoKind.Workbench: m = "Props/FBX/Anvil"; uniform = true; break;
            case SoKind.Basket: m = "Props/FBX/FarmCrate_Empty"; break;
            case SoKind.Cauldron: m = "Props/FBX/Cauldron"; uniform = true; break;
            case SoKind.Bookshelf: m = "Props/FBX/Bookcase_2"; break;
            case SoKind.Lectern: m = "Props/FBX/BookStand"; uniform = true; break;
            case SoKind.Dummy: m = "Props/FBX/Dummy"; uniform = true; break;
            case SoKind.Stall: m = "Props/FBX/Stall_Empty"; break;
            case SoKind.KneadTable: m = "Props/FBX/Workbench"; break;
            case SoKind.Desk: m = "Props/FBX/Workbench_Drawers"; break;
            case SoKind.Coop: m = "Props/FBX/Cage_Small"; uniform = true; break;
            case SoKind.WashTub: m = "Props/FBX/Bucket_Wooden_1"; uniform = true; break;
            case SoKind.Basin: m = "Props/FBX/Bucket_Metal"; uniform = true; break;
            case SoKind.ChoppingBlock: m = "Props/FBX/Anvil_Log"; uniform = true; break;
            case SoKind.Hay: m = "Props/FBX/Bag"; break;
            case SoKind.Cart: m = "Village/FBX/Prop_Wagon"; box = new Vector3(1.4f, 1.3f, 2.6f); break;
            case SoKind.Horse:
                o.animal = o.gameObject.AddComponent<Animal>();
                o.animal.species = "cheval"; o.animal.label = o.label; o.animal.mount = true;
                o.animal.Visual(o.label.Contains("blanc") ? "Horse_White" : "Horse", new Vector3(0.8f, 1.95f, 2.3f), Color.white);
                return;
        }
        if (m == null) return;
        Q.Fit(m, o.transform, new Vector3(0, box.y / 2, 0), box, true, uniform, yaw);
    }

    static string ItemModelPath(ItemKind k)
    {
        switch (k)
        {
            case ItemKind.Bowl: return "Food/Plate"; case ItemKind.Fork: return "Props/FBX/Table_Fork"; case ItemKind.Spoon: return "Props/FBX/Table_Spoon";
            case ItemKind.Bread: return "Food/Bread"; case ItemKind.Carrot: return "Food/Carrot"; case ItemKind.Apple: return "Food/Apple";
            case ItemKind.Coins: return "Props/FBX/Pouch_Large"; case ItemKind.Sword: return "Weapons/Sword"; case ItemKind.Bow: return "Weapons/Bow_Wooden";
            case ItemKind.Rock: return "Nature/FBX/Pebble_Round_1"; case ItemKind.Torch: return "Props/FBX/Torch_Metal"; case ItemKind.Beer: case ItemKind.Cup: return "Props/FBX/Mug";
            case ItemKind.Hammer: return "Weapons/Hammer_Small"; case ItemKind.Axe: return "Weapons/Axe"; case ItemKind.Book: return "Props/FBX/Book_5";
            case ItemKind.Scythe: return "Weapons/Scythe"; case ItemKind.Bucket: return "Props/FBX/Bucket_Wooden_1"; case ItemKind.Potion: return "Props/FBX/Potion_1";
            case ItemKind.Fish: return "Food/Fish"; case ItemKind.Grain: return "Props/FBX/Bag"; case ItemKind.Herbs: return "Food/Lettuce_Whole";
            case ItemKind.Cheese: return "Food/Cheese_Singles"; case ItemKind.Sausage: return "Food/Sausage_Cooked"; case ItemKind.Spear: return "Weapons/Spear";
            case ItemKind.Dagger: return "Weapons/Dagger"; case ItemKind.Shield: return "Weapons/Shield_Round"; case ItemKind.Ladle: return null;
        }
        return null;
    }
    static void ItemModel(ItemKind k, Transform t, Vector3 size)
    {
        var path = ItemModelPath(k);
        if (path == null || !Q.UseModels) return;
        var cb = Q.LocalBounds(t.gameObject, t);
        var m = Q.Fit(path, t, cb.center, cb.size, false, true);
        if (m) Q.HideCubes(t);
    }
    static bool CubeExtra(ItemKind k, Transform t, out Vector3 s)
    {
        s = Vector3.zero;
        Color wood = new Color(0.5f, 0.33f, 0.18f), metal = new Color(0.65f, 0.66f, 0.7f);
        switch (k)
        {
            case ItemKind.Axe: Shape.Box(t, new Vector3(0, 0, 0.1f), new Vector3(0.04f, 0.04f, 0.6f), wood); Shape.Box(t, new Vector3(0.07f, 0, 0.36f), new Vector3(0.14f, 0.03f, 0.12f), metal); s = new Vector3(0.2f, 0.06f, 0.65f); return true;
            case ItemKind.Broom: Shape.Box(t, new Vector3(0, 0, 0.2f), new Vector3(0.035f, 0.035f, 1.1f), wood); Shape.Box(t, new Vector3(0, 0, 0.8f), new Vector3(0.22f, 0.06f, 0.25f), new Color(0.8f, 0.7f, 0.35f)); s = new Vector3(0.22f, 0.06f, 1.3f); return true;
            case ItemKind.FishingRod: Shape.Box(t, new Vector3(0, 0, 0.5f), new Vector3(0.025f, 0.025f, 1.6f), wood); s = new Vector3(0.05f, 0.05f, 1.6f); return true;
            case ItemKind.Book: Shape.Box(t, Vector3.zero, new Vector3(0.18f, 0.05f, 0.24f), new Color(0.45f, 0.12f, 0.1f)); s = new Vector3(0.18f, 0.05f, 0.24f); return true;
            case ItemKind.Dice: Shape.Box(t, Vector3.zero, Vector3.one * 0.05f, Color.white); s = Vector3.one * 0.05f; return true;
            case ItemKind.Scythe: Shape.Box(t, new Vector3(0, 0, 0.3f), new Vector3(0.035f, 0.035f, 1.3f), wood); Shape.Box(t, new Vector3(0.25f, 0, 0.92f), new Vector3(0.5f, 0.02f, 0.06f), metal); s = new Vector3(0.6f, 0.05f, 1.3f); return true;
            case ItemKind.Bucket: Shape.Prim(PrimitiveType.Cylinder, t, Vector3.zero, new Vector3(0.28f, 0.14f, 0.28f), wood); s = new Vector3(0.28f, 0.28f, 0.28f); return true;
            case ItemKind.Dough: Shape.Prim(PrimitiveType.Sphere, t, Vector3.zero, new Vector3(0.25f, 0.12f, 0.2f), new Color(0.95f, 0.88f, 0.7f)); s = new Vector3(0.25f, 0.12f, 0.2f); return true;
            case ItemKind.Laundry: Shape.Box(t, Vector3.zero, new Vector3(0.35f, 0.08f, 0.3f), new Color(0.92f, 0.9f, 0.84f)); s = new Vector3(0.35f, 0.08f, 0.3f); return true;
            case ItemKind.Quill: Shape.Box(t, Vector3.zero, new Vector3(0.015f, 0.015f, 0.22f), Color.white); s = new Vector3(0.03f, 0.03f, 0.22f); return true;
            case ItemKind.Potion: Shape.Prim(PrimitiveType.Cylinder, t, Vector3.zero, new Vector3(0.07f, 0.07f, 0.07f), new Color(0.5f, 0.2f, 0.7f)); s = new Vector3(0.07f, 0.14f, 0.07f); return true;
            case ItemKind.Fish: Shape.Box(t, Vector3.zero, new Vector3(0.08f, 0.05f, 0.3f), metal); s = new Vector3(0.08f, 0.05f, 0.3f); return true;
            case ItemKind.Grain: Shape.Box(t, Vector3.zero, new Vector3(0.2f, 0.25f, 0.18f), new Color(0.8f, 0.7f, 0.45f)); s = new Vector3(0.2f, 0.25f, 0.18f); return true;
            case ItemKind.Herbs: Shape.Box(t, Vector3.zero, new Vector3(0.12f, 0.1f, 0.12f), new Color(0.3f, 0.6f, 0.25f)); s = new Vector3(0.12f, 0.1f, 0.12f); return true;
            case ItemKind.Rosary: Shape.Box(t, Vector3.zero, new Vector3(0.05f, 0.02f, 0.12f), new Color(0.4f, 0.25f, 0.15f)); s = new Vector3(0.05f, 0.02f, 0.12f); return true;
            case ItemKind.Log: Shape.Prim(PrimitiveType.Cylinder, t, Vector3.zero, new Vector3(0.22f, 0.35f, 0.22f), wood).transform.localRotation = Quaternion.Euler(90, 0, 0); s = new Vector3(0.22f, 0.22f, 0.7f); return true;
            case ItemKind.Cheese: Shape.Box(t, Vector3.zero, new Vector3(0.16f, 0.08f, 0.12f), new Color(0.95f, 0.8f, 0.3f)); s = new Vector3(0.16f, 0.08f, 0.12f); return true;
            case ItemKind.Sausage: Shape.Box(t, Vector3.zero, new Vector3(0.05f, 0.05f, 0.22f), new Color(0.6f, 0.25f, 0.15f)); s = new Vector3(0.05f, 0.05f, 0.22f); return true;
            case ItemKind.Hoe: Shape.Box(t, new Vector3(0, 0, 0.3f), new Vector3(0.035f, 0.035f, 1.2f), wood); Shape.Box(t, new Vector3(0, -0.06f, 0.88f), new Vector3(0.16f, 0.12f, 0.03f), metal); s = new Vector3(0.16f, 0.15f, 1.2f); return true;
            case ItemKind.Needle: Shape.Box(t, Vector3.zero, new Vector3(0.01f, 0.01f, 0.06f), metal); s = new Vector3(0.02f, 0.02f, 0.06f); return true;
            case ItemKind.Cup: Shape.Prim(PrimitiveType.Cylinder, t, Vector3.zero, new Vector3(0.1f, 0.06f, 0.1f), wood); s = new Vector3(0.1f, 0.12f, 0.1f); return true;
            case ItemKind.Spear: Shape.Box(t, new Vector3(0, 0, 0.4f), new Vector3(0.035f, 0.035f, 1.8f), wood); Shape.Box(t, new Vector3(0, 0, 1.35f), new Vector3(0.06f, 0.02f, 0.2f), metal); s = new Vector3(0.06f, 0.05f, 1.9f); return true;
            case ItemKind.Dagger: Shape.Box(t, new Vector3(0, 0, 0.1f), new Vector3(0.04f, 0.015f, 0.25f), metal); s = new Vector3(0.08f, 0.03f, 0.32f); return true;
            case ItemKind.Shield: Shape.Prim(PrimitiveType.Cylinder, t, Vector3.zero, new Vector3(0.6f, 0.03f, 0.6f), wood).transform.localRotation = Quaternion.Euler(90, 0, 0); s = new Vector3(0.6f, 0.6f, 0.08f); return true;
            case ItemKind.Doll: Shape.Box(t, Vector3.zero, new Vector3(0.08f, 0.18f, 0.06f), new Color(0.8f, 0.5f, 0.5f)); s = new Vector3(0.08f, 0.18f, 0.06f); return true;
        }
        return false;
    }

    // ================================================================== fabriques v2
    /// Point d'usage sans visuel ni collision (sol de jeu, mur où s'adosser, place de banc d'église...).
    WObj Spot(SoKind k, string label, Vector3 pos, float yaw, Vector3 approach, Vector3? seat = null)
    {
        var go = new GameObject(label); go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        var o = go.AddComponent<WObj>(); o.so = k; o.label = label; o.approachLocal = approach;
        if (seat.HasValue) o.seatLocal = seat.Value;
        o.interior = IsInterior(pos); o.SetHome();
        return o;
    }
    WObj Chair(Vector3 p, float yaw, string label, Family f)
    {
        var c = So(SoKind.Chair, label, p, yaw, PrimitiveType.Cube, new Vector3(0.45f, 0.45f, 0.45f), DarkWood, new Vector3(0, 0, -0.75f));
        c.seatLocal = new Vector3(0, 0.45f, 0); c.family = f;
        return c;
    }
    WObj FamilyTable(Vector3 p, string label, Family f, int chairs)
    {
        var t = Table(p, 0, label); t.family = f; f.table = t;
        var spots = new[] { new Vector3(-0.6f, 0, -0.95f), new Vector3(0.6f, 0, -0.95f), new Vector3(-0.6f, 0, 0.95f), new Vector3(0.6f, 0, 0.95f), new Vector3(-1.6f, 0, 0), new Vector3(1.6f, 0, 0) };
        for (int i = 0; i < chairs && i < spots.Length; i++)
        {
            var sp = spots[i]; float yaw = sp.z < 0 ? 0 : sp.z > 0 ? 180 : sp.x < 0 ? 90 : 270;
            var c = Chair(p + sp, yaw, $"Chaise {i + 1} ({f.name})", f);
            f.seats.Add(c);
        }
        // couvert familial (décor)
        if (Q.UseModels) { Q.Spawn("Food/CookingPot_Soup", t.transform, new Vector3(0, 0.76f, 0), 0, 0.5f); Q.Spawn("Props/FBX/Candle_1", t.transform, new Vector3(0.8f, 0.76f, 0.2f)); }
        return t;
    }
    void Fence(Vector3 a, Vector3 b)
    {
        var d = b - a; float len = d.magnitude; int n = Mathf.Max(1, Mathf.RoundToInt(len / 2));
        var col = Shape.Box(null, (a + b) / 2 + Vector3.up * 0.45f, new Vector3(0.12f, 0.9f, len), Wood, true, Layers.Obstacle, "Clôture");
        col.transform.rotation = Quaternion.LookRotation(d.normalized);
        if (!Q.UseModels) return;
        col.GetComponent<Renderer>().enabled = false;
        for (int i = 0; i < n; i++)
        {
            var p = a + d * ((i + 0.5f) / n);
            var g = Q.Spawn("Village/FBX/Prop_WoodenFence_Single", null, p, 0);
            if (g) g.transform.rotation = Quaternion.LookRotation(Vector3.Cross(d.normalized, Vector3.up)) * Q.Load("Village/FBX/Prop_WoodenFence_Single").transform.localRotation;
        }
    }
    GameObject DecoM(string path, Vector3 pos, float yaw = 0, float scale = 1)
    {
        var g = Q.Spawn(path, null, pos, yaw, scale);
        return g;
    }
    void Tree(Vector3 p, string path, float scale)
    {
        var col = Shape.Box(null, p + Vector3.up * 1.5f, new Vector3(0.5f, 3f, 0.5f), new Color(0.4f, 0.28f, 0.15f), true, Layers.Obstacle, "Tronc");
        if (!Q.UseModels) { Shape.Prim(PrimitiveType.Sphere, col.transform, new Vector3(0, 0.9f, 0), new Vector3(6, 1.2f, 6), new Color(0.25f, 0.5f, 0.2f)); return; }
        col.GetComponent<Renderer>().enabled = false;
        var g = Q.Spawn(path, null, p, R(0, 360), scale);
        if (g) foreach (var r in g.GetComponentsInChildren<Renderer>()) foreach (var m in r.sharedMaterials) if (m && (m.name.Contains("Leaf") || m.name.Contains("Leaves")) && !LeafMats.Contains(m)) { LeafMats.Add(m); LeafBase[m] = m.color; }
    }
    bool FreeForNature(Vector3 p)
    {
        foreach (var r in NoTrees) if (r.Contains(new Vector2(p.x, p.z))) return false;
        return true;
    }

    // ================================================================== monde v2
    void BuildV2World()
    {
        // zones à garder dégagées (village historique, chemins)
        NoTrees.AddRange(new[] { new Rect(-26, -32, 62, 70), new Rect(-44, -16, 18, 36), new Rect(30, -32, 22, 58), new Rect(-12, 34, 40, 30) });
        // ---- place pavée + chemins
        if (Q.UseModels)
        {
            var place = GameObject.Find("Place");
            if (place) place.GetComponent<Renderer>().sharedMaterial = Q.Textured("Village/Textures/T_UnevenBrick_BaseColor", new Vector2(9, 9), new Color(0.85f, 0.82f, 0.76f));
            var path = Q.Textured("Nature/Textures/PathRocks_Diffuse", new Vector2(1, 8), new Color(0.9f, 0.85f, 0.75f));
            void Road(Vector3 a, Vector3 b, float w)
            {
                var d = b - a; var r = Shape.Box(null, (a + b) / 2 + Vector3.up * 0.012f, new Vector3(w, 0.02f, d.magnitude), Color.white, false, 0, "Chemin");
                r.transform.rotation = Quaternion.LookRotation(d.normalized); var mr = r.GetComponent<Renderer>(); mr.sharedMaterial = new Material(path) { mainTextureScale = new Vector2(1, d.magnitude / 3) };
            }
            Road(new Vector3(-13, 0, 2), new Vector3(-30, 0, 8), 2.5f);    // vers l'église
            Road(new Vector3(13, 0, 2), new Vector3(36, 0, 2), 2.5f);      // vers l'écurie / les champs
            Road(new Vector3(0, 0, -11), new Vector3(0, 0, -22), 2.5f);    // poste de garde
            Road(new Vector3(0, 0, 15), new Vector3(0, 0, 34), 2.5f);      // porte nord
            Road(new Vector3(-30, 0, 8), new Vector3(-47, 0, 20), 2f);     // forêt / bûcheron
            Road(new Vector3(30, 0, 2), new Vector3(36, 0, -20), 2f);      // étang
            Road(new Vector3(13, 0, 14), new Vector3(21, 0, 24), 2f);      // maison C
            Road(new Vector3(-13, 0, -8), new Vector3(-22, 0, -26), 2f);   // guérisseuse
        }
        // ---- ferme : enclos des poules, abri
        var coop = So(SoKind.Coop, "Poulailler", new Vector3(-10, 0, -4.6f), 180, PrimitiveType.Cube, new Vector3(0.9f, 0.8f, 0.7f), Wood, new Vector3(0, 0, 1.0f));
        for (int i = 0; i < 4; i++)
            Animal.Create("poule", "Poule", null, new Vector3(-11 + i * 0.8f, 0, -2.6f), new Bounds(new Vector3(-10, 0, -2.5f), new Vector3(5, 1, 3)), new Vector3(0.28f, 0.32f, 0.34f), Color.white);

        // ---- taverne : table C, place de danse, coin à balayer, cheminée, lit d'Eliška
        Table(new Vector3(-13, 0, 6.5f), 0, "Table C");
        Bench(new Vector3(-13, 0, 5.55f), 0, "Banc C1 (taverne)", true);
        Bench(new Vector3(-13, 0, 7.45f), 180, "Banc C2 (taverne)", true);
        Spot(SoKind.SweepSpot, "Sol de la taverne", new Vector3(-12, 0, 15.5f), 0, new Vector3(0, 0, -0.3f));
        Spot(SoKind.LeanSpot, "Mur de la taverne", new Vector3(-7.75f, 0, 15.5f), 90, new Vector3(0, 0, 0.35f));
        So(SoKind.Fireplace, "Cheminée de la taverne", new Vector3(-21.4f, 0, 11), 90, PrimitiveType.Cube, new Vector3(1.4f, 1.1f, 0.7f), Stone, new Vector3(0, 0, 1.2f));
        EliskaBed = Bed(new Vector3(-20.5f, 0, 8.2f), 270, "Lit d'Eliška");

        // ---- maison A (Dvořák)
        AnickaBed = Bed(new Vector3(11.2f, 0, 7.6f), 180, "Lit d'Anička");
        famA = new Family("Dvořák", "Maison A");
        FamilyTable(new Vector3(14.5f, 0, 8.6f), "Table des Dvořák", famA, 4);
        So(SoKind.Fireplace, "Cheminée des Dvořák", new Vector3(21.6f, 0, 11.2f), 270, PrimitiveType.Cube, new Vector3(1.4f, 1.1f, 0.7f), Stone, new Vector3(0, 0, 1.2f)).family = famA;
        Spot(SoKind.SweepSpot, "Sol des Dvořák", new Vector3(17, 0, 11), 0, new Vector3(0, 0, -0.3f)).family = famA;
        // ---- maison B (Svoboda) : 2 lits de plus, table, cheminée ; boulangerie dehors
        VeraBed = Bed(new Vector3(12, 0, -16.6f), 180, "Lit de Věra");
        MatejBed = Bed(new Vector3(15.5f, 0, -16.6f), 180, "Lit de Matěj");
        famB = new Family("Svoboda", "Maison B");
        FamilyTable(new Vector3(19.4f, 0, -15.6f), "Table des Svoboda", famB, 4);
        So(SoKind.Fireplace, "Cheminée des Svoboda", new Vector3(21.6f, 0, -12), 270, PrimitiveType.Cube, new Vector3(1.4f, 1.1f, 0.7f), Stone, new Vector3(0, 0, 1.2f)).family = famB;
        Spot(SoKind.SweepSpot, "Sol des Svoboda", new Vector3(15, 0, -13), 0, new Vector3(0, 0, -0.3f)).family = famB;
        So(SoKind.Oven, "Four à pain", new Vector3(24.6f, 0, -16.5f), 270, PrimitiveType.Cube, new Vector3(1.3f, 1.4f, 1.3f), new Color(0.6f, 0.4f, 0.3f), new Vector3(0, 0, 1.2f));
        So(SoKind.KneadTable, "Pétrin", new Vector3(24.6f, 0, -13.2f), 270, PrimitiveType.Cube, new Vector3(1.4f, 0.85f, 0.7f), Wood, new Vector3(0, 0, 1.0f));
        BreadShelf = new Vector3(24.6f, 0.9f, -13.2f);
        if (Q.UseModels) DecoM("Props/FBX/Barrel_Apples", new Vector3(23.2f, 0, -19));

        // ---- église + cimetière
        Building("Église", new Vector3(-36, 0, 8), new Vector2(12, 18), new Color(0.75f, 0.73f, 0.7f), "est");
        So(SoKind.Altar, "Autel", new Vector3(-40.9f, 0, 8), 90, PrimitiveType.Cube, new Vector3(1.0f, 1.0f, 2.2f), new Color(0.9f, 0.88f, 0.82f), new Vector3(0, 0, 1.1f));
        if (Q.UseModels) { DecoM("Props/FBX/CandleStick_Triple", new Vector3(-40.9f, 1.0f, 7.2f)); DecoM("Props/FBX/CandleStick_Triple", new Vector3(-40.9f, 1.0f, 8.8f)); DecoM("Props/FBX/Chalice", new Vector3(-40.9f, 1.0f, 8)); DecoM("Props/FBX/Banner_1_Cloth", new Vector3(-41.8f, 1.2f, 8), 90); }
        So(SoKind.Lectern, "Lutrin", new Vector3(-39.4f, 0, 11.6f), 90, PrimitiveType.Cube, new Vector3(0.5f, 1.2f, 0.5f), Wood, new Vector3(0, 0, -0.8f));
        foreach (var x in new[] { -37.5f, -35.3f, -33.1f })
            foreach (var zc in new[] { 4.6f, 11.4f })
            {
                var pew = Shape.Box(null, new Vector3(x, 0.22f, zc), new Vector3(0.45f, 0.45f, 2.6f), DarkWood, true, Layers.Obstacle, "Banc d'église");
                if (Q.UseModels) { pew.GetComponent<Renderer>().enabled = false; Q.Fit("Props/FBX/Bench", null, new Vector3(x, 0.225f, zc), new Vector3(0.45f, 0.45f, 2.6f), true, false); }
                foreach (var dz in new[] { -0.6f, 0.6f }) Spot(SoKind.Pew, $"Place d'église {x:0}/{zc + dz:0.0}", new Vector3(x, 0, zc + dz), 270, new Vector3(0, 0, -0.85f), new Vector3(0, 0.45f, 0));
            }
        var desk = So(SoKind.Desk, "Pupitre du curé", new Vector3(-40.6f, 0, 2.2f), 90, PrimitiveType.Cube, new Vector3(0.8f, 0.8f, 1.3f), Wood, new Vector3(0, 0, -1.4f));
        desk.seatLocal = new Vector3(0, 0.45f, -0.7f);
        if (Q.UseModels) Q.Spawn("Props/FBX/Chair_1", desk.transform, new Vector3(0, 0, -0.7f), 0);
        So(SoKind.Bookshelf, "Bibliothèque de l'église", new Vector3(-41.5f, 0, 14.5f), 90, PrimitiveType.Cube, new Vector3(0.6f, 2f, 1.6f), Wood, new Vector3(0, 0, 1.0f));
        Spot(SoKind.SweepSpot, "Nef de l'église", new Vector3(-34, 0, 8), 0, new Vector3(0, 0, -0.3f));
        PriestBed = Bed(new Vector3(-40.6f, 0, 16), 90, "Lit du curé");
        Signs.Add((new Vector3(-36, 5.5f, 8), "Église Saint-Venceslas"));
        // cimetière
        Fence(new Vector3(-42, 0, -15), new Vector3(-30, 0, -15)); Fence(new Vector3(-42, 0, -15), new Vector3(-42, 0, -3)); Fence(new Vector3(-42, 0, -3), new Vector3(-37, 0, -3)); Fence(new Vector3(-34, 0, -3), new Vector3(-30, 0, -3));
        foreach (var gz in new[] { -12.5f, -9.5f, -6.5f }) for (float gx = -40; gx <= -32; gx += 2) GraveSlots.Add(null);
        foreach (var nm in new[] { "Jaroslav Dvořák", "Marie Svobodová", "Old Hynek" }) AddGraveNamed(nm, false);
        Signs.Add((new Vector3(-36, 2.2f, -3), "Cimetière"));

        // ---- maison C (Kopecký : marchand)
        Building("Maison C", new Vector3(26, 0, 24), new Vector2(10, 10), new Color(0.84f, 0.78f, 0.66f), "ouest");
        famC = new Family("Kopecký", "Maison C");
        SimonBed = Bed(new Vector3(24, 0, 27.4f), 0, "Lit de Šimon"); KaterinaBed = Bed(new Vector3(26.5f, 0, 27.4f), 0, "Lit de Kateřina"); JohankaBed = Bed(new Vector3(29.2f, 0, 27.4f), 0, "Lit de Johanka");
        FamilyTable(new Vector3(26.5f, 0, 21.6f), "Table des Kopecký", famC, 4);
        So(SoKind.Fireplace, "Cheminée des Kopecký", new Vector3(30.6f, 0, 23.6f), 270, PrimitiveType.Cube, new Vector3(1.4f, 1.1f, 0.7f), Stone, new Vector3(0, 0, 1.2f)).family = famC;
        So(SoKind.Bookshelf, "Bibliothèque des Kopecký", new Vector3(21.6f, 0, 27.6f), 90, PrimitiveType.Cube, new Vector3(0.6f, 2f, 1.4f), Wood, new Vector3(0, 0, 1.0f)).family = famC;
        Spot(SoKind.SweepSpot, "Sol des Kopecký", new Vector3(24, 0, 24), 0, new Vector3(0, 0, -0.3f)).family = famC;
        // ---- maison D (Procházka : bûcheron), dans la forêt
        Building("Maison D", new Vector3(-52, 0, 20), new Vector2(10, 10), new Color(0.7f, 0.6f, 0.48f), "est");
        famD = new Family("Procházka", "Maison D");
        MilanBed = Bed(new Vector3(-55.5f, 0, 23.3f), 0, "Lit de Milan"); BaraBed = Bed(new Vector3(-53, 0, 23.3f), 0, "Lit de Bára"); JakubBed = Bed(new Vector3(-50.5f, 0, 23.3f), 0, "Lit de Jakub");
        FamilyTable(new Vector3(-53, 0, 17.6f), "Table des Procházka", famD, 4);
        So(SoKind.Fireplace, "Cheminée des Procházka", new Vector3(-56.6f, 0, 19.6f), 90, PrimitiveType.Cube, new Vector3(1.4f, 1.1f, 0.7f), Stone, new Vector3(0, 0, 1.2f)).family = famD;
        Spot(SoKind.SweepSpot, "Sol des Procházka", new Vector3(-51, 0, 20), 0, new Vector3(0, 0, -0.3f)).family = famD;
        So(SoKind.ChoppingBlock, "Billot", new Vector3(-44.5f, 0, 18), 0, PrimitiveType.Cylinder, new Vector3(0.6f, 0.35f, 0.6f), Wood, new Vector3(0, 0, -0.9f));
        for (int i = 0; i < 6; i++) Shape.Prim(PrimitiveType.Cylinder, null, WoodPile + new Vector3(1.2f + (i % 3) * 0.3f, 0.15f + (i / 3) * 0.28f, 0), new Vector3(0.28f, 0.6f, 0.28f), new Color(0.5f, 0.34f, 0.2f)).transform.rotation = Quaternion.Euler(90, 0, 0);
        NoTrees.Add(new Rect(-47, 14, 6, 12));
        // ---- maison E (Novák : les anciens)
        Building("Maison E", new Vector3(-26, 0, 26), new Vector2(10, 6), new Color(0.8f, 0.74f, 0.64f), "est");
        famE = new Family("Novák", "Maison E");
        VojtaBed = Bed(new Vector3(-29.4f, 0, 27.4f), 90, "Lit de Vojta"); ZdenaBed = Bed(new Vector3(-29.4f, 0, 24.6f), 90, "Lit de Zdena");
        Chair(new Vector3(-24, 0, 27.6f), 180, "Chaise 1 (Novák)", famE); Chair(new Vector3(-23, 0, 27.6f), 180, "Chaise 2 (Novák)", famE);
        // ---- guérisseuse
        Building("Cabane de la guérisseuse", new Vector3(-26, 0, -26), new Vector2(10, 6), new Color(0.6f, 0.55f, 0.42f), "est");
        So(SoKind.Cauldron, "Chaudron", new Vector3(-26.5f, 0, -26.5f), 90, PrimitiveType.Cylinder, new Vector3(0.9f, 0.7f, 0.9f), new Color(0.2f, 0.2f, 0.22f), new Vector3(0, 0, 1.1f));
        DorotaBed = Bed(new Vector3(-29.6f, 0, -24.5f), 90, "Lit de Dorota");
        if (Q.UseModels) { DecoM("Props/FBX/Shelf_Small_Bottles", new Vector3(-22.4f, 0, -28.4f), 0); DecoM("Props/FBX/Potion_2", new Vector3(-27.8f, 0.05f, -28.3f)); }
        // ---- marché : étal du marchand
        So(SoKind.Stall, "Étal de Šimon", MarketPos + new Vector3(0, 0, -1.4f), 0, PrimitiveType.Cube, new Vector3(0.2f, 0.2f, 0.2f), Wood, new Vector3(0, 0, -1.05f)).GetComponent<Collider>().enabled = false;
        var stallVis = GameObject.Find("Étal du marché"); if (stallVis && Q.UseModels) { stallVis.GetComponent<Renderer>().enabled = false; var tt = GameObject.Find("Toile"); if (tt) tt.SetActive(false); Q.Fit("Props/FBX/Stall_Empty", null, MarketPos + new Vector3(0, 1.2f, -1.4f), new Vector3(3.4f, 2.4f, 1.6f), true, false); }
        foreach (var (k, off) in new[] { (ItemKind.Cheese, new Vector3(-0.2f, 1.06f, -1.7f)), (ItemKind.Sausage, new Vector3(0.6f, 1.06f, -1.7f)), (ItemKind.Dagger, new Vector3(-1.2f, 1.06f, -1.7f)), (ItemKind.Book, new Vector3(1.0f, 1.06f, -1.75f)) })
            Item(k, MarketPos + off, Items.Fr(k));
        // ---- mendiant, adossements, jeux d'enfants, bassine, mannequin
        Spot(SoKind.BegSpot, "Coin du mendiant", new Vector3(-6.6f, 0, 7.4f), 90, new Vector3(0, 0, 0.1f));
        Spot(SoKind.LeanSpot, "Mur du poste de garde", new Vector3(5.3f, 0, -24), 270, new Vector3(0, 0, 0.35f));
        Spot(SoKind.LeanSpot, "Mur de la maison A", new Vector3(8.1f, 0, 14.5f), 90, new Vector3(0, 0, -0.35f));
        Spot(SoKind.LeanSpot, "Mur de la maison B", new Vector3(8.1f, 0, -9.5f), 90, new Vector3(0, 0, -0.35f));
        Spot(SoKind.GroundSpot, "Coin de jeu 1", new Vector3(2, 0, -1), 0, new Vector3(0, 0, -0.3f), new Vector3(0, 0, 0));
        Spot(SoKind.GroundSpot, "Coin de jeu 2", new Vector3(-3, 0, 4), 180, new Vector3(0, 0, -0.3f), new Vector3(0, 0, 0));
        Spot(SoKind.GroundSpot, "Herbe près de l'étang", new Vector3(36, 0, -18), 135, new Vector3(0, 0, -0.3f), new Vector3(0, 0, 0));
        Spot(SoKind.GroundSpot, "Herbe du verger", new Vector3(-6, 0, 18), 0, new Vector3(0, 0, -0.3f), new Vector3(0, 0, 0));
        So(SoKind.Basin, "Bassine", new Vector3(5.4f, 0, 6), 270, PrimitiveType.Cylinder, new Vector3(0.6f, 0.4f, 0.6f), Wood, new Vector3(0, 0, 0.9f));
        So(SoKind.Dummy, "Mannequin d'entraînement", new Vector3(-6, 0, -22), 0, PrimitiveType.Cube, new Vector3(0.5f, 1.7f, 0.5f), new Color(0.8f, 0.7f, 0.45f), new Vector3(0, 0, 1.2f));
        // ---- écurie : foin du mendiant
        ZikmundHay = So(SoKind.Hay, "Botte de foin", new Vector3(33, 0, -5), 0, PrimitiveType.Cube, new Vector3(1.2f, 0.5f, 2.0f), new Color(0.85f, 0.75f, 0.35f), new Vector3(0, 0, -1.5f));
        ZikmundHay.seatLocal = new Vector3(0, 0.5f, -0.1f); ZikmundHay.seatYaw = 180;
        // ---- étang : pêche, lavoir
        var water = Shape.Box(null, new Vector3(42, 0.02f, -26), new Vector3(12, 0.06f, 8), new Color(0.25f, 0.45f, 0.6f), true, Layers.Obstacle, "Étang");
        water.GetComponent<Renderer>().sharedMaterial = Mats.Get(new Color(0.22f, 0.42f, 0.58f));
        So(SoKind.FishingSpot, "Ponton de pêche", new Vector3(36.4f, 0, -26), 90, PrimitiveType.Cube, new Vector3(0.1f, 0.1f, 0.1f), Wood, new Vector3(0, 0, -1.0f)).GetComponent<Collider>().enabled = false;
        So(SoKind.FishingSpot, "Rive de l'étang", new Vector3(44, 0, -21.6f), 180, PrimitiveType.Cube, new Vector3(0.1f, 0.1f, 0.1f), Wood, new Vector3(0, 0, -1.0f)).GetComponent<Collider>().enabled = false;
        So(SoKind.WashTub, "Lavoir", new Vector3(39.5f, 0, -21.6f), 180, PrimitiveType.Cylinder, new Vector3(0.6f, 0.3f, 0.6f), Wood, new Vector3(0, 0, -0.9f));
        if (Q.UseModels) { for (int i = 0; i < 3; i++) DecoM("Village/FBX/Floor_WoodDark", new Vector3(36.4f - 0.0f + i * 0.01f, 0.08f, -27 + i * 2f - 1), 0, 0.6f); foreach (var rp in new[] { new Vector3(48.5f, 0, -24), new Vector3(47, 0, -30.4f), new Vector3(37, 0, -30.2f) }) DecoM("Nature/FBX/Rock_Medium_" + (1 + (int)R(0, 2.9f)), rp, R(0, 360), 0.7f); }
        // ---- champs (cultures selon la saison) + parcelles
        for (int i = 0; i < 3; i++) Spot(SoKind.FieldPlot, $"Parcelle {i + 1}", new Vector3(37.1f + i * 4.4f, 0, 9 + i * 3.5f), 0, new Vector3(0, 0, -0.7f));
        if (Q.UseModels)
            for (int i = 0; i < 6; i++)
                for (float z = 7; z < 21.5f; z += 1.4f)
                {
                    var p = new Vector3(36 + i * 2.2f, 0.28f, z);
                    foreach (var (m, season) in new[] { ("Crops/Wheat_2", 0), ("Crops/Wheat_4", 1), ("Crops/Pumpkin_4", 2) })
                    {
                        var g = Q.Spawn(i % 3 == 2 && season == 1 ? "Crops/Corn_4" : i % 2 == 1 && season == 1 ? "Crops/Carrot_4" : m, null, p, R(0, 360), 0.9f);
                        if (g) { g.SetActive(false); SeasonCrops.Add((g, season)); }
                    }
                }
        // ---- enclos : vaches, cochon, moutons, âne ; tabouret de traite
        var pen = new Bounds(new Vector3(42, 0, -5), new Vector3(10, 2, 8));
        Fence(new Vector3(36.5f, 0, -9.5f), new Vector3(47.5f, 0, -9.5f)); Fence(new Vector3(47.5f, 0, -9.5f), new Vector3(47.5f, 0, -0.5f)); Fence(new Vector3(47.5f, 0, -0.5f), new Vector3(36.5f, 0, -0.5f)); Fence(new Vector3(36.5f, 0, -0.5f), new Vector3(36.5f, 0, -4)); Fence(new Vector3(36.5f, 0, -6.2f), new Vector3(36.5f, 0, -9.5f));
        var cow = Animal.Create("vache", "Vache Rosa", "Cow", new Vector3(39.5f, 0, -3), new Bounds(new Vector3(39.6f, 0, -3), new Vector3(0.6f, 2, 0.6f)), new Vector3(0.9f, 1.45f, 2.1f), Color.white, 90);
        Animal.Create("vache", "Vache Bětka", "Cow", new Vector3(44, 0, -6), pen, new Vector3(0.9f, 1.45f, 2.1f), new Color(0.5f, 0.35f, 0.2f));
        Animal.Create("cochon", "Cochon", "Pig", new Vector3(45, 0, -3), pen, new Vector3(0.6f, 0.75f, 1.2f), new Color(0.95f, 0.7f, 0.7f));
        Animal.Create("mouton", "Mouton", "Sheep", new Vector3(42, 0, -7.5f), pen, new Vector3(0.6f, 0.85f, 1.0f), Color.white);
        Animal.Create("mouton", "Mouton", "Sheep", new Vector3(41, 0, -2), pen, new Vector3(0.6f, 0.85f, 1.0f), Color.white);
        Animal.Create("âne", "Âne", "Donkey", new Vector3(46, 0, -8), pen, new Vector3(0.6f, 1.5f, 1.6f), Color.gray);
        var ms = Stool(new Vector3(39.6f, 0, -4.4f), 0, "Tabouret de traite"); ms.animal = cow;
        NoTrees.Add(new Rect(35, -11, 14, 12));

        // ---- rempart et lanternes : textures de pierre
        if (Q.UseModels)
        {
            var stone = Q.Textured("Village/Textures/T_UnevenBrick_BaseColor", new Vector2(14, 1.5f), new Color(0.85f, 0.85f, 0.85f));
            foreach (var n in new[] { "Rempart O", "Rempart E", "Chemin de ronde", "Rampe" }) { var g = GameObject.Find(n); if (g) { var mr = g.GetComponent<Renderer>(); mr.sharedMaterial = new Material(stone) { mainTextureScale = new Vector2(g.transform.localScale.x / 2.5f + g.transform.localScale.z / 2.5f, g.transform.localScale.y / 2f) }; } }
            foreach (var lt in GameObject.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (lt.name == "lumière") DecoM("Props/FBX/Lantern_Wall", lt.transform.position + Vector3.down * 0.4f, 0, 1.2f);
            foreach (var g in GameObject.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name == "Lanterne").ToList()) g.GetComponent<Renderer>().enabled = false;
            var rack = GameObject.Find("Râtelier"); if (rack) { rack.GetComponent<Renderer>().enabled = false; Q.Fit("Props/FBX/WeaponStand", null, rack.transform.position, new Vector3(2, 1.2f, 0.5f), false, false); }
            var shelf = GameObject.Find("Étagère"); if (shelf) { shelf.GetComponent<Renderer>().enabled = false; Q.Fit("Props/FBX/Shelf_Simple", null, shelf.transform.position, new Vector3(0.6f, 0.9f, 1.4f), false, false); }
            var counter = GameObject.Find("Comptoir"); if (counter) { counter.GetComponent<Renderer>().sharedMaterial = Q.Textured("Village/Textures/T_WoodTrim_BaseColor", new Vector2(1, 2), Color.white); DecoM("Props/FBX/Shelf_Small_Bottles", new Vector3(-9.3f, 1.1f, 13.2f), 270); }
            var cobbler = GameObject.Find("Établi du cordonnier"); if (cobbler) { cobbler.GetComponent<Renderer>().enabled = false; Q.Fit("Props/FBX/Workbench", null, cobbler.transform.position, new Vector3(0.8f, 0.8f, 1.2f), false, false); }
            var stab = GameObject.Find("Écurie"); if (stab) stab.GetComponent<Renderer>().sharedMaterial = Q.Textured("Village/Textures/T_WoodTrim_BaseColor", new Vector2(4, 1), Color.white);
            // décor : tonneaux, caisses, bannières, puits
            foreach (var (pp, mm) in new[] { (new Vector3(-9.5f, 0, 4.8f), "Props/FBX/Barrel"), (new Vector3(-9.5f, 0, 5.8f), "Props/FBX/Crate_Wooden"), (new Vector3(-20.8f, 0, 4.8f), "Props/FBX/Barrel"), (new Vector3(9.4f, 0, -2.6f), "Props/FBX/FarmCrate_Apple"), (new Vector3(3.6f, 0, -6.2f), "Props/FBX/FarmCrate_Carrot"), (new Vector3(-7.8f, 0, -15.8f), "Props/FBX/Barrel"), (new Vector3(-4.5f, 0, -17.2f), "Props/FBX/Whetstone"), (new Vector3(-19.5f, 0, -11.6f), "Props/FBX/Crate_Wooden"), (new Vector3(31, 0, 1.8f), "Props/FBX/Barrel"), (new Vector3(31.2f, 0, -8), "Village/FBX/Prop_Crate") })
                DecoM(mm, pp, R(0, 360));
            foreach (var bx in new[] { -4f, 4f }) DecoM("Props/FBX/Banner_2", new Vector3(bx, 0, 33.2f), 180, 1.4f);
            var well = WObj.AllObjs.FirstOrDefault(o => o.so == SoKind.Well);
            if (well) { var st = Q.Textured("Village/Textures/T_RockTrim_BaseColor", new Vector2(3, 1), Color.white); foreach (var r in well.GetComponentsInChildren<Renderer>()) r.sharedMaterial = st; Shape.Box(well.transform, new Vector3(-0.7f, 1.1f, 0), new Vector3(0.12f, 1.3f, 0.12f), DarkWood); Shape.Box(well.transform, new Vector3(0.7f, 1.1f, 0), new Vector3(0.12f, 1.3f, 0.12f), DarkWood); Shape.Box(well.transform, new Vector3(0, 1.75f, 0), new Vector3(1.6f, 0.1f, 0.1f), DarkWood); Q.Spawn("Props/FBX/Bucket_Wooden_1", well.transform, new Vector3(0.3f, 0.5f, 0.3f), 0); }
        }

        // ---- nature : forêts autour du village, arbres isolés, buissons, fleurs, herbes, rochers
        string[] trees = { "Nature/FBX/CommonTree_1", "Nature/FBX/CommonTree_2", "Nature/FBX/CommonTree_3", "Nature/FBX/CommonTree_4", "Nature/FBX/CommonTree_5", "Nature/FBX/Pine_1", "Nature/FBX/Pine_2", "Nature/FBX/Pine_3" };
        int placed = 0;
        for (int i = 0; i < 900 && placed < 170; i++)
        {
            var p = new Vector3(R(-63, 63), 0, R(-63, 63));
            bool forest = p.x < -42 || p.z > 38 || p.z < -38 || p.x > 52;
            if (!forest && R(0, 1) > 0.05f) continue;
            if (!FreeForNature(p)) continue;
            if (p.z > 33 && p.z < 36) continue;
            bool pine = p.x < -42 || p.z > 45;
            Tree(p, trees[pine ? 5 + (int)R(0, 2.99f) : (int)R(0, 4.99f)], R(0.8f, 1.25f));
            placed++;
        }
        foreach (var tp in new[] { new Vector3(-6, 0, 19), new Vector3(7, 0, 22), new Vector3(-24, 0, 0), new Vector3(24, 0, 6), new Vector3(-44, 0, 4), new Vector3(-28, 0, -10) }) Tree(tp, trees[(int)R(0, 4.99f)], 1);
        if (Q.UseModels)
        {
            string[] small = { "Nature/FBX/Bush_Common", "Nature/FBX/Bush_Common_Flowers", "Nature/FBX/Grass_Common_Short", "Nature/FBX/Grass_Common_Tall", "Nature/FBX/Flower_3_Group", "Nature/FBX/Flower_4_Group", "Nature/FBX/Fern_1", "Nature/FBX/Plant_1", "Nature/FBX/Rock_Medium_1", "Nature/FBX/Rock_Medium_2", "Nature/FBX/Pebble_Round_3" };
            int sp = 0;
            for (int i = 0; i < 3000 && sp < 520; i++)
            {
                var p = new Vector3(R(-63, 63), 0, R(-63, 63));
                if (Mathf.Abs(p.x) < 13 && p.z > -11 && p.z < 15) continue; // place pavée
                bool ok = true;
                foreach (var b in Homes.Values) if (new Rect(b.min.x - 0.6f, b.min.z - 0.6f, b.size.x + 1.2f, b.size.z + 1.2f).Contains(new Vector2(p.x, p.z))) { ok = false; break; }
                if (!ok || (p.x > 35 && p.x < 48 && p.z > 6 && p.z < 22) || (p.x > 35 && p.x < 49 && p.z > -31 && p.z < -21)) continue;
                bool inZone = false; foreach (var z in NoTrees) if (z.Contains(new Vector2(p.x, p.z)) && z.width < 30) { inZone = true; break; }
                int k = (int)R(0, small.Length - 0.01f);
                if (inZone && k != 2 && k != 4 && k != 5) continue; // dans les cours et enclos : seulement herbes et fleurs
                float sc = small[k].Contains("Fern") ? R(0.18f, 0.3f) : small[k].Contains("Plant_1") ? R(0.35f, 0.6f) : k >= 8 ? R(0.3f, 0.6f) : R(0.7f, 1.3f);
                DecoM(small[k], p, R(0, 360), sc);
                sp++;
            }
            DecoM("Nature/FBX/DeadTree_1", new Vector3(-38, 0, -16), 30, 1);
        }
        Weather.ApplySeason();
    }

    // ================================================================== PNJ v2 + familles
    static Family famA, famB, famC, famD, famE;
    WObj EliskaBed, AnickaBed, VeraBed, MatejBed, PriestBed, SimonBed, KaterinaBed, JohankaBed, MilanBed, BaraBed, JakubBed, VojtaBed, ZdenaBed, DorotaBed, ZikmundHay;
    static Vector3 BreadShelf;

    static Npc N(string start) => Npc.All.First(n => n.displayName.StartsWith(start));
    Npc V2(string name, Role role, Color col, Vector3 pos, WObj bed, Family f, string job, int wage, bool female, float age, Personality p, int money)
    {
        var n = Npc.Create(name, role, col, pos, 0);
        n.v2 = true; n.bed = bed; if (bed) n.homeStash = bed.linkedStash; n.goapWorld = new GWorld { money = money };
        n.hunger = Random.Range(10, 40); n.female = female; n.age = age; n.job = job; n.wage = wage; n.pers = p;
        n.bravery = p.Bravery; n.friendliness = p.A;
        if (f != null) { n.family = f; f.members.Add(n); }
        return n;
    }
    static void Join(Npc n, Family f, string job, int wage, bool female, float age, Personality p)
    {
        n.family = f; if (f != null) f.members.Add(n); n.job = job; n.wage = wage; n.female = female; n.age = age; n.pers = p;
    }
    static void Marry(Npc a, Npc b, float romance = 75) { a.spouse = b; b.spouse = a; var r = a.RelTo(b); r.friendship = 60; r.romance = romance; r.kin = b.female ? "épouse" : "époux"; var r2 = b.RelTo(a); r2.friendship = 60; r2.romance = romance; r2.kin = a.female ? "épouse" : "époux"; }
    static void Parent(Npc parent, Npc child) { if (!parent || !child) return; parent.children.Add(child); child.parents.Add(parent); parent.RelTo(child).friendship = 75; parent.RelTo(child).kin = child.female ? "fille" : "fils"; child.RelTo(parent).friendship = 65; child.RelTo(parent).kin = parent.female ? "mère" : "père"; }

    void BuildV2Npcs()
    {
        var P = (System.Func<float, float, float, float, float, Personality>)Personality.Of;
        // ---- PNJ historiques : identité v2 (les valeurs des scénarios des slides restent inchangées)
        Join(N("Jan"), famA, "pêcheur", 4, false, 45, P(0.4f, 0.3f, 0.65f, 0.75f, 0.65f));
        Join(N("Hana"), famA, "ménagère", 0, true, 42, P(0.35f, 0.8f, 0.4f, 0.8f, 0.55f));
        Join(N("Karel"), famA, "valet de ferme", 4, false, 20, P(0.7f, 0.25f, 0.85f, 0.55f, 0.3f));
        Join(N("Petr"), famB, "fermier", 5, false, 67, P(0.2f, 0.75f, 0.35f, 0.45f, 0.4f));
        Join(N("Ondrej"), famB, "charretier", 5, false, 24, P(0.75f, 0.5f, 0.6f, 0.6f, 0.35f));
        Join(N("Bohdan"), famB, "forgeron", 7, false, 38, P(0.3f, 0.85f, 0.3f, 0.35f, 0.25f));
        Join(N("Marta"), new Family("Horák", "Taverne"), "aubergiste", 0, true, 50, P(0.5f, 0.7f, 0.8f, 0.6f, 0.35f));
        Join(N("Tomas"), new Family("Černý", "Poste de garde"), "garde", 6, false, 34, P(0.3f, 0.8f, 0.45f, 0.35f, 0.2f));
        Join(N("Lida"), N("Tomas").family, "garde des remparts", 6, true, 31, P(0.45f, 0.7f, 0.55f, 0.5f, 0.3f));
        Join(N("Radek"), null, "archer", 6, false, 27, P(0.55f, 0.6f, 0.25f, 0.4f, 0.45f));
        Join(N("Vojta"), famE, "ancien", 0, false, 70, P(0.25f, 0.6f, 0.5f, 0.4f, 0.3f));
        Join(N("Zdena"), famE, "ancienne", 0, true, 68, P(0.6f, 0.65f, 0.6f, 0.75f, 0.5f));
        foreach (var b in Bandits) { b.pers = P(0.4f, 0.2f, 0.5f, 0.05f, 0.6f); b.age = 30; b.job = "bandit"; }
        N("Zdena").bed = ZdenaBed; N("Vojta").bed = VojtaBed;
        famA.home = Homes["Maison A"]; famB.home = Homes["Maison B"]; famC.home = Homes["Maison C"]; famD.home = Homes["Maison D"]; famE.home = Homes["Maison E"];
        N("Marta").family.home = Homes["Taverne"]; N("Tomas").family.home = Homes["Poste de garde"];

        // ---- nouveaux PNJ
        var anicka = V2("Anička", Role.Child, new Color(0.95f, 0.75f, 0.4f), new Vector3(2, 0, -1.5f), AnickaBed, famA, "enfant", 0, true, 9, P(0.85f, 0.35f, 0.8f, 0.7f, 0.4f), 1);
        var vera = V2("Věra", Role.Baker, new Color(0.85f, 0.55f, 0.45f), new Vector3(23, 0, -14.5f), VeraBed, famB, "boulangère", 5, true, 36, P(0.4f, 0.85f, 0.55f, 0.7f, 0.45f), 6);
        var matej = V2("Matěj", Role.Child, new Color(0.5f, 0.7f, 0.95f), new Vector3(-2.5f, 0, 3.4f), MatejBed, famB, "enfant", 0, false, 7, P(0.7f, 0.2f, 0.9f, 0.5f, 0.3f), 0);
        var eliska = V2("Eliška", Role.Waitress, new Color(0.9f, 0.45f, 0.6f), new Vector3(-12, 0, 12), EliskaBed, N("Marta").family, "serveuse", 3, true, 19, P(0.65f, 0.55f, 0.75f, 0.7f, 0.55f), 4);
        var simon = V2("Šimon", Role.Merchant, new Color(0.55f, 0.25f, 0.55f), MarketPos + new Vector3(0, 0, -2.6f), SimonBed, famC, "marchand", 0, false, 46, P(0.6f, 0.75f, 0.7f, 0.3f, 0.45f), 40);
        var katerina = V2("Kateřina", Role.Homemaker, new Color(0.35f, 0.55f, 0.45f), new Vector3(25, 0, 23), KaterinaBed, famC, "épouse du marchand", 0, true, 41, P(0.55f, 0.6f, 0.35f, 0.65f, 0.7f), 8);
        var johanka = V2("Johanka", Role.Homemaker, new Color(0.95f, 0.85f, 0.5f), new Vector3(27, 0, 23), JohankaBed, famC, "fille du marchand", 0, true, 15, P(0.9f, 0.3f, 0.6f, 0.6f, 0.6f), 3);
        var milan = V2("Milan", Role.Woodcutter, new Color(0.4f, 0.5f, 0.25f), new Vector3(-45, 0, 16.5f), MilanBed, famD, "bûcheron", 5, false, 40, P(0.25f, 0.65f, 0.2f, 0.55f, 0.25f), 7);
        var bara = V2("Bára", Role.Homemaker, new Color(0.7f, 0.45f, 0.3f), new Vector3(-51, 0, 19), BaraBed, famD, "ménagère", 0, true, 37, P(0.45f, 0.7f, 0.65f, 0.85f, 0.4f), 3);
        var jakub = V2("Jakub", Role.Child, new Color(0.6f, 0.75f, 0.35f), new Vector3(-48, 0, 19), JakubBed, famD, "enfant", 0, false, 12, P(0.6f, 0.3f, 0.5f, 0.35f, 0.5f), 0);
        var augustin = V2("Père Augustin", Role.Priest, new Color(0.15f, 0.15f, 0.18f), new Vector3(-38, 0, 8), PriestBed, null, "curé", 3, false, 58, P(0.3f, 0.9f, 0.45f, 0.8f, 0.3f), 15);
        var dorota = V2("Dorota", Role.Healer, new Color(0.4f, 0.3f, 0.45f), new Vector3(-25, 0, -25), DorotaBed, null, "guérisseuse", 0, true, 58, P(0.85f, 0.6f, 0.25f, 0.6f, 0.4f), 10);
        var zikmund = V2("Zikmund", Role.Beggar, new Color(0.45f, 0.4f, 0.35f), new Vector3(-6.2f, 0, 6.6f), ZikmundHay, null, "mendiant", 0, false, 55, P(0.5f, 0.15f, 0.4f, 0.6f, 0.75f), 0);
        Healer = dorota; Priest = augustin; Merchant = simon; Baker = vera;
        milan.GiveOwned(Item(ItemKind.Axe, milan.transform.position, "Hache de Milan")); milan.owned[0].cat = ItemCat.Weapon;
        simon.GiveOwned(Item(ItemKind.Dagger, simon.transform.position, "Dague de Šimon"));
        zikmund.hunger = 70; zikmund.dirt = 85;
        var dog = Animal.Create("chien", "Brok (chien)", "Husky", new Vector3(-46, 0, 18), new Bounds(), new Vector3(0.45f, 0.75f, 1.0f), new Color(0.6f, 0.6f, 0.62f));
        dog.master = milan;

        // ---- liens de parenté
        Marry(N("Jan"), N("Hana")); Marry(N("Bohdan"), vera); Marry(simon, katerina, 45); Marry(milan, bara, 85); Marry(N("Tomas"), N("Lida")); Marry(N("Vojta"), N("Zdena"), 90);
        foreach (var c in new[] { N("Karel"), anicka }) { Parent(N("Jan"), c); Parent(N("Hana"), c); }
        Parent(N("Zdena"), N("Hana")); Parent(N("Vojta"), N("Hana"));
        foreach (var c in new[] { N("Bohdan"), N("Ondrej") }) Parent(N("Petr"), c);
        Parent(N("Bohdan"), matej); Parent(vera, matej);
        Parent(simon, johanka); Parent(katerina, johanka);
        Parent(milan, jakub); Parent(bara, jakub);
        Parent(N("Marta"), eliska);
        foreach (var f in Family.All) foreach (var a in f.members) foreach (var b in f.members) if (a != b && a.RelTo(b).friendship < 40) { a.RelTo(b).friendship = 45; if (a.RelTo(b).kin == "") a.RelTo(b).kin = "famille"; }
        // frères et sœurs
        void Sib(Npc a, Npc b) { a.RelTo(b).kin = b.female ? "sœur" : "frère"; b.RelTo(a).kin = a.female ? "sœur" : "frère"; a.RelTo(b).friendship = b.RelTo(a).friendship = 55; }
        Sib(N("Karel"), anicka); Sib(N("Bohdan"), N("Ondrej"));
        // inimitiés et amourettes (drames du village)
        void Feud(Npc a, Npc b, float v) { a.RelTo(b).friendship = v; b.RelTo(a).friendship = v; }
        Feud(N("Bohdan"), simon, -55);                // dette impayée
        Feud(zikmund, N("Tomas"), -35);
        Feud(dorota, augustin, -25);                  // la sorcière et le curé
        Feud(N("Marta"), N("Jan"), 40);
        N("Karel").RelTo(eliska).romance = 45; eliska.RelTo(N("Karel")).romance = 35; Feud(N("Karel"), eliska, 50);
        N("Ondrej").RelTo(johanka).friendship = 30;
        // rumeurs initiales
        Rumors.Add("dette", "doit 30 sous à Šimon depuis l'hiver", -0.3f, false, N("Bohdan"), new[] { simon, katerina, N("Marta"), N("Karel") });
        Rumors.Add("amour", "en pince pour Eliška", 0.2f, false, N("Karel"), new[] { anicka, N("Hana"), eliska });
        Rumors.Add("sorcière", "fait pousser des herbes du diable", -0.2f, false, dorota, new[] { augustin, katerina });
        // objets du foyer (prendre = voler)
        foreach (var o in WObj.AllObjs.ToList())
        {
            if (o.label.Contains("(") && o.so != SoKind.None) continue;
            if (!o.IsItem) continue;
            var mp = o.transform.position;
            if (Vector3.Distance(mp, MarketPos) < 3 && o.item != ItemKind.Coins) { o.shop = simon; o.price = Economy.Price(o.item); }
        }
        famA.home = Homes["Maison A"];
    }

    /// Modèles Quaternius des PNJ (teintes pour différencier les tenues).
    void DressNpcs()
    {
        var models = new Dictionary<string, (string m, Color tint)>
        {
            { "Jan", ("Chars/M_Farmer", Color.white) }, { "Hana", ("Chars/F_Medieval", Color.white) }, { "Karel", ("Chars/M_Worker", new Color(0.9f, 0.8f, 0.7f)) },
            { "Petr", ("Chars/M_Farmer", new Color(0.75f, 0.85f, 0.7f)) }, { "Ondrej", ("Chars/M_Adventurer", Color.white) }, { "Bohdan", ("Chars/M_Worker", new Color(0.6f, 0.6f, 0.65f)) },
            { "Marta", ("Chars/F_Worker", Color.white) }, { "Tomas", ("Chars/M_Adventurer", new Color(0.85f, 0.55f, 0.55f)) }, { "Radek", ("Chars/M_Adventurer", new Color(0.65f, 0.75f, 0.6f)) },
            { "Lida", ("Chars/F_Soldier", Color.white) }, { "Vojta", ("Chars/M_King", new Color(0.7f, 0.7f, 0.6f)) }, { "Zdena", ("Chars/F_Formal", new Color(0.8f, 0.75f, 0.7f)) },
            { "Bandit", ("Chars/M_Worker", new Color(0.3f, 0.28f, 0.28f)) },
            { "Anička", ("Chars/F_Casual", new Color(1f, 0.85f, 0.7f)) }, { "Věra", ("Chars/F_Worker", new Color(0.9f, 0.75f, 0.65f)) }, { "Matěj", ("Chars/M_Casual", Color.white) },
            { "Eliška", ("Chars/F_Casual", Color.white) }, { "Šimon", ("Chars/M_King", Color.white) }, { "Kateřina", ("Chars/F_Formal", Color.white) }, { "Johanka", ("Chars/F_Adventurer", Color.white) },
            { "Milan", ("Chars/M_Worker", new Color(0.7f, 0.8f, 0.6f)) }, { "Bára", ("Chars/F_Medieval", new Color(0.85f, 0.7f, 0.6f)) }, { "Jakub", ("Chars/M_Casual2", Color.white) },
            { "Père Augustin", ("Chars/M_Suit", new Color(0.35f, 0.33f, 0.35f)) }, { "Dorota", ("Chars/F_Witch", Color.white) }, { "Zikmund", ("Chars/M_Farmer", new Color(0.55f, 0.5f, 0.45f)) },
        };
        foreach (var n in Npc.All)
        {
            n.UpdateAgeScale();
            var key = models.Keys.FirstOrDefault(k => n.displayName.StartsWith(k));
            if (key == null || !Q.UseModels) continue;
            n.SetBody(models[key].m, 1f);
            n.TintClothes(models[key].tint);
        }
        // masque les cubes des smart objects habillés d'un modèle
        if (Q.UseModels) foreach (var o in WObj.AllObjs) if (o.GetComponentInChildren<QModel>()) Q.HideCubes(o.transform);
    }

    // ================================================================== services utilisés par les arbres
    public static Vector3 ShelterFor(Npc n)
    {
        if (n.family != null && n.family.home.size != Vector3.zero) return n.family.home.center + new Vector3(Random.Range(-1.5f, 1.5f), -1, Random.Range(-1.5f, 1.5f));
        var t = Homes.TryGetValue("Taverne", out var b) ? b.center : new Vector3(-15, 0, 11);
        return t + new Vector3(Random.Range(-2f, 2f), -1, Random.Range(-2f, 2f));
    }
    public static Vector3 TavernFloor() => new Vector3(-13 + Random.Range(-1.2f, 1.2f), 0, 11 + Random.Range(-1.5f, 1.5f));
    public static Vector3 ForestEdge() => new Vector3(Random.Range(-46f, -42f), 0, Random.Range(-2f, 12f));
    public static void BakeBread(Npc baker)
    {
        int n = WObj.AllObjs.Count(o => o.shop == baker && o.holder == null && o.gameObject.activeInHierarchy);
        if (n >= 4) return;
        var b = Item(ItemKind.Bread, BreadShelf + new Vector3(0, 0, -0.5f + n * 0.3f), "Pain chaud");
        b.shop = baker; b.price = Economy.Price(ItemKind.Bread);
    }
    public static Npc SpawnChild(string name, bool girl, Npc mother, Npc father, float age)
    {
        if (!I) return null;
        var f = mother.family;
        var pos = mother.transform.position + mother.transform.right;
        var cradle = I.Bed(f != null && f.home.size != Vector3.zero ? f.home.center + new Vector3(Random.Range(-2f, 2f), -1, Random.Range(-2f, 2f)) : pos, 0, "Berceau de " + name);
        cradle.transform.localScale = new Vector3(0.6f, 0.8f, 0.5f);
        var p = mother.pers; var q = father ? father.pers : p;
        var pers = Personality.Of(Mix(p.O, q.O), Mix(p.C, q.C), Mix(p.E, q.E), Mix(p.A, q.A), Mix(p.N, q.N));
        var n = Npc.Create(name, Role.Child, Color.Lerp(mother.color, father ? father.color : mother.color, 0.5f), pos, 0);
        n.v2 = true; n.bed = cradle; n.goapWorld = new GWorld(); n.female = girl; n.age = age; n.job = "bébé"; n.pers = pers; n.family = f; f?.members.Add(n);
        n.state[El.Equipment] = new Elem("vetements", -1);
        Parent(mother, n); if (father) Parent(father, n);
        n.UpdateAgeScale();
        if (Q.UseModels) n.SetBody(girl ? "Chars/F_Casual" : "Chars/M_Casual", 1);
        return n;
    }
    static float Mix(float a, float b) => Mathf.Clamp01((a + b) / 2 + Random.Range(-0.2f, 0.2f));

    public static void AddGrave(Npc n) { if (I) I.AddGraveNamed(n.displayName, true); }
    void AddGraveNamed(string name, bool fresh)
    {
        int i = graveCount++;
        int row = i / 5, col = i % 5;
        var p = new Vector3(-40 + col * 2, 0, -12.5f + row * 3);
        var g = So(SoKind.Grave, "Tombe de " + name, p, 0, PrimitiveType.Cube, new Vector3(0.7f, 0.9f, 0.18f), new Color(0.55f, 0.55f, 0.56f), new Vector3(0, 0, 1.1f));
        Shape.Box(g.transform, new Vector3(0, 0.03f, 0.7f), new Vector3(0.9f, 0.08f, 1.6f), fresh ? new Color(0.35f, 0.25f, 0.15f) : new Color(0.3f, 0.45f, 0.25f), false, 0, "terre");
        if (Q.UseModels) { foreach (var r in g.GetComponentsInChildren<Renderer>()) if (r.name == "visuel") r.sharedMaterial = Q.Textured("Village/Textures/T_RockTrim_BaseColor", Vector2.one, Color.white); if (fresh) Q.Spawn("Nature/FBX/Flower_3_Group", g.transform, new Vector3(0, 0.05f, 0.5f), 0, 0.5f); }
        Signs.Add((p + Vector3.up * 1.2f, name));
        if (fresh && Nav.Ready) GameLog.Add($"[CIMETIÈRE] Une tombe est creusée pour {name}.");
    }
    public static void ResurrectAll()
    {
        foreach (var n in Npc.All.ToList()) if (n.dead && n.role != Role.Bandit) n.Resurrect();
        GameLog.Add("[MIRACLE] Tous les villageois sont ressuscités !");
    }
    public static void ApplySeasonVisuals(int season)
    {
        foreach (var (g, s) in SeasonCrops) if (g) g.SetActive(s == season);
        var tint = new[] { new Color(1, 1, 1), new Color(0.95f, 1, 0.85f), new Color(1.25f, 0.75f, 0.35f), new Color(0.85f, 0.85f, 0.9f) }[season];
        foreach (var m in LeafMats) if (m && LeafBase.TryGetValue(m, out var c)) m.color = new Color(c.r * tint.r, c.g * tint.g, c.b * tint.b, c.a);
    }
}
