using System.Collections.Generic;
using UnityEngine;

/// Synthèse audio procédurale pour les Hunger Games (aucun fichier externe requis, sûr en mode headless).
public class HGAudio : MonoBehaviour
{
    public static HGAudio Instance;
    public bool muted;
    AudioSource sfx, music;
    readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    const int SR = 22050;

    public static HGAudio Ensure()
    {
        if (Instance) return Instance;
        var go = new GameObject("HGAudio");
        DontDestroyOnLoad(go);
        Instance = go.AddComponent<HGAudio>();
        Instance.Init();
        return Instance;
    }

    void Init()
    {
        if (Application.isBatchMode) { muted = true; return; }
        var cam = Camera.main;
        if (cam && !cam.GetComponent<AudioListener>()) cam.gameObject.AddComponent<AudioListener>();
        sfx = gameObject.AddComponent<AudioSource>(); sfx.playOnAwake = false; sfx.volume = 0.55f;
        music = gameObject.AddComponent<AudioSource>(); music.playOnAwake = false; music.loop = true; music.volume = 0.14f;
        clips["cannon"] = MakeCannon();
        clips["gong"] = MakeGong();
        clips["tick"] = MakeTone(0.08f, 660f, 0.25f, false);
        clips["hit"] = MakeHit(false);
        clips["crit"] = MakeHit(true);
        clips["arrow"] = MakeWhoosh();
        clips["sponsor"] = MakeChime(new[] { 523.25f, 659.25f, 783.99f, 1046.5f }, 0.09f);
        clips["judges"] = MakeHorn();
        clips["anthem"] = MakeChime(new[] { 392f, 466.16f, 440f, 293.66f }, 0.22f);
        clips["victory"] = MakeChime(new[] { 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f }, 0.16f);
        clips["join"] = MakeChime(new[] { 440f, 587.33f }, 0.07f);
        clips["drone"] = MakeDrone();
        if (clips.TryGetValue("drone", out var d)) { music.clip = d; music.Play(); }
    }

    public void Play(string name, float vol = 1f)
    {
        if (muted || !sfx || !clips.TryGetValue(name, out var c)) return;
        sfx.PlayOneShot(c, vol);
    }

    public void ToggleMute()
    {
        muted = !muted;
        if (music) music.mute = muted;
    }

    static AudioClip Build(string name, float sec, System.Func<float, float> fn)
    {
        int n = Mathf.Max(1, Mathf.RoundToInt(SR * sec));
        var data = new float[n];
        for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(fn(i / (float)SR), -1f, 1f);
        var c = AudioClip.Create(name, n, 1, SR, false);
        c.SetData(data, 0);
        return c;
    }

    static AudioClip MakeCannon() => Build("cannon", 1.15f, t =>
    {
        float env = Mathf.Exp(-t * 3.4f);
        float boom = Mathf.Sin(2 * Mathf.PI * (78f * Mathf.Exp(-t * 2.2f) + 28f) * t);
        float noise = (Mathf.PerlinNoise(t * 900f, 0.3f) * 2f - 1f) * Mathf.Exp(-t * 7f) * 0.6f;
        return (boom * 0.85f + noise) * env;
    });

    static AudioClip MakeGong() => Build("gong", 1.5f, t =>
    {
        float env = Mathf.Exp(-t * 2.1f);
        float s = Mathf.Sin(2 * Mathf.PI * 196f * t) * 0.5f + Mathf.Sin(2 * Mathf.PI * 293.66f * t) * 0.3f + Mathf.Sin(2 * Mathf.PI * 523.25f * t) * 0.2f;
        return s * env;
    });

    static AudioClip MakeTone(float sec, float hz, float amp, bool soft) => Build("tone", sec, t =>
    {
        float env = soft ? Mathf.Sin(Mathf.PI * t / sec) : Mathf.Exp(-t * 18f);
        return Mathf.Sin(2 * Mathf.PI * hz * t) * env * amp;
    });

    static AudioClip MakeHit(bool crit) => Build(crit ? "crit" : "hit", crit ? 0.22f : 0.14f, t =>
    {
        float env = Mathf.Exp(-t * (crit ? 14f : 22f));
        float thud = Mathf.Sin(2 * Mathf.PI * (crit ? 150f : 110f) * t) * 0.6f;
        float snap = (Mathf.PerlinNoise(t * 1800f, 1.7f) * 2f - 1f) * 0.5f;
        return (thud + snap) * env * (crit ? 0.85f : 0.55f);
    });

    static AudioClip MakeWhoosh() => Build("arrow", 0.18f, t =>
    {
        float env = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 0.18f));
        float n = Mathf.PerlinNoise(t * 1400f, 4.1f) * 2f - 1f;
        return n * env * 0.32f;
    });

    static AudioClip MakeChime(float[] notes, float step) => Build("chime", notes.Length * step + 0.35f, t =>
    {
        float sum = 0;
        for (int i = 0; i < notes.Length; i++)
        {
            float lt = t - i * step;
            if (lt < 0) continue;
            sum += Mathf.Sin(2 * Mathf.PI * notes[i] * lt) * Mathf.Exp(-lt * 5.5f) * 0.35f;
        }
        return sum;
    });

    static AudioClip MakeHorn() => Build("horn", 1.1f, t =>
    {
        float env = Mathf.Clamp01(t / 0.08f) * Mathf.Exp(-Mathf.Max(0, t - 0.5f) * 3.5f);
        float f = 146.83f;
        return (Mathf.Sin(2 * Mathf.PI * f * t) * 0.55f + Mathf.Sin(2 * Mathf.PI * f * 2f * t) * 0.28f + Mathf.Sin(2 * Mathf.PI * f * 3f * t) * 0.14f) * env * 0.7f;
    });

    static AudioClip MakeDrone() => Build("drone", 4.0f, t =>
    {
        float lfo = 0.75f + 0.25f * Mathf.Sin(2 * Mathf.PI * 0.25f * t);
        return (Mathf.Sin(2 * Mathf.PI * 65.41f * t) * 0.5f + Mathf.Sin(2 * Mathf.PI * 98f * t) * 0.25f + Mathf.Sin(2 * Mathf.PI * 130.81f * t) * 0.12f) * lfo * 0.35f;
    });
}
