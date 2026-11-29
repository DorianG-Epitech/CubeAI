using UnityEngine;

/// Personnalité Big Five (OCEAN, 0..1) + étiquette MBTI dérivée (comme les Gloubs).
/// E/I = extraversion, N/S = ouverture, F/T = agréabilité, J/P = conscienciosité, -T/-A = névrosisme (turbulent/assuré).
[System.Serializable]
public struct Personality
{
    public float O, C, E, A, N;

    public static Personality Random(System.Random r) => new Personality { O = (float)r.NextDouble(), C = (float)r.NextDouble(), E = (float)r.NextDouble(), A = (float)r.NextDouble(), N = (float)r.NextDouble() };
    public static Personality Of(float o, float c, float e, float a, float n) => new Personality { O = o, C = c, E = e, A = a, N = n };

    public string Mbti => $"{(E >= 0.5f ? 'E' : 'I')}{(O >= 0.5f ? 'N' : 'S')}{(A >= 0.5f ? 'F' : 'T')}{(C >= 0.5f ? 'J' : 'P')}-{(N >= 0.5f ? 'T' : 'A')}";
    public string MbtiName
    {
        get
        {
            switch (Mbti.Substring(0, 4))
            {
                case "INTJ": return "Architecte"; case "INTP": return "Logicien"; case "ENTJ": return "Commandant"; case "ENTP": return "Innovateur";
                case "INFJ": return "Avocat"; case "INFP": return "Médiateur"; case "ENFJ": return "Protagoniste"; case "ENFP": return "Inspirateur";
                case "ISTJ": return "Logisticien"; case "ISFJ": return "Défenseur"; case "ESTJ": return "Directeur"; case "ESFJ": return "Consul";
                case "ISTP": return "Virtuose"; case "ISFP": return "Aventurier"; case "ESTP": return "Entrepreneur"; default: return "Amuseur";
            }
        }
    }
    /// Distance de personnalité (0 = identiques) : base de l'affinité entre deux PNJ.
    public float Distance(Personality b) => (Mathf.Abs(O - b.O) + Mathf.Abs(C - b.C) + Mathf.Abs(E - b.E) + Mathf.Abs(A - b.A) + Mathf.Abs(N - b.N)) / 5f;

    // ---- traits dérivés utilisés par l'IA
    public float Bravery => Mathf.Clamp01(0.55f * (1 - N) + 0.3f * E + 0.15f * (1 - A));
    public float Aggressiveness => Mathf.Clamp01(0.55f * (1 - A) + 0.45f * N);
    public float Gossip => Mathf.Clamp01(0.6f * E + 0.4f * (1 - C));
    public float WorkEthic => Mathf.Clamp01(0.75f * C + 0.25f * (1 - N));
    public float Piety => Mathf.Clamp01(0.5f * (1 - O) + 0.3f * C + 0.2f * A);
    public float Sociability => Mathf.Clamp01(0.7f * E + 0.3f * A);
    public float Curiosity => O;

    public string Describe()
    {
        string T(float v, string lo, string hi) => v < 0.35f ? lo : v > 0.65f ? hi : null;
        var parts = new System.Collections.Generic.List<string>();
        void Add(string s) { if (s != null) parts.Add(s); }
        Add(T(O, "traditionnel", "curieux"));
        Add(T(C, "désordonné", "travailleur"));
        Add(T(E, "réservé", "bavard"));
        Add(T(A, "rancunier", "bienveillant"));
        Add(T(N, "serein", "anxieux"));
        return parts.Count == 0 ? "équilibré" : string.Join(", ", parts);
    }
}
