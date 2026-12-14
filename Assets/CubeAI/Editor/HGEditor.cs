using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Hunger Games : import de l'Ultimate Animated Character Pack, contrôleurs, scènes et Build Settings.
public static class HGEditor
{
    public const string ArenaPath = "Assets/CubeAI/Scenes/HungerGamesArena.unity";
    public const string WinnersPath = "Assets/CubeAI/Scenes/HungerGamesWinners.unity";
    const string U = "Assets/CubeAI/Resources/Q/UACP";
    /// UACP version 2019 complète (Run, SwordSlash, Death, Roll, Jump…) : même squelette CharacterArmature, sert de source de clips
    /// pour les modèles UACP importés qui n'ont pas ces animations (copie OpenGameArt sans course).
    const string AnimSrc = "Assets/CubeAI/Art/UACPAnim/UACP/Casual_Male_2019.fbx";
    static readonly string[] Borrow = { "Run", "Run_Carry", "SwordSlash", "Death", "Roll", "Jump" };

    public static void All()
    {
        AssetDatabase.ImportAsset(U, ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
        AssetDatabase.ImportAsset(AnimSrc, ImportAssetOptions.ForceUpdate);
        AssetDatabase.ImportAsset("Assets/CubeAI/Resources/Q/Nature/FBX", ImportAssetOptions.ImportRecursive);
        Controllers();
        Measure();
        Scenes();
        Debug.Log("[HG] editor ok");
    }

    /// Mesures des clips UACP : vitesse naturelle de marche (pied d'appui), hauteur des hanches à la fin de Defeat/RecieveHit.
    public static void Measure()
    {
        Measure(U + "/Casual_Male.fbx", "/workspace/cubeai/uacp_measure.txt");
        Measure(AnimSrc, "/workspace/cubeai/uacp_measure_2019.txt");
    }
    static void Measure(string p, string outFile)
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>(p);
        var go = (GameObject)Object.Instantiate(src);
        var all = go.GetComponentsInChildren<Transform>();
        var foot = all.First(t => t.name == "Foot.L"); var hips = all.First(t => t.name == "Hips"); var head = all.First(t => t.name == "Head");
        var rs = go.GetComponentsInChildren<Renderer>(); var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        var sb = new StringBuilder(); sb.AppendLine("hauteur bounds " + b.size.y + " head y " + head.position.y + " hips y " + hips.position.y);
        foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")))
        {
            float minZ = 1e9f, maxZ = -1e9f; string trace = "";
            for (int i = 0; i <= 20; i++)
            {
                float t = clip.length * i / 20f; clip.SampleAnimation(go, t);
                var lf = go.transform.InverseTransformPoint(foot.position); minZ = Mathf.Min(minZ, lf.z); maxZ = Mathf.Max(maxZ, lf.z);
                if (i % 5 == 0) trace += $" t{t:0.00}:hips={go.transform.InverseTransformPoint(hips.position)} head={go.transform.InverseTransformPoint(head.position)}";
            }
            sb.AppendLine($"{clip.name} len={clip.length:0.00} footZ {minZ:0.00}..{maxZ:0.00}{trace}");
        }
        Object.DestroyImmediate(go);
        File.WriteAllText(outFile, sb.ToString());
    }

    public static void Controllers()
    {
        Directory.CreateDirectory("Assets/CubeAI/Resources/Q/Ctrl/UACP");
        var sb = new StringBuilder();
        var names = new StringBuilder();
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { U }))
        {
            var p = AssetDatabase.GUIDToAssetPath(guid);
            var n = Path.GetFileNameWithoutExtension(p);
            var outPath = "Assets/CubeAI/Resources/Q/Ctrl/UACP/" + n + ".controller";
            AssetDatabase.DeleteAsset(outPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(outPath);
            var sm = ctrl.layers[0].stateMachine;
            var clips = AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToList();
            foreach (var clip in clips)
            {
                var s = clip.name.Contains("|") ? clip.name.Substring(clip.name.LastIndexOf('|') + 1) : clip.name;
                if (sm.states.Any(x => x.state.name == s)) continue;
                var st = sm.AddState(s); st.motion = clip;
                if (s == "Idle") sm.defaultState = st;
            }
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            // clips empruntés à la version 2019 si le squelette correspond (chemins d'os identiques)
            var paths = new System.Collections.Generic.HashSet<string>(go.GetComponentsInChildren<Transform>(true).Select(t => AnimationUtility.CalculateTransformPath(t, go.transform)));
            var borrowed = new System.Collections.Generic.List<string>();
            foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(AnimSrc).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")))
            {
                var s = clip.name.Contains("|") ? clip.name.Substring(clip.name.LastIndexOf('|') + 1) : clip.name;
                if (!Borrow.Contains(s) || sm.states.Any(x => x.state.name == s)) continue;
                var bind = AnimationUtility.GetCurveBindings(clip);
                float match = bind.Length == 0 ? 0 : bind.Count(bd => paths.Contains(bd.path)) / (float)bind.Length;
                if (match < 0.9f) { borrowed.Add(s + $"(refusé {match:P0})"); continue; }
                var st = sm.AddState(s); st.motion = clip; borrowed.Add(s + $"({match:P0})");
            }
            var inst = (GameObject)Object.Instantiate(go);
            var rs = inst.GetComponentsInChildren<Renderer>();
            Bounds b = rs.Length > 0 ? rs[0].bounds : new Bounds();
            foreach (var r in rs) b.Encapsulate(r.bounds);
            Object.DestroyImmediate(inst);
            sb.AppendLine(n + " size=" + b.size + " rot=" + go.transform.localRotation.eulerAngles + " scale=" + go.transform.localScale + " clips=" + string.Join(",", clips.Select(c => c.name + (c.isLooping ? "(loop)" : ""))) + " empruntés=" + string.Join(",", borrowed));
            names.AppendLine(n);
        }
        File.WriteAllText("Assets/CubeAI/Resources/Q/UACP_list.txt", names.ToString());
        File.WriteAllText("/workspace/cubeai/uacp_inspect.txt", sb.ToString());
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    static void MakeScene(string path, string name, System.Type comp)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>(); cam.nearClipPlane = 0.1f; cam.farClipPlane = 600; cam.fieldOfView = 60;
        camGo.AddComponent<AudioListener>();
        var lg = new GameObject("Soleil"); var l = lg.AddComponent<Light>(); l.type = LightType.Directional; l.shadows = LightShadows.Soft;
        lg.transform.rotation = Quaternion.Euler(50, -40, 0);
        RenderSettings.sun = l;
        var g = new GameObject(name);
        if (comp != null) g.AddComponent(comp);
        EditorSceneManager.SaveScene(scene, path);
    }

    public static void Scenes()
    {
        MakeScene(ArenaPath, "HungerGames", System.Type.GetType("HGGame, Assembly-CSharp"));
        MakeScene(WinnersPath, "Vainqueurs", System.Type.GetType("HGWinners, Assembly-CSharp"));
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/CubeAI/Scenes/Main.unity", true), new EditorBuildSettingsScene(ArenaPath, true), new EditorBuildSettingsScene(WinnersPath, true) };
        AssetDatabase.SaveAssets();
    }
}
