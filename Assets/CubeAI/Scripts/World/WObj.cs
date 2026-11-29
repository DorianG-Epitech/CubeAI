using System.Collections.Generic;
using UnityEngine;

public enum SoKind { None, Bench, Stool, Bed, Table, Stash, GuardStash, Stove, Barrel, Horse, Cart, Battlement, RockPile, Basket, Workbench, Well,
    Chair, Pew, Altar, Lectern, LeanSpot, WashTub, Basin, ChoppingBlock, FishingSpot, FieldPlot, Cow, Coop, Oven, KneadTable, Fireplace, BegSpot, Stall, Desk, Grave, Dummy, DiceTable, SweepSpot, GroundSpot, Bookshelf, Cauldron, Hay }
public enum ItemKind { None, Bowl, Fork, Spoon, Bread, Carrot, Coins, Sword, Club, Bow, Rock, Torch, Chicken, Beer, Clothes, Shoe, Hammer, Ladle, Apple,
    Axe, Broom, FishingRod, Book, Dice, Scythe, Bucket, Dough, Laundry, Quill, Potion, Fish, Grain, Herbs, Rosary, Log, Cheese, Sausage, Hoe, Needle, Cup, Spear, Dagger, Shield, Doll }
public enum ItemCat { None, Food, Ingredient, Money, Weapon, Tool, Light, Misc }

/// Objet du monde identifié par un wuid (slides 41-52 : "wuid – identifiant d'objet dans le monde", "so – smart object").
public class WObj : MonoBehaviour
{
    static readonly Dictionary<int, WObj> reg = new Dictionary<int, WObj>();
    static int nextId = 100;
    public static IEnumerable<WObj> AllObjs => reg.Values;
    public static WObj Get(int id) => id >= 0 && reg.TryGetValue(id, out var o) ? o : null;

    public int wuid;
    public string label;
    public SoKind so;
    public ItemKind item;
    public ItemCat cat;
    public int value;        // valeur (argent, dégâts...)
    public float damage = 5;
    public bool holsterable; // arme/torche portée à la ceinture
    public Npc owner;        // propriétaire (étui)
    public Npc reservedBy;   // réservation (slide 33 : cheval)
    public Npc user;         // occupant actuel (banc, lit...)
    public object holder;    // Npc / PlayerCtl / null
    public bool inHolster;
    public Vector3 homePos; public Quaternion homeRot; // "sa place"
    public bool hasHome;
    public Vector3 seatLocal = new Vector3(0, 0.45f, 0);
    public Vector3 approachLocal = new Vector3(0, 0, 1.1f);
    public float seatYaw;    // orientation assise
    public bool full;        // bol rempli / chope pleine
    public bool interior;
    public WObj linkedStash; // coffre près du lit
    public int price;        // prix de vente (étal du marchand) ; 0 = pas à vendre
    public Npc shop;         // marchand qui vend cet objet (le prendre sans payer = vol)
    public Family family;    // foyer propriétaire (maison, table, nourriture)
    public Npc stolenFrom;   // objet volé (à rendre au garde)
    public Animal animal;    // vache traite, cheval...
    public Rigidbody rb;
    public Light lightSrc;
    public float thrownDamage;
    public object thrownBy;

    public bool IsItem => item != ItemKind.None;
    public bool IsHeld => holder != null;

    void Awake()
    {
        wuid = nextId++;
        reg[wuid] = this;
    }
    void OnDestroy() { reg.Remove(wuid); }

    public static void ForceId(WObj o, int id) { reg.Remove(o.wuid); o.wuid = id; reg[id] = o; nextId = Mathf.Max(nextId, id + 1); }

    public void SetHome() { homePos = transform.position; homeRot = transform.rotation; hasHome = true; }

    public Vector3 SeatPos => transform.TransformPoint(seatLocal);
    public Vector3 ApproachPos
    {
        get
        {
            if (IsItem)
            {
                if (holder is Npc n) return n.transform.position;
                if (holder is PlayerCtl p) return p.transform.position;
                return new Vector3(transform.position.x, 0, transform.position.z);
            }
            var a = transform.TransformPoint(approachLocal);
            return a;
        }
    }

    // ---------- manipulation physique ----------
    public void AttachTo(Transform anchor, object who)
    {
        holder = who; inHolster = false;
        if (rb) { rb.isKinematic = true; rb.detectCollisions = false; }
        transform.SetParent(anchor, false);
        transform.localPosition = Vector3.zero; transform.localRotation = Quaternion.identity;
        gameObject.SetActive(true);
        thrownDamage = 0;
    }

    public void Holster(Transform beltAnchor, Npc n)
    {
        holder = n; inHolster = true;
        if (rb) { rb.isKinematic = true; rb.detectCollisions = false; }
        transform.SetParent(beltAnchor, false);
        transform.localPosition = Vector3.zero; transform.localRotation = Quaternion.Euler(0, 0, 70);
        gameObject.SetActive(true);
    }

    public void PlaceAt(Vector3 pos, Quaternion rot)
    {
        holder = null; inHolster = false;
        transform.SetParent(null, true);
        transform.SetPositionAndRotation(pos, rot);
        gameObject.SetActive(true);
        if (rb) { rb.isKinematic = true; rb.detectCollisions = true; rb.linearVelocity = Vector3.zero; }
    }

    public void PutHome() { if (hasHome) PlaceAt(homePos, homeRot); }

    public void Drop(Vector3 pos, Vector3 vel, object by = null, float dmg = 0)
    {
        holder = null; inHolster = false;
        transform.SetParent(null, true);
        transform.position = pos;
        gameObject.SetActive(true);
        if (rb)
        {
            rb.isKinematic = false; rb.detectCollisions = true;
            rb.linearVelocity = vel; rb.angularVelocity = Random.insideUnitSphere * 6f;
        }
        thrownBy = by; thrownDamage = dmg;
    }

    public void Stash(WObj stash)
    {
        holder = stash; inHolster = false;
        transform.SetParent(stash.transform, true);
        transform.localPosition = new Vector3(Random.Range(-0.3f, 0.3f), 0.55f, Random.Range(-0.15f, 0.15f));
        if (rb) { rb.isKinematic = true; rb.detectCollisions = true; }
    }

    void OnCollisionEnter(Collision c)
    {
        if (thrownDamage <= 0) return;
        if (rb && rb.linearVelocity.magnitude < 2f && c.relativeVelocity.magnitude < 3f) { thrownDamage = 0; return; }
        var n = c.collider.GetComponentInParent<Npc>();
        if (n && !ReferenceEquals(n, thrownBy)) n.OnHit(thrownBy, thrownDamage, "projectile : " + label);
        var p = c.collider.GetComponentInParent<PlayerCtl>();
        if (p && !ReferenceEquals(p, thrownBy)) p.TakeDamage(thrownDamage, thrownBy as Npc);
        Noise.Emit(transform.position, 8f, thrownBy, "bruit d'impact");
        thrownDamage = 0;
    }

    public void OnMessage(string msg, object from)
    {
        // Messages envoyés aux objets (slide 8)
        if (so == SoKind.Stove && lightSrc) lightSrc.enabled = msg == "allumer" || (msg != "éteindre" && !lightSrc.enabled);
        GameLog.Add($"[message → {label}] {msg}");
    }
}
