using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// Points d'entrée batch : CubeBuild.Setup, CubeBuild.BuildLinux, CubeBuild.BuildWindows
public static class CubeBuild
{
    const string Root = "Assets/CubeAI";
    const string ScenePath = Root + "/Scenes/Main.unity";

    [MenuItem("CubeAI/Setup")]
    public static void Setup()
    {
        PlayerSettings.productName = "CubeAI";
        PlayerSettings.companyName = "Dorian Gomes";
        PlayerSettings.runInBackground = true;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1600; PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.colorSpace = ColorSpace.Gamma;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneLinux64, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneLinux64, new[] { GraphicsDeviceType.OpenGLCore, GraphicsDeviceType.Vulkan });
        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.shadows = ShadowQuality.All; QualitySettings.shadowResolution = ShadowResolution.High; QualitySettings.shadowDistance = 70;
            QualitySettings.pixelLightCount = 6; QualitySettings.antiAliasing = 2; QualitySettings.vSyncCount = 0;
        }
        QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, false);
        var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layers = tm.FindProperty("layers");
        void Set(int i, string n) { layers.GetArrayElementAtIndex(i).stringValue = n; }
        Set(6, "Ground"); Set(7, "Obstacle"); Set(8, "Player"); Set(9, "Npc"); Set(10, "Item");
        tm.ApplyModifiedProperties();
        Physics.IgnoreLayerCollision(8, 10, true); // le joueur ne bute pas sur les petits objets

        Directory.CreateDirectory(Root + "/Resources");
        QImport.MakeControllers();
        var mp = Root + "/Resources/M_Toon.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
        if (!m) { m = new Material(Shader.Find("CubeAI/Toon")); AssetDatabase.CreateAsset(m, mp); }
        AssetDatabase.SaveAssets();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>(); cam.nearClipPlane = 0.05f; cam.farClipPlane = 400; cam.fieldOfView = 75; cam.allowHDR = false;
        camGo.AddComponent<AudioListener>();
        var lg = new GameObject("Soleil"); var l = lg.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1; l.shadows = LightShadows.Soft; l.shadowBias = 0.04f; l.shadowNormalBias = 0.3f;
        lg.transform.rotation = Quaternion.Euler(50, -40, 0);
        RenderSettings.sun = l;
        RenderSettings.skybox = null;
        new GameObject("Bootstrap").AddComponent<Bootstrap>();
        Directory.CreateDirectory(Root + "/Scenes");
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true), new EditorBuildSettingsScene(HGEditor.ArenaPath, true), new EditorBuildSettingsScene(HGEditor.WinnersPath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("[CubeAI] setup terminé");
    }

    static void Build(BuildTarget target, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var rep = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = System.Array.ConvertAll(EditorBuildSettings.scenes, s => s.path), locationPathName = path, target = target, options = BuildOptions.None });
        Debug.Log($"[CubeAI] build {target}: {rep.summary.result} {rep.summary.totalSize / 1e6:0.0} Mo erreurs={rep.summary.totalErrors}");
        if (rep.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }
    public static void BuildLinux() => Build(BuildTarget.StandaloneLinux64, "Builds/Linux/CubeAI.x86_64");
    public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, "Builds/Windows/CubeAI.exe");
}
