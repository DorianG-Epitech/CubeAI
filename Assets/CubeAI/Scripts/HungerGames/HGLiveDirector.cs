using System.Linq;
using UnityEngine;

/// Réalisateur caméra automatique pour le live vertical 9:16 :
/// choisit l'action la plus dramatique (combat, parachute, Juges, duel final, spectateur),
/// garde un plan au moins 3,5 s pour éviter les coupes nerveuses, et orbite en douceur.
public class HGLiveDirector : MonoBehaviour
{
    HGGame game;
    HGLive live;
    HGTribute focus;
    Vector3 focusPoint;
    bool usePoint;
    float holdUntil, nextEval, orbitAng, desiredDist = 11f;
    public HGTribute CurrentFocus => focus;

    public void Init(HGGame g, HGLive l) { game = g; live = l; orbitAng = 25f; }

    public void FocusMoment(HGTribute t, float holdSec = 4f, float dist = 9.5f)
    {
        if (!t || !t.alive) return;
        focus = t; usePoint = false; desiredDist = dist;
        holdUntil = Time.unscaledTime + holdSec;
        if (game) game.Follow = t;
    }

    public void FocusWorldPoint(Vector3 p, float holdSec = 3.5f, float dist = 16f)
    {
        focusPoint = p; usePoint = true; focus = null; desiredDist = dist;
        holdUntil = Time.unscaledTime + holdSec;
        if (game) game.Follow = null;
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (!cam || !game || !live) return;
        float dt = Time.unscaledDeltaTime;
        orbitAng = (orbitAng + dt * (live.Phase == HGLive.LivePhase.Lobby ? 12f : 9f)) % 360f;

        if (live.Phase == HGLive.LivePhase.Lobby)
        {
            Vector3 target = game.cornucopia + Vector3.up * 1.5f;
            float rad = 22f;
            Vector3 want = target + new Vector3(Mathf.Cos(orbitAng * Mathf.Deg2Rad) * rad, 13f, Mathf.Sin(orbitAng * Mathf.Deg2Rad) * rad);
            cam.transform.position = Vector3.Lerp(cam.transform.position, want, dt * 3f);
            cam.transform.rotation = Quaternion.LookRotation(target - cam.transform.position);
            return;
        }

        if (live.Phase == HGLive.LivePhase.Victory)
        {
            var v = live.LastWinner;
            Vector3 target = v ? v.transform.position + Vector3.up * 1.3f : game.cornucopia + Vector3.up * 1.5f;
            float rad = 6.5f;
            Vector3 want = target + new Vector3(Mathf.Cos(orbitAng * Mathf.Deg2Rad * 2f) * rad, 3.2f, Mathf.Sin(orbitAng * Mathf.Deg2Rad * 2f) * rad);
            cam.transform.position = Vector3.Lerp(cam.transform.position, want, dt * 4f);
            cam.transform.rotation = Quaternion.LookRotation(target - cam.transform.position);
            return;
        }

        // Phase Match : réévaluation toutes les 0,5 s quand le plan actuel peut changer
        if (Time.unscaledTime >= nextEval)
        {
            nextEval = Time.unscaledTime + 0.5f;
            if ((!usePoint && (!focus || !focus.alive)) || Time.unscaledTime >= holdUntil)
                PickBestSubject();
        }

        Vector3 lookAt;
        if (usePoint)
        {
            lookAt = HGArena.Ground(focusPoint) + Vector3.up * 1.5f;
        }
        else if (focus && focus.alive)
        {
            lookAt = focus.transform.position + Vector3.up * 1.4f;
            // si duel en cours, cadre entre les deux combattants
            if (focus.target && focus.target.alive && focus.Dist(focus.target.transform.position) < 9f)
                lookAt = Vector3.Lerp(lookAt, focus.target.transform.position + Vector3.up * 1.4f, 0.35f);
        }
        else
        {
            lookAt = HGArena.Ground(game.zoneCenter) + Vector3.up * 1.5f;
        }

        float pitch = game.alive <= 3 ? 28f : 34f;
        Quaternion rot = Quaternion.Euler(pitch, orbitAng, 0);
        Vector3 wantPos = lookAt - rot * Vector3.forward * desiredDist;
        float minH = HGArena.H(wantPos.x, wantPos.z) + 2.2f;
        if (wantPos.y < minH) wantPos.y = minH;
        cam.transform.position = Vector3.Lerp(cam.transform.position, wantPos, Mathf.Min(1f, dt * 4.5f));
        cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, Quaternion.LookRotation(lookAt - cam.transform.position), Mathf.Min(1f, dt * 6f));
    }

    void PickBestSubject()
    {
        var alive = game.tributes.Where(t => t && t.alive).ToList();
        if (alive.Count == 0) return;

        // Décompte de départ : cadre large sur la Corne
        if (game.countdown > 0)
        {
            FocusWorldPoint(game.cornucopia, 2f, 20f);
            return;
        }

        HGTribute best = null; float bestScore = -1f;
        int maxKills = alive.Max(t => t.kills);
        foreach (var t in alive)
        {
            float s = 0f;
            bool fighting = t.target && t.target.alive && t.Dist(t.target.transform.position) < (t.weapon.ranged ? 14f : 5.5f);
            if (fighting) s += 100f;
            else if (game.FightNear(t.transform.position, 10f)) s += 65f;
            if (t.hp < 40f) s += 25f;
            if (t.fleeT > 0) s += 18f;
            if (t.isViewer) s += 22f;
            if (maxKills > 0 && t.kills == maxKills) s += 16f;
            if (game.time < 45f && t.Dist(game.cornucopia) < 16f) s += 30f;
            if (t == focus) s += 12f; // hystérésis douce
            s += Random.value * 5f;
            if (s > bestScore) { bestScore = s; best = t; }
        }
        if (best)
        {
            bool close = best.target && best.target.alive && best.Dist(best.target.transform.position) < 6f;
            FocusMoment(best, close ? 4.5f : 3.8f, close ? 8.5f : 11.5f);
        }
    }
}
