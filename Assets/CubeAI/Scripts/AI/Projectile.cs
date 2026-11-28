using UnityEngine;

/// Flèches et rochers (combat à distance, mini-jeux).
public class Projectile : MonoBehaviour
{
    Vector3 vel; object owner; float dmg; float born; bool rock;

    public static void Fire(Vector3 from, Vector3 target, object owner, float dmg, bool rock)
    {
        var go = rock ? Shape.Prim(PrimitiveType.Sphere, null, from, Vector3.one * 0.3f, new Color(0.5f, 0.5f, 0.5f))
                      : Shape.Box(null, from, new Vector3(0.05f, 0.05f, 0.7f), new Color(0.45f, 0.3f, 0.15f));
        go.transform.position = from;
        var p = go.AddComponent<Projectile>();
        p.owner = owner; p.dmg = dmg; p.born = Time.time; p.rock = rock;
        float speed = rock ? 11f : 32f;
        var d = target - from;
        float t = d.magnitude / speed;
        // compensation de la gravité
        p.vel = d / t + Vector3.up * (0.5f * 9.81f * t);
        if (!rock) p.vel = d.normalized * speed + Vector3.up * (0.5f * 9.81f * t);
    }

    void Update()
    {
        vel += Physics.gravity * Time.deltaTime;
        var step = vel * Time.deltaTime;
        if (Physics.Raycast(transform.position, step.normalized, out var hit, step.magnitude + 0.05f, ~0, QueryTriggerInteraction.Ignore))
        {
            var n = hit.collider.GetComponentInParent<Npc>();
            var p = hit.collider.GetComponentInParent<PlayerCtl>();
            if (n && ReferenceEquals(n, owner) || p && ReferenceEquals(p, owner)) { transform.position += step; return; }
            if (n) n.OnHit(owner, dmg, rock ? "rocher" : "flèche");
            else if (p) p.TakeDamage(dmg, owner as Npc);
            Noise.Emit(hit.point, 6, owner, "impact");
            transform.position = hit.point;
            enabled = false;
            Destroy(gameObject, 4f);
            return;
        }
        transform.position += step;
        if (!rock) transform.rotation = Quaternion.LookRotation(vel);
        if (Time.time - born > 6) Destroy(gameObject);
    }
}
